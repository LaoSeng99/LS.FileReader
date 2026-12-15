using System;
using System.Collections.Generic;
using System.IO;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;
using Microsoft.AspNetCore.Http;

namespace LS.FileReader.Reader
{
    public class LsFileReader : ILsFileReader
    {
        private const long MaxSize = 10 * 1024 * 1024;

        private readonly Dictionary<string, IFormatReader> _readers;

        public LsFileReader()
        {
            _readers = new Dictionary<string, IFormatReader>(StringComparer.OrdinalIgnoreCase)
            {
                [".csv"] = new CsvReader(),
                [".xlsx"] = new XlsxReader(),
                [".json"] = new JsonReader(),
            };
        }

        private IFormatReader GetReader(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (!_readers.TryGetValue(ext, out var reader))
                throw new NotSupportedException($"File format '{ext}' is not supported.");
            return reader;
        }

        public FileImportResult<T> Read<T>(IFormFile file, string? sheetName = null) where T : new()
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("File is empty.");
            if (file.Length > MaxSize)
                throw new InvalidOperationException("File too large. Limit is 10MB.");

            var reader = GetReader(file.FileName);
            using var stream = file.OpenReadStream();
            return reader.Read<T>(stream, file.FileName, file.ContentType, sheetName);
        }

        public FileImportResult<T> Read<T>(Stream stream, string fileName, string? sheetName = null) where T : new()
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("File name is required to pick the format.", nameof(fileName));
            if (stream.CanSeek && stream.Length - stream.Position == 0)
                throw new ArgumentException("File is empty.");
            if (stream.CanSeek && stream.Length - stream.Position > MaxSize)
                throw new InvalidOperationException("File too large. Limit is 10MB.");

            return GetReader(fileName).Read<T>(stream, fileName, null, sheetName);
        }

        public IAsyncEnumerable<StreamRowResult<T>> ReadAsync<T>(IFormFile file, string? sheetName = null) where T : new()
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("File is empty.");

            return GetReader(file.FileName).ReadStream<T>(file.OpenReadStream, sheetName);
        }
    }
}
