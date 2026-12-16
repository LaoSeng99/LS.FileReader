# ![Icon](https://raw.githubusercontent.com/LaoSeng99/LS.FileReader/refs/heads/main/LS.FileReader/icon.png) LS.FileReader

**A lightweight C# utility to read CSV, Excel (XLSX), and JSON files into strongly-typed models using attribute-based mapping and optional streaming support — and to write those models back out as CSV or XLSX under the same column names.**

- ✅ Supports `.csv`, `.xlsx`, `.json`
- ✅ Attribute-based property mapping
- ✅ `Read<T>()` for small files (sync, memory-based)
- ✅ `ReadAsync<T>()` for large files (async stream)
- ✅ `WriteCsv<T>()` for export — same attribute, so import and export never drift apart
- ✅ `WriteXlsxTemplate<T>()` / `WriteXlsx<T>()` — import templates with dropdowns, text/date column formats and an instructions sheet
- ✅ Required columns: a missing header fails the file, a blank cell fails the row, every bad cell is reported
- ✅ RFC 4180 CSV parsing: quoted separators, quoted line breaks, `""` escapes
- ✅ Culture-invariant parsing and formatting
- ✅ Built with clean architecture & extensibility
- ✨ Created with AI-assisted engineering (OpenAI ChatGPT)
- ⚙️ Powered by [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader) (xlsx reading) and [DocumentFormat.OpenXml](https://github.com/dotnet/Open-XML-SDK) (xlsx writing)
- 🎯 Targets `netstandard2.0` and `net8.0`

---

## 🔧 Installation

```bash
dotnet add package LS.FileReader
```

---

## 🚀 Quick Start

### 1. Define your model with `HeaderColumnAttribute`

```csharp
using LS.FileReader.Attributes;

public class PersonDto
{
    [HeaderColumn("Name", "FullName")]
    public string Name { get; set; }

    [HeaderColumn("Age")]
    public int Age { get; set; }

    [HeaderColumn("DOB")]
    public DateTime BirthDate { get; set; }
}
```

Optional attribute properties, all backward compatible:

| Property      | Default         | Effect                                                                                       |
| ------------- | --------------- | -------------------------------------------------------------------------------------------- |
| `Order`       | `int.MaxValue`  | Column order when writing (CSV and xlsx). Ties keep declaration order.                       |
| `Required`    | `false`         | Missing header → `MissingHeaders`, no rows read. Blank cell → row error.                     |
| `Format`      | `Auto`          | xlsx cell format: `Text`, `Date`, `Integer`, `Decimal`. `Auto` infers from the property type. |
| `Description` | `null`          | Shown on the xlsx Instructions sheet.                                                        |
| `Example`     | `null`          | Shown on the xlsx Instructions sheet; also widens the column.                                |
| `ListStrict`  | `true`          | For dropdown columns: `true` rejects values outside the list, `false` only warns.            |

---

### 2. Use `ILsFileReader.Read<T>()` to fully load and parse the file

```csharp
using LS.FileReader.Reader;   // LsFileReader
using LS.FileReader.Writer;   // LsFileWriter
using LS.FileReader.Models;   // FileImportResult, XlsxOptions

var reader = new LsFileReader();

var result = reader.Read<PersonDto>(formFile); // Supports .csv, .xlsx, .json

foreach (var person in result.Data)
{
    Console.WriteLine($"{person.Name}, {person.Age}");
}

if (result.MissingHeaders.Count > 0)
{
    Console.WriteLine($"Missing columns: {string.Join(", ", result.MissingHeaders)}");
}

foreach (var error in result.ErrorRows) // one entry per bad cell
{
    Console.WriteLine($"Row {error.RowIndex}, {error.Column}: {error.Error}");
}
```

For xlsx only one sheet is read: the one named by `sheetName` (case-insensitive), or the first sheet.
An unknown `sheetName` throws `ArgumentException`. To read a file that is not an upload, use
`reader.Read<T>(stream, "file.xlsx")`.

---

### 3. Use `ReadAsync<T>()` for large files (streaming)

```csharp
await foreach (var row in reader.ReadAsync<PersonDto>(formFile))
{
    if (row.IsSuccess)
    {
        var person = row.Data;
        // Process person
        // Do something at here, add to db / signal r notify
    }
    else
    {
        Console.WriteLine($"Row {row.RowIndex} failed: {row.Error}");
    }
}
```

`ReadAsync<T>(formFile, sheetName)` picks the xlsx sheet the same way `Read<T>()` does. If a required header is
missing, the stream yields a single failed row (`RowIndex` 1, one entry in `row.Errors` per missing column) and stops.

---


### 4. Use `ReadAsync<T>()` + `FileEstimateHelper` for large files (streaming) and batch process

```csharp
var batch = new List<PersonDto>();
var batchSize = 100;
var lastNotifyTime = DateTime.UtcNow;
var estimatedTotalRows = 0;

await foreach (var row in reader.ReadAsync<PersonDto>(formFile))
{
    if (!row.IsSuccess)
    {
        Console.WriteLine($"Row {row.RowIndex} failed: {row.Error}");
        continue;
    }

    // Estimate total rows once (based on file size and column count)
    if (estimatedTotalRows == 0)
    {
        estimatedTotalRows = FileEstimateHelper.EstimateTotalRows(formFile, row.ColumnCount);
    }

    batch.Add(row.Data);

    if (batch.Count >= batchSize)
    {
        await db.SaveBatchAsync(batch); // Replace with your batch save logic
        batch.Clear();
    }

    // Notify progress every 250ms
    if ((DateTime.UtcNow - lastNotifyTime).TotalMilliseconds >= 250)
    {
        double percent = (double)row.RowIndex / estimatedTotalRows * 100;
        await notifier.SendProgressAsync(connectionId, percent);
        lastNotifyTime = DateTime.UtcNow;
    }
}

// Flush remaining rows
if (batch.Count > 0)
{
    await db.SaveBatchAsync(batch);
}
```

---

### 5. Use `ILsFileWriter.WriteCsv<T>()` to export

```csharp
var writer = new LsFileWriter();

byte[] csv = writer.WriteCsv(people);

return File(csv, "text/csv", "people.csv");
```

The header row comes from the **first alias** of the same `HeaderColumnAttribute` the reader matches
against (a property with no attribute uses its own name). So the file you export is a file you can
edit and import straight back — a column cannot be renamed on one side only.

Values holding `,`, `"`, CR or LF are quoted and escaped; `null` is written as an empty cell; the
output carries a UTF-8 BOM so Excel opens non-ASCII text correctly.

To write into a stream you already own (the stream is left open):

```csharp
writer.WriteCsv(people, response.Body);
```

---

### 6. Use `WriteXlsxTemplate<T>()` / `WriteXlsx<T>()` for xlsx

```csharp
var options = new XlsxOptions();
options.Lists[nameof(ShipmentDto.Customer)] = customerNames;   // runtime dropdown values, keyed by property name

byte[] template = writer.WriteXlsxTemplate<ShipmentDto>(options);
byte[] export   = writer.WriteXlsx(shipments, options);         // reads straight back with Read<T>()
```

The workbook has three sheets:

1. **Data** (first, so `Read<T>()` picks it): frozen bold header, required headers shaded. `Text` columns use
   format `@` so `0125551001` keeps its leading zero; `Date` columns use `yyyy-mm-dd`. Dropdowns reference the
   Lists sheet, so they are not limited to 255 characters.
2. **Instructions**: one row per column with Required, Format, Description and Example. Leave it out with
   `IncludeInstructions = false`.
3. **Lists** (hidden): one column per dropdown. Only written when a list is non-empty.

`ValidationRowCount` (default 1000) is how many rows below the header get dropdowns; an export with more
rows extends it. A `Lists` key that matches no property throws `ArgumentException`.

---

## 📂 Supported Formats

| Format  | Method                                          | Notes                          |
| ------- | ----------------------------------------------- | ------------------------------ |
| `.csv`  | `Read<T>()`, `ReadAsync<T>()`, `WriteCsv<T>()`  | Header must match column/alias |
| `.xlsx` | `Read<T>()`, `ReadAsync<T>()`, `WriteXlsx<T>()`, `WriteXlsxTemplate<T>()` | One sheet only: `sheetName` or the first |
| `.json` | `Read<T>()` only                                | Must be JSON array             |

---

## 📘 Notes

- All file reads are limited to **10MB** to avoid memory spikes.
- Property names are matched case-insensitively to headers or aliases.
- Internally uses `System.Text.Json` for JSON, `ExcelDataReader` to read Excel files and `DocumentFormat.OpenXml` to write them.

### Cell values

- **A blank cell means "no value", not "bad value".** For a `string` or `Nullable<T>` property it maps
  to `null` and the row succeeds. Only a **non-nullable value type** still fails the row — there is
  nowhere to put "nothing".
- Numbers and dates are parsed and written with **`InvariantCulture`**, so a file exported on one
  machine imports identically on another.
- Booleans accept `true`/`false`, `yes`/`no`, `y`/`n`, `1`/`0` (case-insensitive), and are written as
  `true`/`false`.
- Get-only computed properties are skipped rather than throwing.
- `DateOnly` and `TimeOnly` are supported on .NET 6+ (the package ships a `net8.0` build).
- Rows where every cell is blank are skipped, in CSV and xlsx alike.
- xlsx cells are turned into text by their type, not the server culture: dates as
  `yyyy-MM-ddTHH:mm:ss`, numbers to 15 significant digits (all Excel stores).

### CSV specifics

- Parsing follows **RFC 4180**: a quoted field may contain commas, line breaks, and `""` for a literal
  quote. A UTF-8 BOM is consumed if present.
- `RowIndex` therefore counts **records, not physical lines** — a quoted field spanning a line break
  is one row, matching what the user sees in the spreadsheet.
- A blank line is skipped; a line of nothing but separators (`,,`) is a row of empty values, not a
  blank line.

---

## 🕘 Version history

| Version | Change                                                                                                                                                                     |
| ------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `2.0.2` | Instructions sheet: body cells wrap text and align to the top, so long descriptions and dropdown hints are no longer cut off at the column edge. |
| `2.0.1` | README shipped inside the package. Nullable annotations: `StreamRowResult.Error`, `FileImportResult.Author` and `LastModifiedBy` are now `string?`; `FileName`/`ContentType` default to `""`. No behaviour change. |
| `2.0.0` | **Breaking:** xlsx reads one sheet only (`sheetName` or the first) instead of every sheet; `ErrorRows` has one entry per bad cell, not per row (`FailureRowsCount` still counts rows); `ILsFileReader`/`ILsFileWriter` gained members. Added `WriteXlsxTemplate<T>()` / `WriteXlsx<T>()`, `Required`/`Order`/`Format`/`Description`/`Example`/`ListStrict` on `HeaderColumnAttribute`, `MissingHeaders`/`UnknownHeaders`, `FileImportError.Column`, `Read<T>(Stream, fileName)`, `DateOnly`/`TimeOnly`, `net8.0` target. Fixed: `sheetName` was ignored; xlsx values went through the server culture; xlsx streaming yielded the header row as data. |
| `1.1.0` | Added `ILsFileWriter.WriteCsv<T>()`. CSV parsing rewritten to RFC 4180 (previously `line.Split(',')`, which silently shifted columns when a field held a comma). Blank cells on optional properties are now `null` instead of failing the whole row. Culture-invariant number/date handling; lenient booleans. |
| `1.0.2` | Performance tuning.                                                                                                                                                          |

---

## 👤 Author

- Laoseng (developer)
- OpenAI ChatGPT (AI-assisted architecture & implementation)

---

## 📝 License

MIT License  
Includes Excel parsing powered by [ExcelDataReader (MIT)](https://github.com/ExcelDataReader/ExcelDataReader)
and Excel writing powered by [DocumentFormat.OpenXml (MIT)](https://github.com/dotnet/Open-XML-SDK)
