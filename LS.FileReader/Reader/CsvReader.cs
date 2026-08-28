using System.Collections.Generic;
using System.IO;
using System.Text;
using LS.FileReader.Helper;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;
using Microsoft.AspNetCore.Http;

namespace LS.FileReader.Reader
{
    internal class CsvReader : IFormatReader
    {
        public FileImportResult<T> Read<T>(IFormFile file) where T : new()
        {
            var result = new FileImportResult<T>
            {
                FileName = file.FileName,
                ContentType = file.ContentType ?? "text/csv"
            };

            using var stream = file.OpenReadStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);

            using var records = Rfc4180.ReadRecords(reader).GetEnumerator();

            if (!records.MoveNext() || Rfc4180.IsBlank(records.Current))
                return result;

            var headers = Normalize(records.Current);
            var propMap = PropertyMappingCache.Build<T>();

            // RowIndex counts **records**, not physical lines: a quoted field may span line breaks,
            // and the number has to point at the row the user sees in the spreadsheet.
            var rowIndex = 1;

            while (records.MoveNext())
            {
                rowIndex++;

                var values = records.Current;
                if (Rfc4180.IsBlank(values))
                    continue;

                var item = new T();

                if (TryMap(headers, values, propMap, item, rowIndex, out var error))
                    result.Data.Add(item);
                else
                    result.ErrorRows.Add(new FileImportError(rowIndex, error!));
            }

            result.RowCount = result.Data.Count;
            return result;
        }

        public async IAsyncEnumerable<StreamRowResult<T>> ReadStream<T>(IFormFile file) where T : new()
        {
            using var stream = file.OpenReadStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);

            List<string>? headers = null;
            Dictionary<string, PropertyBinding>? propMap = null;
            var rowIndex = 0;

            await foreach (var values in Rfc4180.ReadRecordsAsync(reader))
            {
                rowIndex++;

                if (headers == null)
                {
                    if (Rfc4180.IsBlank(values))
                        yield break;

                    headers = Normalize(values);
                    propMap = PropertyMappingCache.Build<T>();
                    continue;
                }

                if (Rfc4180.IsBlank(values))
                    continue;

                var item = new T();
                var mapped = TryMap(headers, values, propMap!, item, rowIndex, out var error);

                yield return new StreamRowResult<T>
                {
                    RowIndex = rowIndex,
                    ColumnCount = headers.Count,
                    IsSuccess = mapped,
                    Data = mapped ? item : default!,
                    Error = error!
                };
            }
        }

        private static List<string> Normalize(List<string> headerRecord)
        {
            var headers = new List<string>(headerRecord.Count);

            foreach (var header in headerRecord)
                headers.Add(header.Trim());

            return headers;
        }

        /// <summary>
        /// Both readers map through here, so "which column feeds which property" and the wording of
        /// the failure exist exactly once.
        /// </summary>
        private static bool TryMap<T>(
            List<string> headers,
            List<string> values,
            Dictionary<string, PropertyBinding> propMap,
            T item,
            int rowIndex,
            out string? error)
        {
            for (var i = 0; i < headers.Count && i < values.Count; i++)
            {
                var header = headers[i];
                if (!propMap.TryGetValue(header, out var binding))
                    continue;

                if (!TypeConversionHelper.TryConvert(values[i], binding.Type, out var val))
                {
                    error = $"Row {rowIndex}, Column '{header}' parse failed.";
                    return false;
                }

                binding.Setter(item!, val);
            }

            error = null;
            return true;
        }
    }
}
