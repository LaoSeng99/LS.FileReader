using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;
using LS.FileReader.Reader;
using LS.FileReader.Tests.Dtos;
using LS.FileReader.Writer;

namespace LS.FileReader.Tests
{
    public class XlsxWriterTests
    {
        private readonly ILsFileWriter _writer = new LsFileWriter();
        private readonly ILsFileReader _reader = new LsFileReader();

        internal static TestShipment[] SampleRows() => new[]
        {
            new TestShipment
            {
                Customer = "Acme Sdn Bhd",
                Phone = "0125551001",
                ShipDate = new DateOnly(2026, 12, 15),
                Weight = 1500.50m,
                Pallets = 3,
                State = "Selangor",
                Status = ShipmentStatus.Delivered,
                Fragile = true,
                PickedUpAt = new DateTime(2026, 12, 15, 8, 30, 0)
            },
            new TestShipment
            {
                Customer = "=SUM(A1:A2)",
                Phone = null,
                ShipDate = new DateOnly(2027, 1, 2),
                Weight = 0.00001m,
                Pallets = null,
                State = null,
                Status = ShipmentStatus.Pending,
                Fragile = false,
                PickedUpAt = null
            }
        };

        internal static XlsxOptions OptionsWithLists()
        {
            var options = new XlsxOptions();
            options.Lists["Customer"] = new[] { "Acme Sdn Bhd", "Beta Logistics", "=SUM(A1:A2)" };
            options.Lists["State"] = new[] { "Johor", "Penang", "Selangor" };
            return options;
        }

        [Fact]
        public void Template_reads_back_with_every_header_recognised()
        {
            var bytes = _writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists());

            var result = _reader.Read<TestShipment>(new MemoryStream(bytes), "template.xlsx");

            Assert.Empty(result.MissingHeaders);
            Assert.Empty(result.UnknownHeaders);
            Assert.Empty(result.Data);
            Assert.Empty(result.ErrorRows);
        }

        [Fact]
        public void Export_reads_back_unchanged()
        {
            var rows = SampleRows();
            var bytes = _writer.WriteXlsx(rows, OptionsWithLists());

            var result = _reader.Read<TestShipment>(new MemoryStream(bytes), "export.xlsx");

            Assert.Empty(result.ErrorRows);
            Assert.Equal(rows.Length, result.Data.Count);

            for (var i = 0; i < rows.Length; i++)
            {
                var expected = rows[i];
                var actual = result.Data[i];

                Assert.Equal(expected.Customer, actual.Customer);
                Assert.Equal(expected.Phone, actual.Phone);
                Assert.Equal(expected.ShipDate, actual.ShipDate);
                Assert.Equal(expected.Weight, actual.Weight);
                Assert.Equal(expected.Pallets, actual.Pallets);
                Assert.Equal(expected.State, actual.State);
                Assert.Equal(expected.Status, actual.Status);
                Assert.Equal(expected.Fragile, actual.Fragile);
                Assert.Equal(expected.PickedUpAt, actual.PickedUpAt);
            }
        }

        [Fact]
        public void Workbook_has_data_first_and_a_hidden_lists_sheet()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists()));

            var sheets = doc.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().ToList();

            Assert.Equal(new[] { "Data", "Instructions", "Lists" }, sheets.Select(s => s.Name!.Value));
            Assert.Null(sheets[0].State);
            Assert.Equal(SheetStateValues.Hidden, sheets[2].State!.Value);
        }

        [Fact]
        public void File_passes_open_xml_schema_validation()
        {
            using var doc = Open(_writer.WriteXlsx(SampleRows(), OptionsWithLists()));

            var errors = new OpenXmlValidator().Validate(doc).Select(e => $"{e.Path?.XPath}: {e.Description}").ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void Header_order_follows_Order_then_declaration()
        {
            var headers = HeaderRow(_writer.WriteXlsxTemplate<TestShipment>());

            Assert.Equal(
                new[] { "Customer", "Phone", "Ship Date", "Weight (kg)", "Pallets", "State", "Status", "Fragile", "Picked Up At" },
                headers);
        }

        [Fact]
        public void Csv_writer_uses_the_same_order()
        {
            var csv = Encoding.UTF8.GetString(_writer.WriteCsv(new List<TestShipment>())).TrimStart('﻿');

            Assert.Equal("Customer,Phone,Ship Date,Weight (kg),Pallets,State,Status,Fragile,Picked Up At\r\n", csv);
        }

        [Fact]
        public void Dropdowns_point_at_the_lists_sheet_with_the_right_error_style()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists()));

            var validations = DataSheet(doc).Worksheet!.Descendants<DataValidation>().ToList();

            Assert.Equal(2, validations.Count);

            var customer = validations[0];
            Assert.Equal("A2:A1001", customer.SequenceOfReferences!.InnerText);
            Assert.Equal("Lists!$A$2:$A$4", customer.Formula1!.Text);
            Assert.Equal(DataValidationErrorStyleValues.Stop, customer.ErrorStyle!.Value);
            Assert.Equal(DataValidationValues.List, customer.Type!.Value);

            var state = validations[1];
            Assert.Equal("F2:F1001", state.SequenceOfReferences!.InnerText);
            Assert.Equal("Lists!$B$2:$B$4", state.Formula1!.Text);
            Assert.Equal(DataValidationErrorStyleValues.Warning, state.ErrorStyle!.Value);
        }

        [Fact]
        public void Lists_sheet_has_the_property_name_then_the_values()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists()));

            var lists = SheetByName(doc, "Lists");

            Assert.Equal(new[] { "Customer", "State" }, RowText(doc, lists, 1));
            Assert.Equal(new[] { "Acme Sdn Bhd", "Johor" }, RowText(doc, lists, 2));
        }

        [Fact]
        public void Text_and_date_columns_carry_their_number_format()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>());

            var formats = doc.WorkbookPart!.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ToList();
            var columns = DataSheet(doc).Worksheet!.Descendants<Column>().ToList();

            uint NumFmtOf(int columnNumber) =>
                formats[(int)columns.Single(c => c.Min!.Value == columnNumber).Style!.Value].NumberFormatId!.Value;

            Assert.Equal(49u, NumFmtOf(1));
            Assert.Equal(49u, NumFmtOf(2));

            var dateFmtId = NumFmtOf(3);
            var dateFmt = doc.WorkbookPart.WorkbookStylesPart.Stylesheet!.NumberingFormats!
                .Elements<NumberingFormat>().Single(f => f.NumberFormatId!.Value == dateFmtId);
            Assert.Equal("yyyy-mm-dd", dateFmt.FormatCode!.Value);
        }

        [Fact]
        public void Text_columns_suppress_the_number_stored_as_text_warning()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>());

            var ignored = DataSheet(doc).Worksheet!.Descendants<IgnoredError>().Single();

            Assert.True(ignored.NumberStoredAsText!.Value);
            Assert.Contains("B2:B1001", ignored.SequenceOfReferences!.InnerText);
        }

        [Fact]
        public void Required_headers_are_highlighted_and_written_without_a_marker()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>());

            var formats = doc.WorkbookPart!.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ToList();
            var header = DataSheet(doc).Worksheet!.Descendants<Row>().First().Elements<Cell>().ToList();

            Assert.NotEqual(0u, formats[(int)header[0].StyleIndex!.Value].FillId!.Value);
            Assert.Equal(0u, formats[(int)header[1].StyleIndex!.Value].FillId!.Value);
            Assert.DoesNotContain(HeaderRow(_writer.WriteXlsxTemplate<TestShipment>()), h => h.Contains('*'));
        }

        [Fact]
        public void Header_row_is_frozen()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>());

            var pane = DataSheet(doc).Worksheet!.Descendants<Pane>().Single();

            Assert.Equal(PaneStateValues.Frozen, pane.State!.Value);
            Assert.Equal("A2", pane.TopLeftCell!.Value);
        }

        [Fact]
        public void Validation_range_grows_with_an_export_larger_than_ValidationRowCount()
        {
            var options = OptionsWithLists();
            options.ValidationRowCount = 1;
            var rows = Enumerable.Range(0, 5).Select(_ => SampleRows()[0]).ToList();

            using var doc = Open(_writer.WriteXlsx(rows, options));

            var customer = DataSheet(doc).Worksheet!.Descendants<DataValidation>().First();
            Assert.Equal("A2:A6", customer.SequenceOfReferences!.InnerText);
        }

        [Fact]
        public void Instructions_list_every_column()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists()));

            var sheet = SheetByName(doc, "Instructions");

            Assert.Equal(new[] { "Column", "Required", "Format", "Description", "Example" }, RowText(doc, sheet, 1));
            Assert.Equal(new[] { "Customer", "Yes", "Text. Pick from the dropdown", "Billing customer", "Acme Sdn Bhd" }, RowText(doc, sheet, 2));
            Assert.Equal(10, sheet.Worksheet!.Descendants<Row>().Count());
        }

        [Fact]
        public void Instructions_body_wraps_long_text_and_header_does_not()
        {
            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(OptionsWithLists()));

            var formats = doc.WorkbookPart!.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ToList();
            var rows = SheetByName(doc, "Instructions").Worksheet!.Descendants<Row>().ToList();

            bool Wraps(Cell cell) => cell.StyleIndex != null && formats[(int)cell.StyleIndex.Value].Alignment?.WrapText?.Value == true;

            Assert.DoesNotContain(rows[0].Elements<Cell>(), Wraps);
            Assert.All(rows.Skip(1).SelectMany(r => r.Elements<Cell>()), c => Assert.True(Wraps(c)));
            Assert.All(rows.Skip(1).SelectMany(r => r.Elements<Cell>()),
                c => Assert.Equal(VerticalAlignmentValues.Top, formats[(int)c.StyleIndex!.Value].Alignment!.Vertical!.Value));
        }

        [Fact]
        public void Instructions_can_be_left_out()
        {
            var options = new XlsxOptions { IncludeInstructions = false };

            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(options));

            Assert.Equal(new[] { "Data" }, doc.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Select(s => s.Name!.Value));
        }

        [Fact]
        public void An_empty_list_gets_no_dropdown()
        {
            var options = new XlsxOptions();
            options.Lists["State"] = Array.Empty<string>();

            using var doc = Open(_writer.WriteXlsxTemplate<TestShipment>(options));

            Assert.Empty(DataSheet(doc).Worksheet!.Descendants<DataValidation>());
            Assert.DoesNotContain(doc.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>(), s => s.Name == "Lists");
        }

        [Fact]
        public void A_list_key_matching_no_property_throws()
        {
            var options = new XlsxOptions();
            options.Lists["Stat"] = new[] { "Johor" };

            Assert.Throws<ArgumentException>(() => _writer.WriteXlsxTemplate<TestShipment>(options));
        }

        [Theory]
        [InlineData("")]
        [InlineData("Bad/Name")]
        [InlineData("Lists")]
        [InlineData("instructions")]
        [InlineData("A name that is longer than thirty-one")]
        public void Invalid_data_sheet_name_throws(string name)
        {
            var options = new XlsxOptions { DataSheetName = name };

            Assert.Throws<ArgumentException>(() => _writer.WriteXlsxTemplate<TestShipment>(options));
        }

        private static SpreadsheetDocument Open(byte[] bytes)
        {
            return SpreadsheetDocument.Open(new MemoryStream(bytes), false);
        }

        private static WorksheetPart DataSheet(SpreadsheetDocument doc)
        {
            var first = doc.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().First();
            return (WorksheetPart)doc.WorkbookPart.GetPartById(first.Id!.Value!);
        }

        private static WorksheetPart SheetByName(SpreadsheetDocument doc, string name)
        {
            var sheet = doc.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(s => s.Name == name);
            return (WorksheetPart)doc.WorkbookPart.GetPartById(sheet.Id!.Value!);
        }

        private static string[] RowText(SpreadsheetDocument doc, WorksheetPart part, int rowIndex)
        {
            var strings = doc.WorkbookPart!.SharedStringTablePart!.SharedStringTable!.Elements<SharedStringItem>().ToList();
            var row = part.Worksheet!.Descendants<Row>().Single(r => r.RowIndex!.Value == rowIndex);

            return row.Elements<Cell>().Select(c => strings[int.Parse(c.CellValue!.Text)].InnerText).ToArray();
        }

        private static string[] HeaderRow(byte[] bytes)
        {
            using var doc = Open(bytes);
            return RowText(doc, DataSheet(doc), 1);
        }
    }
}
