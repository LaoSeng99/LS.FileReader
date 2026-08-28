using System.Globalization;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;
using LS.FileReader.Reader;
using LS.FileReader.Tests.Dtos;

namespace LS.FileReader.Tests
{
    /// <summary>
    /// The behaviour a spreadsheet actually produces: quoted separators, quoted line breaks,
    /// escaped quotes, and blank optional columns.
    /// </summary>
    public class CsvParsingTests
    {
        private const string Header = "Company Name,UEN,Headcount,Fee,Active,Notes\r\n";

        private readonly ILsFileReader _reader = new LsFileReader();

        [Fact]
        public void Quoted_comma_does_not_shift_the_columns()
        {
            var file = CsvTestFile.From(Header + "\"Acme Trading, Pte Ltd\",202512345K,3,1500.50,true,ok\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            var row = Assert.Single(result.Data);
            Assert.Equal("Acme Trading, Pte Ltd", row.Name);
            Assert.Equal("202512345K", row.Uen);
            Assert.Equal(3, row.Headcount);
            Assert.Equal(1500.50m, row.Fee);
            Assert.Equal("ok", row.Notes);
        }

        [Fact]
        public void Quoted_line_break_stays_inside_one_record()
        {
            var file = CsvTestFile.From(Header + "Acme,202512345K,3,1,true,\"line one\r\nline two\"\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            var row = Assert.Single(result.Data);
            Assert.Equal("line one\r\nline two", row.Notes);
        }

        [Fact]
        public void Doubled_quote_becomes_one_literal_quote()
        {
            var file = CsvTestFile.From(Header + "Acme,202512345K,3,1,true,\"He said \"\"hello\"\"\"\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            var row = Assert.Single(result.Data);
            Assert.Equal("He said \"hello\"", row.Notes);
        }

        [Fact]
        public void Blank_cells_are_null_on_optional_columns_not_a_failed_row()
        {
            var file = CsvTestFile.From(Header + "Acme,,3,,true,\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            var row = Assert.Single(result.Data);
            Assert.Equal("Acme", row.Name);
            Assert.Null(row.Uen);
            Assert.Null(row.Fee);
            Assert.Null(row.Notes);
        }

        [Fact]
        public void Blank_cell_on_a_non_nullable_column_is_still_a_failed_row()
        {
            var file = CsvTestFile.From(Header + "Acme,202512345K,,1,true,ok\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.Data);
            var error = Assert.Single(result.ErrorRows);
            Assert.Equal(2, error.RowIndex);
            Assert.Contains("Headcount", error.Error);
        }

        [Theory]
        [InlineData("true", true)]
        [InlineData("TRUE", true)]
        [InlineData("Yes", true)]
        [InlineData("y", true)]
        [InlineData("1", true)]
        [InlineData("false", false)]
        [InlineData("No", false)]
        [InlineData("n", false)]
        [InlineData("0", false)]
        public void Booleans_accept_the_spellings_a_human_types(string raw, bool expected)
        {
            var file = CsvTestFile.From(Header + $"Acme,202512345K,3,1,{raw},ok\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            Assert.Equal(expected, Assert.Single(result.Data).Active);
        }

        [Fact]
        public void Numbers_parse_the_same_way_on_a_comma_decimal_machine()
        {
            var original = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            try
            {
                var file = CsvTestFile.From(Header + "Acme,202512345K,3,1500.50,true,ok\r\n");

                var result = _reader.Read<TestRecord>(file);

                Assert.Empty(result.ErrorRows);

                // Under de-DE the dot is a thousands separator, so a culture-sensitive parse would
                // read this as 150050 and nothing would report an error.
                Assert.Equal(1500.50m, Assert.Single(result.Data).Fee);
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [Fact]
        public async Task Streaming_reader_also_honours_quoted_line_breaks()
        {
            var file = CsvTestFile.From(Header + "Acme,202512345K,3,1,true,\"line one\r\nline two\"\r\n");

            var rows = new List<StreamRowResult<TestRecord>>();
            await foreach (var row in _reader.ReadAsync<TestRecord>(file))
                rows.Add(row);

            var only = Assert.Single(rows);
            Assert.True(only.IsSuccess);
            Assert.Equal("line one\r\nline two", only.Data.Notes);
        }

        [Fact]
        public void Blank_lines_are_skipped_but_a_row_of_empty_values_is_not()
        {
            var file = CsvTestFile.From(Header + "Acme,202512345K,3,1,true,ok\r\n\r\n,,0,,false,\r\n");

            var result = _reader.Read<TestRecord>(file);

            Assert.Empty(result.ErrorRows);
            Assert.Equal(2, result.Data.Count);
            Assert.Null(result.Data[1].Name);
        }
    }
}
