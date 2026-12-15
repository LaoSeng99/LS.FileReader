using System;
using System.Collections.Generic;
using System.Linq;

namespace LS.FileReader.Models
{
    public class FileImportResult<T>
    {
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? Author { get; set; }
        public string? LastModifiedBy { get; set; }
        public DateTime? ModifiedAt { get; set; }

        public int TotalRows => RowCount + FailureRowsCount;
        public int RowCount { get; set; }

        /// <summary>Rows that failed. A row with several bad columns counts once.</summary>
        public int FailureRowsCount => ErrorRows.Select(e => e.RowIndex).Distinct().Count();

        /// <summary>One entry per bad cell, so a row can appear more than once.</summary>
        public List<FileImportError> ErrorRows { get; set; } = new List<FileImportError>();
        public List<T> Data { get; set; } = new List<T>();

        /// <summary>Required columns absent from the header row. Non-empty means no row was read.</summary>
        public List<string> MissingHeaders { get; set; } = new List<string>();

        /// <summary>Header cells that match no property. Informational, not an error.</summary>
        public List<string> UnknownHeaders { get; set; } = new List<string>();
    }

    public class StreamRowResult<T>
    {
        public int RowIndex { get; set; }
        public int ColumnCount { get; set; }
        public bool IsSuccess { get; set; }
        /// <summary><c>default</c> when <see cref="IsSuccess"/> is false.</summary>
        public T Data { get; set; } = default!;

        /// <summary><see cref="Errors"/> joined into one message; <c>null</c> on success.</summary>
        public string? Error { get; set; }

        public List<FileImportError> Errors { get; set; } = new List<FileImportError>();
    }


    public class FileImportError
    {
        public int RowIndex { get; set; }

        /// <summary>The header of the offending column; <c>null</c> for errors not tied to one column.</summary>
        public string? Column { get; set; }

        public string Error { get; set; }

        public FileImportError(int rowIndex, string error)
        {
            RowIndex = rowIndex;
            Error = error;
        }

        public FileImportError(int rowIndex, string? column, string error)
        {
            RowIndex = rowIndex;
            Column = column;
            Error = error;
        }
    }
}
