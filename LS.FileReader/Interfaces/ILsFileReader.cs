using System.Collections.Generic;
using System.IO;
using LS.FileReader.Models;
using Microsoft.AspNetCore.Http;

namespace LS.FileReader.Interfaces
{
    public interface ILsFileReader
    {
        /// <summary>Read entire file into memory. Max 10MB.
        /// xlsx reads one sheet only: <paramref name="sheetName"/>, or the first sheet.</summary>
        FileImportResult<T> Read<T>(IFormFile file, string? sheetName = null) where T : new();

        /// <summary>Format comes from <paramref name="fileName"/>'s extension. The stream is left open.</summary>
        FileImportResult<T> Read<T>(Stream stream, string fileName, string? sheetName = null) where T : new();

        /// <summary>
        /// Stream file row by row asynchronously. Suitable for large files.
        /// </summary>
        IAsyncEnumerable<StreamRowResult<T>> ReadAsync<T>(IFormFile file, string? sheetName = null) where T : new();
    }
}
