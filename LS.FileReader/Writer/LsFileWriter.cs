using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LS.FileReader.Helper;
using LS.FileReader.Interfaces;
using LS.FileReader.Models;

namespace LS.FileReader.Writer
{
    public class LsFileWriter : ILsFileWriter
    {
        private const string LineEnding = "\r\n";

        public byte[] WriteCsv<T>(IEnumerable<T> rows)
        {
            using var buffer = new MemoryStream();
            WriteCsv(rows, buffer);
            return buffer.ToArray();
        }

        public void WriteCsv<T>(IEnumerable<T> rows, Stream target)
        {
            if (rows == null)
                throw new ArgumentNullException(nameof(rows));
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            var columns = HeaderColumnMap.Describe<T>();

            // The BOM is not decoration: without it Excel reads the file as the machine's ANSI code
            // page and any non-ASCII name comes out as mojibake. The reader strips it back off.
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

            using var writer = new StreamWriter(target, encoding, 1024, leaveOpen: true);

            WriteRecord(writer, columns.ConvertAll(column => column.Header));

            foreach (var row in rows)
            {
                var values = new List<string>(columns.Count);

                foreach (var column in columns)
                    values.Add(Format(row == null ? null : column.Getter(row)));

                WriteRecord(writer, values);
            }

            writer.Flush();
        }

        public byte[] WriteXlsxTemplate<T>(XlsxOptions? options = null)
        {
            return XlsxWriter.Write<T>(new List<T>(), options ?? new XlsxOptions());
        }

        public byte[] WriteXlsx<T>(IEnumerable<T> rows, XlsxOptions? options = null)
        {
            if (rows == null)
                throw new ArgumentNullException(nameof(rows));

            return XlsxWriter.Write(rows, options ?? new XlsxOptions());
        }

        private static void WriteRecord(TextWriter writer, List<string> values)
        {
            for (var i = 0; i < values.Count; i++)
            {
                if (i > 0)
                    writer.Write(',');

                writer.Write(Escape(values[i]));
            }

            writer.Write(LineEnding);
        }

        /// <summary>Quote whenever the raw value would otherwise change the shape of the record.</summary>
        private static string Escape(string value)
        {
            if (value.IndexOf(',') < 0
                && value.IndexOf('"') < 0
                && value.IndexOf('\r') < 0
                && value.IndexOf('\n') < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>
        /// Formats a value so that reading the file back produces the value it came from.
        /// </summary>
        /// <remarks>
        /// Everything is invariant-culture for the same reason the reader is: a file exported on one
        /// machine has to import identically on another. Booleans are written <c>true</c>/<c>false</c>,
        /// which the reader accepts alongside the <c>Yes</c>/<c>No</c> a human might type over them.
        /// </remarks>
        private static string Format(object? value)
        {
            switch (value)
            {
                case null:
                    return string.Empty;

                case string text:
                    return text;

                case bool flag:
                    return flag ? "true" : "false";

                case DateTime moment:
                    return moment.TimeOfDay == TimeSpan.Zero
                        ? moment.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : moment.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

                case IFormattable formattable:
                    return formattable.ToString(null, CultureInfo.InvariantCulture);

                default:
                    return value.ToString() ?? string.Empty;
            }
        }
    }
}
