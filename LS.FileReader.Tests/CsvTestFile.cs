using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Internal;

namespace LS.FileReader.Tests
{
    internal static class CsvTestFile
    {
        /// <summary>Wrap CSV text as an uploaded file, so tests exercise the real entry point.</summary>
        internal static IFormFile From(string content, string fileName = "test.csv")
        {
            return From(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content), fileName);
        }

        internal static IFormFile From(byte[] content, string fileName = "test.csv")
        {
            var stream = new MemoryStream(content);

            return new FormFile(stream, 0, stream.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "text/csv"
            };
        }
    }
}
