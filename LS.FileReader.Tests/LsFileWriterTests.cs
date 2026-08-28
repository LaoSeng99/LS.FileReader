using System.Text;
using LS.FileReader.Interfaces;
using LS.FileReader.Reader;
using LS.FileReader.Tests.Dtos;
using LS.FileReader.Writer;

namespace LS.FileReader.Tests
{
    public class LsFileWriterTests
    {
        private readonly ILsFileWriter _writer = new LsFileWriter();
        private readonly ILsFileReader _reader = new LsFileReader();

        [Fact]
        public void Header_row_uses_the_first_alias_of_the_mapping_attribute()
        {
            var csv = Text(_writer.WriteCsv(new List<TestRecord>()));

            Assert.Equal("Company Name,UEN,Headcount,Fee,Active,Notes\r\n", csv);
        }

        [Fact]
        public void Output_starts_with_a_utf8_bom()
        {
            var bytes = _writer.WriteCsv(new List<TestRecord>());

            Assert.True(bytes.Length >= 3);
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }

        [Fact]
        public void Values_that_would_break_the_record_are_quoted()
        {
            var csv = Text(_writer.WriteCsv(new[]
            {
                new TestRecord { Name = "Acme, Pte Ltd", Notes = "He said \"hi\"" }
            }));

            Assert.Contains("\"Acme, Pte Ltd\"", csv);
            Assert.Contains("\"He said \"\"hi\"\"\"", csv);
        }

        [Fact]
        public void Round_trip_survives_commas_quotes_line_breaks_and_blanks()
        {
            var rows = new[]
            {
                new TestRecord
                {
                    Name = "Acme Trading, Pte Ltd",
                    Uen = "202512345K",
                    Headcount = 3,
                    Fee = 1500.50m,
                    Active = true,
                    Notes = "He said \"hello\"\r\nand left"
                },
                new TestRecord
                {
                    Name = "No Uen Ltd",
                    Uen = null,
                    Headcount = 0,
                    Fee = null,
                    Active = false,
                    Notes = null
                }
            };

            var result = _reader.Read<TestRecord>(CsvTestFile.From(_writer.WriteCsv(rows)));

            Assert.Empty(result.ErrorRows);
            Assert.Equal(2, result.Data.Count);

            for (var i = 0; i < rows.Length; i++)
            {
                Assert.Equal(rows[i].Name, result.Data[i].Name);
                Assert.Equal(rows[i].Uen, result.Data[i].Uen);
                Assert.Equal(rows[i].Headcount, result.Data[i].Headcount);
                Assert.Equal(rows[i].Fee, result.Data[i].Fee);
                Assert.Equal(rows[i].Active, result.Data[i].Active);
                Assert.Equal(rows[i].Notes, result.Data[i].Notes);
            }
        }

        [Fact]
        public void Writing_into_a_stream_leaves_it_open()
        {
            using var buffer = new MemoryStream();

            _writer.WriteCsv(new List<TestRecord>(), buffer);

            Assert.True(buffer.CanWrite);
            Assert.True(buffer.Length > 0);
        }

        private static string Text(byte[] bytes)
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        }
    }
}
