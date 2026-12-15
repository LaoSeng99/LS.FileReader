using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ExcelDataReader;
using LS.FileReader.Helper;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;

namespace LS.FileReader.Reader
{
    internal class XlsxReader : IFormatReader
    {
        public FileImportResult<T> Read<T>(Stream stream, string fileName, string? contentType, string? sheetName) where T : new()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            var result = new FileImportResult<T>
            {
                FileName = fileName,
                ContentType = contentType ?? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            };

            using var reader = ExcelReaderFactory.CreateReader(stream, new ExcelReaderConfiguration { LeaveOpen = true });
            SelectSheet(reader, sheetName);

            RowMapper<T>? mapper = null;
            var rowIndex = 0;

            while (reader.Read())
            {
                rowIndex++;
                var values = ReadValues(reader);

                if (mapper == null)
                {
                    mapper = RowMapper<T>.Create(RowMapping.NormalizeHeaders(values));
                    if (mapper.MissingHeaders.Count > 0)
                        break;
                    continue;
                }

                if (RowMapping.IsBlank(values))
                    continue;

                if (mapper.TryMap(values, rowIndex, out var item, result.ErrorRows))
                    result.Data.Add(item);
            }

            mapper ??= RowMapper<T>.Create(new List<string>());
            result.MissingHeaders = mapper.MissingHeaders;
            result.UnknownHeaders = mapper.UnknownHeaders;
            result.RowCount = result.Data.Count;
            return result;
        }

        public async IAsyncEnumerable<StreamRowResult<T>> ReadStream<T>(Func<Stream> open, string? sheetName) where T : new()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            using var stream = open();
            using var reader = ExcelReaderFactory.CreateReader(stream);
            SelectSheet(reader, sheetName);

            RowMapper<T>? mapper = null;
            var rowIndex = 0;

            while (reader.Read())
            {
                rowIndex++;
                var values = ReadValues(reader);

                if (mapper == null)
                {
                    mapper = RowMapper<T>.Create(RowMapping.NormalizeHeaders(values));

                    if (mapper.MissingHeaders.Count > 0)
                    {
                        yield return RowMapping.Failed<T>(rowIndex, mapper.ColumnCount, mapper.MissingHeaderErrors(rowIndex));
                        yield break;
                    }

                    continue;
                }

                if (RowMapping.IsBlank(values))
                    continue;

                var errors = new List<FileImportError>();
                var mapped = mapper.TryMap(values, rowIndex, out var item, errors);

                yield return mapped
                    ? new StreamRowResult<T> { RowIndex = rowIndex, ColumnCount = mapper.ColumnCount, IsSuccess = true, Data = item }
                    : RowMapping.Failed<T>(rowIndex, mapper.ColumnCount, errors);
            }
        }

        private static void SelectSheet(IExcelDataReader reader, string? sheetName)
        {
            if (string.IsNullOrWhiteSpace(sheetName))
                return;

            do
            {
                if (string.Equals(reader.Name, sheetName!.Trim(), StringComparison.OrdinalIgnoreCase))
                    return;
            } while (reader.NextResult());

            throw new ArgumentException($"Sheet '{sheetName}' was not found.", nameof(sheetName));
        }

        private static List<string?> ReadValues(IExcelDataReader reader)
        {
            var values = new List<string?>(reader.FieldCount);

            for (var i = 0; i < reader.FieldCount; i++)
                values.Add(CellText(reader.GetValue(i)));

            return values;
        }

        /// <summary>Turns a typed cell into the invariant text <see cref="TypeConversionHelper"/> parses.</summary>
        internal static string? CellText(object? value)
        {
            switch (value)
            {
                case null:
                    return null;
                case string text:
                    return text;
                case DateTime moment:
                    return moment.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
                case bool flag:
                    return flag ? "true" : "false";
                case double number:
                    return NumberText(number);
                case IFormattable formattable:
                    return formattable.ToString(null, CultureInfo.InvariantCulture);
                default:
                    return value.ToString();
            }
        }

        // Via decimal, not "R": "R" writes 1E-05, which decimal/long parsing rejects. The cast keeps
        // 15 significant digits, which is all Excel stores.
        private static string NumberText(double number)
        {
            if (!double.IsNaN(number) && !double.IsInfinity(number) && Math.Abs(number) < 7.9e28)
                return ((decimal)number).ToString(CultureInfo.InvariantCulture);

            return number.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
