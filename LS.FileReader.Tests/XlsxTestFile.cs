using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Internal;

namespace LS.FileReader.Tests
{
    internal static class XlsxTestFile
    {
        /// <summary>A one-sheet workbook of plain string cells; null leaves the cell out.</summary>
        internal static byte[] Build(params string?[][] rows)
        {
            using var buffer = new MemoryStream();

            using (var doc = SpreadsheetDocument.Create(buffer, SpreadsheetDocumentType.Workbook))
            {
                var workbookPart = doc.AddWorkbookPart();
                var sheetPart = workbookPart.AddNewPart<WorksheetPart>();
                var table = new SharedStringTable();
                var sheetData = new SheetData();
                var count = 0;

                for (var r = 0; r < rows.Length; r++)
                {
                    var row = new Row { RowIndex = (uint)(r + 1) };

                    for (var c = 0; c < rows[r].Length; c++)
                    {
                        if (rows[r][c] == null)
                            continue;

                        table.Append(new SharedStringItem(new Text(rows[r][c]!) { Space = SpaceProcessingModeValues.Preserve }));
                        row.Append(new Cell
                        {
                            CellReference = (char)('A' + c) + (r + 1).ToString(),
                            DataType = CellValues.SharedString,
                            CellValue = new CellValue((count++).ToString())
                        });
                    }

                    sheetData.Append(row);
                }

                sheetPart.Worksheet = new Worksheet(sheetData);
                workbookPart.AddNewPart<SharedStringTablePart>().SharedStringTable = table;
                workbookPart.Workbook = new Workbook(new Sheets(new Sheet
                {
                    Id = workbookPart.GetIdOfPart(sheetPart),
                    SheetId = 1,
                    Name = "Sheet1"
                }));
            }

            return buffer.ToArray();
        }

        internal static IFormFile AsFormFile(byte[] content, string fileName = "test.xlsx")
        {
            var stream = new MemoryStream(content);

            return new FormFile(stream, 0, stream.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            };
        }
    }
}
