using System.Collections.Generic;
using System.IO;

namespace LS.FileReader.Interfaces
{
    /// <summary>
    /// Writes strongly-typed rows back out as CSV, using the same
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
    }
}
