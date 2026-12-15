# 计划：读取修复 + xlsx 模板与导出

给 HauLS 的「数据导入导出」用（HauLS 侧计划：`HauLS/docs/backlog/impl/improvements-2026-12.md` 第 4 节）。2026-12-15 按 1.1.0 源码调查。

## 版本

建议发 **2.0.0**。A1 把「读所有 sheet」改成「只读一个 sheet」，按 semver 算破坏性变更。不在意的话可以发 1.2.0，但 release note 要写明。

## 依赖

- 写 xlsx 加 **DocumentFormat.OpenXml**（微软官方 SDK，MIT，带 netstandard2.0）。nuget.org 上最新是 3.5.1，netstandard2.0 下只依赖 `DocumentFormat.OpenXml.Framework`。
- 它是完整的 OOXML schema。本机缓存的 3.1.1 里确认有 `DataValidation` 类型。
- 否掉 ClosedXML：API 好写，但它本身就是建在 OpenXml 上的，netstandard2.0 下还会多带 7 个包（`SixLabors.Fonts`、`ClosedXML.Parser`、`RBush.Signed` 等）。作为一个库，传递依赖越少越好。
- 否掉 MiniExcel：页面没提数据校验，也没提文本格式，这两样正好是我们最需要的。

## A. 读取修复

| # | 问题 | 位置 | 改法 |
| --- | --- | --- | --- |
| A1 | `sheetName` 没传下去。xlsx 读遍所有 sheet，后面的 sheet 套第一个 sheet 的表头 | `Reader/LsFileReader.cs:42`、`Reader/XlsxReader.cs:71` | 传 `sheetName`。不给时只读第一个 sheet，找不到就报错。模板里的 Instructions / Lists sheet 靠这一条才不会被当成数据 |
| A2 | `GetValue(i)?.ToString()` 用服务器的 culture 转字符串，之后又按 invariant 解析 | `XlsxReader.cs:55` / `:112` | 按单元格的运行时类型转：`DateTime` → `"yyyy-MM-ddTHH:mm:ss"`，`double` → `ToString("R", Invariant)`，`bool` → `"true"/"false"`，字符串原样 |
| A3 | 没有 `DateOnly` / `TimeOnly`，会落到 `Convert.ChangeType`，然后失败 | `Helper/TypeConversionHelper.cs:44` 之前 | 多 target：`netstandard2.0;net8.0`，在 `#if NET6_0_OR_GREATER` 里加 `DateOnly` / `TimeOnly`，按 `yyyy-MM-dd` 解析，带时间的先截日期 |
| A4 | 缺必填列、表头拼错都静默跳过，整列变 null | `XlsxReader.cs:53`、`Reader/CsvReader.cs:121` | 见 C 节的 `Required`。缺必填表头是文件级错误：`FileImportResult.MissingHeaders`，`Data` 为空。未识别的表头列进 `UnknownHeaders`，不算错 |
| A5 | xlsx 的 `ReadStream` 把表头行也 yield 成数据 | `XlsxReader.cs:95-101` | 加 `continue`（CSV 版本 `CsvReader.cs:76` 是对的） |
| A6 | 一行遇到第一个坏列就停，错误里没有列名字段 | `XlsxReader.cs:56-60` | `FileImportError` 加 `Column`。一行里所有坏列都收集，一列一条，行号不变。必填格为空也算一条 |

可选：`Read<T>(Stream, string fileName, ...)` 重载。现在只收 `IFormFile`，测试和读 R2 文件都不方便。

## B. xlsx 写入

```csharp
public interface ILsFileWriter
{
    byte[] WriteCsv<T>(IEnumerable<T> rows);                         // 已有
    void WriteCsv<T>(IEnumerable<T> rows, Stream target);            // 已有
    byte[] WriteXlsxTemplate<T>(XlsxOptions? options = null);         // 空模板
    byte[] WriteXlsx<T>(IEnumerable<T> rows, XlsxOptions? options = null); // 导出，可以直接导回去
}

public sealed class XlsxOptions
{
    public string DataSheetName { get; set; } = "Data";
    public bool IncludeInstructions { get; set; } = true;
    public int ValidationRowCount { get; set; } = 1000;               // 数据校验和列格式覆盖到第几行
    /// <summary>运行时下拉值，键是属性名。比如 HauLS 按租户给出客户名、路线。</summary>
    public IDictionary<string, IReadOnlyList<string>> Lists { get; } = new Dictionary<string, IReadOnlyList<string>>();
}
```

工作簿结构：

1. **Data**（第一个 sheet，A1 只读它）：
   - 表头一行，冻结，加粗，必填列用底色标出。**表头文字不加 `*`**，否则写出去的和读回来认的不是同一个字符串。
   - 列宽按表头和示例取。
   - `Format = Text` 的列：`<col style>` 用 numFmtId 49（`@`），之后用户新填的格也是文本，`0125551001` 不会丢掉前导 0。再加 `ignoredErrors numberStoredAsText`，去掉绿色三角。
   - `Format = Date` 的列：自定义 numFmt `yyyy-mm-dd`，值写成 OADate。
   - 有 `Lists` 的列：`DataValidation type=list`，`formula1 = Lists!$A$2:$A$n`。用范围引用，不用内联列表，因为内联列表有 255 字符上限。`ListStrict = true` 时用 errorStyle `stop`，否则用 `warning`，允许填列表外的值。
2. **Instructions**：每列一行，列出表头、必填、格式、说明、示例。我否掉了单元格批注：批注要写 VML drawing part，复杂得多，用户也容易看漏。
3. **Lists**（hidden）：每个下拉一列，第一行是属性名。

## C. Attribute 扩展（向后兼容）

```csharp
public class HeaderColumnAttribute : Attribute
{
    public HeaderColumnAttribute(params string[] aliases) { ... }   // 已有。写出时用第一个别名，没有就用属性名
    public int Order { get; set; } = int.MaxValue;                   // 写出的列顺序
    public bool Required { get; set; }
    public ColumnFormat Format { get; set; } = ColumnFormat.Auto;    // Auto / Text / Date / Integer / Decimal
    public string? Description { get; set; }
    public string? Example { get; set; }
    public bool ListStrict { get; set; } = true;
}
```

`Format = Auto` 时按属性类型推：`string` → Text，`DateTime` / `DateOnly` → Date，整数 → Integer，`decimal` / `double` → Decimal。

## D. 测试

- 来回读写一遍（round-trip）：`WriteXlsxTemplate` 写出的文件再用 `Read<T>` 读，表头全部认得，`MissingHeaders` 为空。`WriteXlsx(rows)` 写出后读回来，和原数据相等，包括 `DateOnly`、`decimal`、以 0 开头的字符串。
- 用 OpenXml 打开写出的文件，断言：Data 是第一个 sheet、Lists 是 hidden、DataValidation 的 sqref 和 formula 对、Text 列的样式是 numFmt 49。
- A1：带 Instructions / Lists 的文件只读出 Data 的行。
- A2：把 `CultureInfo.CurrentCulture` 设成 `ms-MY` 和 `de-DE` 各跑一遍，日期格和小数格照样读对。
- A4、A6：缺必填表头、空必填格、一行两个坏列。

## E. HauLS 那边需要的

- DTO 上用 `[HeaderColumn]` 定义列名，读和写都只用这一个来源。HauLS 里不再另写列名字面量。
- `Lists` 由 HauLS 按租户在运行时给出：客户名、车牌、启用路线的起点和终点名、州。
- 文件上限 10 MB 不变，HauLS 自己会先按更小的上限拦。
