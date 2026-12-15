using System.Collections.Generic;
using LS.FileReader.Models;

namespace LS.FileReader.Helper
{
    /// <summary>Header checks and row mapping shared by the CSV and xlsx readers.</summary>
    internal sealed class RowMapper<T> where T : new()
    {
        private readonly List<string> _headers;
        private readonly PropertyBinding?[] _columns;

        private RowMapper(List<string> headers, PropertyBinding?[] columns, List<string> missing, List<string> unknown)
        {
            _headers = headers;
            _columns = columns;
            MissingHeaders = missing;
            UnknownHeaders = unknown;
        }

        internal List<string> MissingHeaders { get; }

        internal List<string> UnknownHeaders { get; }

        internal int ColumnCount => _headers.Count;

        internal static RowMapper<T> Create(List<string> headers)
        {
            var propMap = PropertyMappingCache.Build<T>();
            var columns = new PropertyBinding?[headers.Count];
            var present = new HashSet<PropertyBinding>();
            var unknown = new List<string>();

            for (var i = 0; i < headers.Count; i++)
            {
                if (propMap.TryGetValue(headers[i], out var binding))
                {
                    columns[i] = binding;
                    present.Add(binding);
                }
                else if (!string.IsNullOrWhiteSpace(headers[i]))
                {
                    unknown.Add(headers[i]);
                }
            }

            var missing = new List<string>();
            var seen = new HashSet<PropertyBinding>();

            foreach (var binding in propMap.Values)
            {
                if (binding.Required && seen.Add(binding) && !present.Contains(binding))
                    missing.Add(binding.Header);
            }

            return new RowMapper<T>(headers, columns, missing, unknown);
        }

        /// <summary>Errors are per bad cell, so one row can add several; all of them carry <paramref name="rowIndex"/>.</summary>
        internal bool TryMap(IReadOnlyList<string?> values, int rowIndex, out T item, List<FileImportError> errors)
        {
            item = new T();
            var before = errors.Count;

            for (var i = 0; i < _columns.Length; i++)
            {
                var binding = _columns[i];
                if (binding == null)
                    continue;

                var header = _headers[i];
                var hasCell = i < values.Count;
                var raw = hasCell ? values[i] : null;

                if (binding.Required && string.IsNullOrWhiteSpace(raw))
                {
                    errors.Add(new FileImportError(rowIndex, header, $"Row {rowIndex}, Column '{header}' is required."));
                    continue;
                }

                // A short row leaves trailing optional columns unset, as before 2.0.
                if (!hasCell)
                    continue;

                if (!TypeConversionHelper.TryConvert(raw, binding.Type, out var val))
                {
                    errors.Add(new FileImportError(rowIndex, header, $"Row {rowIndex}, Column '{header}' parse failed."));
                    continue;
                }

                binding.Setter(item!, val);
            }

            return errors.Count == before;
        }

        internal List<FileImportError> MissingHeaderErrors(int headerRowIndex)
        {
            var errors = new List<FileImportError>(MissingHeaders.Count);

            foreach (var header in MissingHeaders)
                errors.Add(new FileImportError(headerRowIndex, header, $"Required column '{header}' is missing."));

            return errors;
        }
    }

    internal static class RowMapping
    {
        internal static StreamRowResult<T> Failed<T>(int rowIndex, int columnCount, List<FileImportError> errors)
        {
            var messages = new string[errors.Count];

            for (var i = 0; i < errors.Count; i++)
                messages[i] = errors[i].Error;

            return new StreamRowResult<T>
            {
                RowIndex = rowIndex,
                ColumnCount = columnCount,
                IsSuccess = false,
                Data = default!,
                Error = string.Join(" ", messages),
                Errors = errors
            };
        }

        internal static bool IsBlank(IReadOnlyList<string?> values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    return false;
            }

            return true;
        }

        internal static List<string> NormalizeHeaders(IReadOnlyList<string?> record)
        {
            var headers = new List<string>(record.Count);

            foreach (var header in record)
                headers.Add(header?.Trim() ?? string.Empty);

            return headers;
        }
    }
}
