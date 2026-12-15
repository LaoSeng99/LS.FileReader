using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LS.FileReader.Helper;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;

namespace LS.FileReader.Reader
{
    internal class CsvReader : IFormatReader
    {
        public FileImportResult<T> Read<T>(Stream stream, string fileName, string? contentType, string? sheetName) where T : new()
        {
            var result = new FileImportResult<T>
            {
                FileName = fileName,
                ContentType = contentType ?? "text/csv"
            };

            using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
            using var records = Rfc4180.ReadRecords(reader).GetEnumerator();

            var headers = records.MoveNext() && !Rfc4180.IsBlank(records.Current)
                ? RowMapping.NormalizeHeaders(records.Current)
                : new List<string>();

            var mapper = RowMapper<T>.Create(headers);
            result.MissingHeaders = mapper.MissingHeaders;
            result.UnknownHeaders = mapper.UnknownHeaders;

            if (headers.Count == 0 || mapper.MissingHeaders.Count > 0)
                return result;

            // RowIndex counts records, not physical lines: a quoted field may span line breaks.
            var rowIndex = 1;

            while (records.MoveNext())
            {
                rowIndex++;

                var values = records.Current;
                if (Rfc4180.IsBlank(values))
                    continue;

                if (mapper.TryMap(values, rowIndex, out var item, result.ErrorRows))
                    result.Data.Add(item);
            }

            result.RowCount = result.Data.Count;
            return result;
        }

        public async IAsyncEnumerable<StreamRowResult<T>> ReadStream<T>(Func<Stream> open, string? sheetName) where T : new()
        {
            using var stream = open();
            using var reader = new StreamReader(stream, Encoding.UTF8);

            RowMapper<T>? mapper = null;
            var rowIndex = 0;

            await foreach (var values in Rfc4180.ReadRecordsAsync(reader))
            {
                rowIndex++;

                if (mapper == null)
                {
                    if (Rfc4180.IsBlank(values))
                        yield break;

                    mapper = RowMapper<T>.Create(RowMapping.NormalizeHeaders(values));

                    if (mapper.MissingHeaders.Count > 0)
                    {
                        yield return RowMapping.Failed<T>(rowIndex, mapper.ColumnCount, mapper.MissingHeaderErrors(rowIndex));
                        yield break;
                    }

                    continue;
                }

                if (Rfc4180.IsBlank(values))
                    continue;

                var errors = new List<FileImportError>();
                var mapped = mapper.TryMap(values, rowIndex, out var item, errors);

                yield return mapped
                    ? new StreamRowResult<T> { RowIndex = rowIndex, ColumnCount = mapper.ColumnCount, IsSuccess = true, Data = item }
                    : RowMapping.Failed<T>(rowIndex, mapper.ColumnCount, errors);
            }
        }
    }
}
