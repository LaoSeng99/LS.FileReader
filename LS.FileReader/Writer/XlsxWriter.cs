using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using LS.FileReader.Attributes;
using LS.FileReader.Helper;
using LS.FileReader.Models;

namespace LS.FileReader.Writer
{
    internal static class XlsxWriter
    {
        internal const string InstructionsSheetName = "Instructions";
        internal const string ListsSheetName = "Lists";

        private const int MaxRow = 1048576;
        private const int WidthSampleRows = 100;

        private const uint DateFormatId = 164;
        private const uint TextFormatId = 49;
        private const uint IntegerFormatId = 1;

        private const uint StyleDefault = 0;
        private const uint StyleHeader = 1;
        private const uint StyleHeaderRequired = 2;
        private const uint StyleText = 3;
        private const uint StyleDate = 4;
        private const uint StyleInteger = 5;
        private const uint StyleWrap = 6;

        internal static byte[] Write<T>(IEnumerable<T> rows, XlsxOptions options)
        {
            ValidateOptions(options);

            var columns = HeaderColumnMap.Describe<T>();
            var lists = MatchLists<T>(columns, options);
            var data = rows.ToList();

            var lastRow = (int)Math.Min(MaxRow, 1L + Math.Max(options.ValidationRowCount, data.Count));

            using var buffer = new MemoryStream();

            using (var doc = SpreadsheetDocument.Create(buffer, SpreadsheetDocumentType.Workbook))
            {
                var workbookPart = doc.AddWorkbookPart();
                var strings = new SharedStrings();

                workbookPart.AddNewPart<WorkbookStylesPart>().Stylesheet = BuildStylesheet();

                var sheets = new Sheets();
                uint sheetId = 1;

                var dataPart = workbookPart.AddNewPart<WorksheetPart>();
                dataPart.Worksheet = BuildDataSheet(columns, data, lists, lastRow, strings);
                sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(dataPart), SheetId = sheetId++, Name = options.DataSheetName });

                if (options.IncludeInstructions)
                {
                    var part = workbookPart.AddNewPart<WorksheetPart>();
                    part.Worksheet = BuildInstructionsSheet(columns, lists, strings);
                    sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = sheetId++, Name = InstructionsSheetName });
                }

                if (lists.Count > 0)
                {
                    var part = workbookPart.AddNewPart<WorksheetPart>();
                    part.Worksheet = BuildListsSheet(lists, strings);
                    sheets.Append(new Sheet
                    {
                        Id = workbookPart.GetIdOfPart(part),
                        SheetId = sheetId++,
                        Name = ListsSheetName,
                        State = SheetStateValues.Hidden
                    });
                }

                workbookPart.AddNewPart<SharedStringTablePart>().SharedStringTable = strings.Build();
                workbookPart.Workbook = new Workbook(new BookViews(new WorkbookView { ActiveTab = 0 }), sheets);
            }

            return buffer.ToArray();
        }

        private static void ValidateOptions(XlsxOptions options)
        {
            var name = options.DataSheetName;

            if (string.IsNullOrWhiteSpace(name) || name.Length > 31 || name.IndexOfAny(new[] { '[', ']', ':', '*', '?', '/', '\\' }) >= 0
                || name.StartsWith("'", StringComparison.Ordinal) || name.EndsWith("'", StringComparison.Ordinal))
                throw new ArgumentException($"'{name}' is not a valid sheet name.", nameof(options));

            if (string.Equals(name, InstructionsSheetName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ListsSheetName, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Sheet name '{name}' is reserved.", nameof(options));

            if (options.ValidationRowCount < 0)
                throw new ArgumentOutOfRangeException(nameof(options), "ValidationRowCount cannot be negative.");
        }

        /// <summary>Lists in column order, keyed by column index. Empty lists get no dropdown.</summary>
        private static List<ColumnList> MatchLists<T>(List<ColumnBinding> columns, XlsxOptions options)
        {
            var result = new List<ColumnList>();

            foreach (var key in options.Lists.Keys)
            {
                if (!columns.Any(c => string.Equals(c.Property.Name, key, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException($"XlsxOptions.Lists key '{key}' matches no property of {typeof(T).Name}.", nameof(options));
            }

            for (var i = 0; i < columns.Count; i++)
            {
                var entry = options.Lists.FirstOrDefault(l => string.Equals(l.Key, columns[i].Property.Name, StringComparison.OrdinalIgnoreCase));
                var values = entry.Value?.Where(v => !string.IsNullOrEmpty(v)).ToList();

                if (values != null && values.Count > 0)
                    result.Add(new ColumnList(i, columns[i], values));
            }

            return result;
        }

        private static Worksheet BuildDataSheet<T>(List<ColumnBinding> columns, List<T> rows, List<ColumnList> lists, int lastRow, SharedStrings strings)
        {
            var cols = new Columns();

            for (var i = 0; i < columns.Count; i++)
            {
                var column = new Column
                {
                    Min = (uint)(i + 1),
                    Max = (uint)(i + 1),
                    Width = Width(columns[i], rows),
                    CustomWidth = true
                };

                var style = ColumnStyle(columns[i].Format);
                if (style != StyleDefault)
                    column.Style = style;

                cols.Append(column);
            }

            var sheetData = new SheetData();
            var header = new Row { RowIndex = 1 };

            for (var i = 0; i < columns.Count; i++)
                header.Append(StringCell(Reference(i, 1), columns[i].Header, columns[i].Required ? StyleHeaderRequired : StyleHeader, strings));

            sheetData.Append(header);

            for (var r = 0; r < rows.Count; r++)
            {
                var rowIndex = (uint)(r + 2);
                var row = new Row { RowIndex = rowIndex };
                var item = rows[r];

                for (var i = 0; i < columns.Count; i++)
                {
                    var value = item == null ? null : columns[i].Getter(item);
                    var cell = ValueCell(Reference(i, (int)rowIndex), value, columns[i].Format, strings);
                    if (cell != null)
                        row.Append(cell);
                }

                sheetData.Append(row);
            }

            var worksheet = new Worksheet(FrozenHeaderView(), cols, sheetData);

            if (lastRow < 2)
                return worksheet;

            if (lists.Count > 0)
            {
                var validations = new DataValidations();

                for (var l = 0; l < lists.Count; l++)
                {
                    var list = lists[l];
                    var listColumn = ColumnLetter(l);

                    validations.Append(new DataValidation
                    {
                        Type = DataValidationValues.List,
                        AllowBlank = true,
                        ShowErrorMessage = true,
                        ErrorStyle = list.Column.ListStrict ? DataValidationErrorStyleValues.Stop : DataValidationErrorStyleValues.Warning,
                        ErrorTitle = "Invalid value",
                        Error = "Pick a value from the list.",
                        SequenceOfReferences = new ListValue<StringValue> { InnerText = ColumnRange(list.Index, lastRow) },
                        Formula1 = new Formula1($"{ListsSheetName}!${listColumn}$2:${listColumn}${list.Values.Count + 1}")
                    });
                }

                validations.Count = (uint)lists.Count;
                worksheet.Append(validations);
            }

            var textRanges = new List<string>();
            for (var i = 0; i < columns.Count; i++)
            {
                if (columns[i].Format == ColumnFormat.Text)
                    textRanges.Add(ColumnRange(i, lastRow));
            }

            if (textRanges.Count > 0)
            {
                worksheet.Append(new IgnoredErrors(new IgnoredError
                {
                    SequenceOfReferences = new ListValue<StringValue> { InnerText = string.Join(" ", textRanges) },
                    NumberStoredAsText = true
                }));
            }

            return worksheet;
        }

        private static Worksheet BuildInstructionsSheet(List<ColumnBinding> columns, List<ColumnList> lists, SharedStrings strings)
        {
            var titles = new[] { "Column", "Required", "Format", "Description", "Example" };
            var widths = new[] { 24d, 10d, 30d, 60d, 24d };

            var cols = new Columns();
            for (var i = 0; i < widths.Length; i++)
                cols.Append(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = widths[i], CustomWidth = true });

            var sheetData = new SheetData();
            var header = new Row { RowIndex = 1 };
            for (var i = 0; i < titles.Length; i++)
                header.Append(StringCell(Reference(i, 1), titles[i], StyleHeader, strings));
            sheetData.Append(header);

            for (var c = 0; c < columns.Count; c++)
            {
                var column = columns[c];
                var rowIndex = c + 2;
                var list = lists.FirstOrDefault(l => l.Index == c);

                var format = FormatLabel(column);
                if (list != null)
                {
                    var dropdown = column.ListStrict ? "Pick from the dropdown" : "Dropdown, other values allowed";
                    format = string.IsNullOrEmpty(format) ? dropdown : format + ". " + dropdown;
                }

                var texts = new[] { column.Header, column.Required ? "Yes" : "No", format, column.Description, column.Example };
                var row = new Row { RowIndex = (uint)rowIndex };

                for (var i = 0; i < texts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(texts[i]))
                        row.Append(StringCell(Reference(i, rowIndex), texts[i]!, StyleWrap, strings));
                }

                sheetData.Append(row);
            }

            return new Worksheet(FrozenHeaderView(selected: false), cols, sheetData);
        }

        private static Worksheet BuildListsSheet(List<ColumnList> lists, SharedStrings strings)
        {
            var sheetData = new SheetData();
            var height = lists.Max(l => l.Values.Count) + 1;

            for (var r = 1; r <= height; r++)
            {
                var row = new Row { RowIndex = (uint)r };

                for (var l = 0; l < lists.Count; l++)
                {
                    var text = r == 1 ? lists[l].Column.Property.Name : r - 2 < lists[l].Values.Count ? lists[l].Values[r - 2] : null;
                    if (text != null)
                        row.Append(StringCell(Reference(l, r), text, StyleDefault, strings));
                }

                sheetData.Append(row);
            }

            return new Worksheet(sheetData);
        }

        private static SheetViews FrozenHeaderView(bool selected = true)
        {
            return new SheetViews(new SheetView(
                new Pane { VerticalSplit = 1, TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft, State = PaneStateValues.Frozen },
                new Selection { Pane = PaneValues.BottomLeft, ActiveCell = "A2", SequenceOfReferences = new ListValue<StringValue> { InnerText = "A2" } })
            {
                TabSelected = selected,
                WorkbookViewId = 0
            });
        }

        private static Stylesheet BuildStylesheet()
        {
            return new Stylesheet(
                new NumberingFormats(new NumberingFormat { NumberFormatId = DateFormatId, FormatCode = "yyyy-mm-dd" }) { Count = 1 },
                new Fonts(
                    new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
                    new Font(new Bold(), new FontSize { Val = 11 }, new FontName { Val = "Calibri" })) { Count = 2 },
                new Fills(
                    new Fill(new PatternFill { PatternType = PatternValues.None }),
                    new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
                    new Fill(new PatternFill(new ForegroundColor { Rgb = "FFFFF2CC" }, new BackgroundColor { Indexed = 64 }) { PatternType = PatternValues.Solid })) { Count = 3 },
                new Borders(new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder())) { Count = 1 },
                new CellStyleFormats(new CellFormat { NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0 }) { Count = 1 },
                new CellFormats(
                    new CellFormat { NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0 },
                    new CellFormat { NumberFormatId = 0, FontId = 1, FillId = 0, BorderId = 0, FormatId = 0, ApplyFont = true },
                    new CellFormat { NumberFormatId = 0, FontId = 1, FillId = 2, BorderId = 0, FormatId = 0, ApplyFont = true, ApplyFill = true },
                    new CellFormat { NumberFormatId = TextFormatId, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0, ApplyNumberFormat = true },
                    new CellFormat { NumberFormatId = DateFormatId, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0, ApplyNumberFormat = true },
                    new CellFormat { NumberFormatId = IntegerFormatId, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0, ApplyNumberFormat = true },
                    new CellFormat(new Alignment { WrapText = true, Vertical = VerticalAlignmentValues.Top })
                        { NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0, ApplyAlignment = true }) { Count = 7 },
                new CellStyles(new CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }) { Count = 1 });
        }

        private static uint ColumnStyle(ColumnFormat format)
        {
            switch (format)
            {
                case ColumnFormat.Text: return StyleText;
                case ColumnFormat.Date: return StyleDate;
                case ColumnFormat.Integer: return StyleInteger;
                default: return StyleDefault;
            }
        }

        private static Cell? ValueCell(string reference, object? value, ColumnFormat format, SharedStrings strings)
        {
            if (value == null)
                return null;

            var style = ColumnStyle(format);

            if (format == ColumnFormat.Text)
            {
                var text = DisplayText(value);
                return text.Length == 0 ? null : StringCell(reference, text, style, strings);
            }

            switch (value)
            {
                case string text:
                    return text.Length == 0 ? null : StringCell(reference, text, style, strings);

                case bool flag:
                    return new Cell { CellReference = reference, DataType = CellValues.Boolean, CellValue = new CellValue(flag ? "1" : "0"), StyleIndex = NonDefault(style) };

                case DateTime moment:
                    return NumberCell(reference, moment.ToOADate().ToString("R", CultureInfo.InvariantCulture), StyleDate);
#if NET6_0_OR_GREATER
                case DateOnly date:
                    return NumberCell(reference, date.ToDateTime(TimeOnly.MinValue).ToOADate().ToString("R", CultureInfo.InvariantCulture), StyleDate);
#endif
                case Enum _:
                    return StringCell(reference, value.ToString()!, style, strings);

                case double number:
                    return NumberCell(reference, number.ToString("R", CultureInfo.InvariantCulture), style);

                case float number:
                    return NumberCell(reference, number.ToString("R", CultureInfo.InvariantCulture), style);

                case decimal _:
                case int _:
                case long _:
                case short _:
                case byte _:
                case uint _:
                case ulong _:
                case ushort _:
                case sbyte _:
                    return NumberCell(reference, ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture), style);

                default:
                    var other = DisplayText(value);
                    return other.Length == 0 ? null : StringCell(reference, other, style, strings);
            }
        }

        /// <summary>Invariant text for cells written as strings and for column-width estimates.</summary>
        private static string DisplayText(object value)
        {
            switch (value)
            {
                case string text:
                    return text;
                case bool flag:
                    return flag ? "true" : "false";
                case DateTime moment:
                    return moment.TimeOfDay == TimeSpan.Zero
                        ? moment.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : moment.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
#if NET6_0_OR_GREATER
                case DateOnly date:
                    return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                case TimeOnly time:
                    return time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
#endif
                case IFormattable formattable:
                    return formattable.ToString(null, CultureInfo.InvariantCulture);
                default:
                    return value.ToString() ?? string.Empty;
            }
        }

        private static string FormatLabel(ColumnBinding column)
        {
            switch (column.Format)
            {
                case ColumnFormat.Text: return "Text";
                case ColumnFormat.Date: return "Date (yyyy-mm-dd)";
                case ColumnFormat.Integer: return "Whole number";
                case ColumnFormat.Decimal: return "Number";
            }

            var type = Nullable.GetUnderlyingType(column.Property.PropertyType) ?? column.Property.PropertyType;

            if (type == typeof(bool))
                return "true / false";
            if (type.IsEnum)
                return "One of: " + string.Join(", ", Enum.GetNames(type));

            return string.Empty;
        }

        private static double Width<T>(ColumnBinding column, List<T> rows)
        {
            var widest = Math.Max(DisplayWidth(column.Header), DisplayWidth(column.Example));

            for (var r = 0; r < rows.Count && r < WidthSampleRows; r++)
            {
                var value = rows[r] == null ? null : column.Getter(rows[r]!);
                if (value != null)
                    widest = Math.Max(widest, DisplayWidth(DisplayText(value)));
            }

            return Math.Min(60, Math.Max(10, widest + 2));
        }

        /// <summary>CJK glyphs are about two Latin characters wide in Excel's default font.</summary>
        private static int DisplayWidth(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            var width = 0;
            foreach (var ch in text!)
                width += ch >= '⺀' ? 2 : 1;

            return width;
        }

        private static Cell StringCell(string reference, string text, uint style, SharedStrings strings)
        {
            return new Cell
            {
                CellReference = reference,
                DataType = CellValues.SharedString,
                CellValue = new CellValue(strings.Index(text).ToString(CultureInfo.InvariantCulture)),
                StyleIndex = NonDefault(style)
            };
        }

        private static Cell NumberCell(string reference, string number, uint style)
        {
            return new Cell { CellReference = reference, CellValue = new CellValue(number), StyleIndex = NonDefault(style) };
        }

        private static UInt32Value? NonDefault(uint style)
        {
            return style == StyleDefault ? null : (UInt32Value)style;
        }

        private static string ColumnRange(int columnIndex, int lastRow)
        {
            var letter = ColumnLetter(columnIndex);
            return $"{letter}2:{letter}{lastRow}";
        }

        private static string Reference(int columnIndex, int row)
        {
            return ColumnLetter(columnIndex) + row.ToString(CultureInfo.InvariantCulture);
        }

        internal static string ColumnLetter(int columnIndex)
        {
            var n = columnIndex + 1;
            var letters = string.Empty;

            while (n > 0)
            {
                var rem = (n - 1) % 26;
                letters = (char)('A' + rem) + letters;
                n = (n - 1) / 26;
            }

            return letters;
        }

        private sealed class ColumnList
        {
            internal ColumnList(int index, ColumnBinding column, List<string> values)
            {
                Index = index;
                Column = column;
                Values = values;
            }

            internal int Index { get; }

            internal ColumnBinding Column { get; }

            internal List<string> Values { get; }
        }

        private sealed class SharedStrings
        {
            private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly List<string> _values = new List<string>();

            internal int Index(string text)
            {
                if (!_index.TryGetValue(text, out var i))
                {
                    i = _values.Count;
                    _values.Add(text);
                    _index[text] = i;
                }

                return i;
            }

            internal SharedStringTable Build()
            {
                var table = new SharedStringTable { Count = (uint)_values.Count, UniqueCount = (uint)_values.Count };

                foreach (var value in _values)
                    table.Append(new SharedStringItem(new Text(value) { Space = SpaceProcessingModeValues.Preserve }));

                return table;
            }
        }
    }
}
