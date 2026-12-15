using System.Collections.Generic;
using System.IO;
using LS.FileReader.Models;

namespace LS.FileReader.Interfaces
{
    /// <summary>
    /// Writes strongly-typed rows back out as CSV or xlsx, using the same
    /// <see cref="Attributes.HeaderColumnAttribute"/> the reader maps with.
    /// </summary>
    public interface ILsFileWriter
    {
        /// <summary>
        /// Write rows as a UTF-8 CSV document (with BOM, so Excel opens non-ASCII text correctly).
        /// </summary>
        byte[] WriteCsv<T>(IEnumerable<T> rows);

        /// <summary>
        /// Write rows as CSV into an existing stream. The stream is left open.
        /// </summary>
        void WriteCsv<T>(IEnumerable<T> rows, Stream target);

        /// <summary>An empty import template: header row, column formats, dropdowns, instructions.</summary>
        byte[] WriteXlsxTemplate<T>(XlsxOptions? options = null);

        /// <summary>Same layout as the template, filled with <paramref name="rows"/>. Reads back unchanged.</summary>
        byte[] WriteXlsx<T>(IEnumerable<T> rows, XlsxOptions? options = null);
    }
}
