using System.Globalization;
using LS.FileReader.Helper;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;
using LS.FileReader.Reader;
using LS.FileReader.Tests.Dtos;
using LS.FileReader.Writer;

namespace LS.FileReader.Tests
{
    public class XlsxReaderTests
    {
        private readonly ILsFileWriter _writer = new LsFileWriter();
        private readonly ILsFileReader _reader = new LsFileReader();

        [Fact]
        public void Only_the_first_sheet_is_read_when_no_sheet_is_named()
        {
            var bytes = _writer.WriteXlsx(XlsxWriterTests.SampleRows(), XlsxWriterTests.OptionsWithLists());

            var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes));

            Assert.Equal(2, result.Data.Count);
            Assert.Empty(result.ErrorRows);
        }

        [Fact]
        public void A_named_sheet_is_found_case_insensitively()
        {
            var options = new XlsxOptions { DataSheetName = "Shipments" };
            var bytes = _writer.WriteXlsx(XlsxWriterTests.SampleRows(), options);

            var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes), "shipments");

            Assert.Equal(2, result.Data.Count);
        }

        [Fact]
        public void A_missing_sheet_throws()
        {
            var bytes = _writer.WriteXlsxTemplate<TestShipment>();

            Assert.Throws<ArgumentException>(() => _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes), "Nope"));
        }

        [Theory]
        [InlineData("ms-MY")]
        [InlineData("de-DE")]
        public void Dates_and_decimals_do_not_depend_on_the_server_culture(string culture)
        {
            var original = CultureInfo.CurrentCulture;
            var originalUi = CultureInfo.CurrentUICulture;

            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                CultureInfo.CurrentUICulture = new CultureInfo(culture);

                var rows = XlsxWriterTests.SampleRows();
                var bytes = _writer.WriteXlsx(rows);
                var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes));

                Assert.Empty(result.ErrorRows);
                Assert.Equal(new DateOnly(2026, 12, 15), result.Data[0].ShipDate);
                Assert.Equal(1500.50m, result.Data[0].Weight);
                Assert.Equal(new DateTime(2026, 12, 15, 8, 30, 0), result.Data[0].PickedUpAt);
                Assert.Equal(0.00001m, result.Data[1].Weight);
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
                CultureInfo.CurrentUICulture = originalUi;
            }
        }

        [Fact]
        public void Missing_required_headers_fail_the_file_and_unknown_headers_are_listed()
        {
            var bytes = XlsxTestFile.Build(
                new[] { "Phone", "Weight (kg)", "Extra" },
                new[] { "0125551001", "12", "x" });

            var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes));

            Assert.Equal(new[] { "Customer", "Ship Date" }, result.MissingHeaders);
            Assert.Equal(new[] { "Extra" }, result.UnknownHeaders);
            Assert.Empty(result.Data);
            Assert.Empty(result.ErrorRows);
        }

        [Fact]
        public void A_required_header_is_satisfied_by_any_alias()
        {
            var bytes = XlsxTestFile.Build(
                new[] { "Customer Name", "Ship Date" },
                new[] { "Acme", "2026-12-15" });

            var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes));

            Assert.Empty(result.MissingHeaders);
            Assert.Equal("Acme", Assert.Single(result.Data).Customer);
        }

        [Fact]
        public void Every_bad_cell_in_a_row_is_reported_with_its_column()
        {
            var bytes = XlsxTestFile.Build(
                new[] { "Customer", "Ship Date", "Weight (kg)", "Pallets" },
                new[] { " ", "not-a-date", "abc", "1" },
                new[] { "Acme", "2026-12-15", "1.5", "2" });

            var result = _reader.Read<TestShipment>(XlsxTestFile.AsFormFile(bytes));

            AssertRowTwoErrors(result);
        }

        [Fact]
        public void Csv_reports_missing_headers_and_every_bad_cell_the_same_way()
        {
            var missing = _reader.Read<TestShipment>(CsvTestFile.From("Phone,Extra\r\n0125551001,x\r\n"));
            Assert.Equal(new[] { "Customer", "Ship Date" }, missing.MissingHeaders);
            Assert.Equal(new[] { "Extra" }, missing.UnknownHeaders);
            Assert.Empty(missing.Data);

            var bad = _reader.Read<TestShipment>(CsvTestFile.From(
                "Customer,Ship Date,Weight (kg),Pallets\r\n ,not-a-date,abc,1\r\nAcme,2026-12-15,1.5,2\r\n"));
            AssertRowTwoErrors(bad);
        }

        [Fact]
        public async Task Stream_read_starts_at_the_first_data_row()
        {
            var bytes = _writer.WriteXlsx(XlsxWriterTests.SampleRows(), XlsxWriterTests.OptionsWithLists());
            var rows = new List<StreamRowResult<TestShipment>>();

            await foreach (var row in _reader.ReadAsync<TestShipment>(XlsxTestFile.AsFormFile(bytes)))
                rows.Add(row);

            Assert.Equal(2, rows.Count);
            Assert.Equal(2, rows[0].RowIndex);
            Assert.True(rows[0].IsSuccess);
            Assert.Equal("Acme Sdn Bhd", rows[0].Data.Customer);
        }

        [Fact]
        public async Task Stream_read_reports_missing_headers_once_and_stops()
        {
            var bytes = XlsxTestFile.Build(new[] { "Phone" }, new[] { "1" }, new[] { "2" });
            var rows = new List<StreamRowResult<TestShipment>>();

            await foreach (var row in _reader.ReadAsync<TestShipment>(XlsxTestFile.AsFormFile(bytes)))
                rows.Add(row);

            var only = Assert.Single(rows);
            Assert.False(only.IsSuccess);
            Assert.Equal(1, only.RowIndex);
            Assert.Equal(new[] { "Customer", "Ship Date" }, only.Errors.Select(e => e.Column));
        }

        [Fact]
        public async Task Stream_read_lists_every_bad_cell()
        {
            var bytes = XlsxTestFile.Build(
                new[] { "Customer", "Ship Date", "Weight (kg)" },
                new[] { null, "not-a-date", "abc" });
            var rows = new List<StreamRowResult<TestShipment>>();

            await foreach (var row in _reader.ReadAsync<TestShipment>(XlsxTestFile.AsFormFile(bytes)))
                rows.Add(row);

            var only = Assert.Single(rows);
            Assert.False(only.IsSuccess);
            Assert.Equal(new[] { "Customer", "Ship Date", "Weight (kg)" }, only.Errors.Select(e => e.Column));
            Assert.Contains("is required", only.Error);
        }

        [Theory]
        [InlineData(0.00001, "0.00001")]
        [InlineData(0.1, "0.1")]
        [InlineData(1500.5, "1500.5")]
        [InlineData(125551001d, "125551001")]
        public void Number_cells_become_plain_invariant_text(double cell, string expected)
        {
            Assert.Equal(expected, XlsxReader.CellText(cell));
        }

        [Theory]
        [InlineData("2026-12-15")]
        [InlineData("2026-12-15T08:30:00")]
        public void DateOnly_accepts_a_date_or_a_timestamp(string input)
        {
            Assert.True(TypeConversionHelper.TryConvert(input, typeof(DateOnly), out var value));
            Assert.Equal(new DateOnly(2026, 12, 15), value);
        }

        [Theory]
        [InlineData("08:30")]
        [InlineData("1899-12-30T08:30:00")]
        public void TimeOnly_accepts_a_time_or_a_timestamp(string input)
        {
            Assert.True(TypeConversionHelper.TryConvert(input, typeof(TimeOnly), out var value));
            Assert.Equal(new TimeOnly(8, 30), value);
        }

        [Fact]
        public void Blank_nullable_DateOnly_is_null()
        {
            Assert.True(TypeConversionHelper.TryConvert("", typeof(DateOnly?), out var value));
            Assert.Null(value);
        }

        private static void AssertRowTwoErrors(FileImportResult<TestShipment> result)
        {
            Assert.Equal(3, result.ErrorRows.Count);
            Assert.All(result.ErrorRows, e => Assert.Equal(2, e.RowIndex));
            Assert.Equal(new[] { "Customer", "Ship Date", "Weight (kg)" }, result.ErrorRows.Select(e => e.Column));
            Assert.Contains("is required", result.ErrorRows[0].Error);
            Assert.Equal(1, result.FailureRowsCount);
            Assert.Equal(1, result.RowCount);
            Assert.Equal(2, result.TotalRows);
        }
    }
}
