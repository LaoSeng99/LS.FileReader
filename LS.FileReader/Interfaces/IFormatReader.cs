using System;
using System.Collections.Generic;
using System.IO;
using LS.FileReader.Models;

namespace LS.FileReader.Interfaces
{
    /// <summary>
    /// Format-specific reader interface (e.g., CSV, XLSX, JSON)
    /// </summary>
    internal interface IFormatReader
    {
        /// <summary>Read the whole stream. The stream is left open; the caller owns it.</summary>
        FileImportResult<T> Read<T>(Stream stream, string fileName, string? contentType, string? sheetName) where T : new();

        /// <summary>Rows are yielded as they are parsed. <paramref name="open"/> runs on first enumeration and the reader disposes what it returns.</summary>
        IAsyncEnumerable<StreamRowResult<T>> ReadStream<T>(Func<Stream> open, string? sheetName) where T : new();
    }
}
