using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LS.FileReader.Reader
{
    /// <summary>
    /// RFC 4180 CSV splitting.
    /// </summary>
    /// <remarks>
    /// A plain <c>line.Split(',')</c> cannot read what Excel writes: a field holding a comma
    /// ("Acme Trading, Pte Ltd") shifts every later column, and it does so silently — the extra
    /// values are simply dropped, so nothing is reported as an error. This parser reads
    /// <b>records</b>, not lines: a quoted field may contain commas, quotes (escaped as "") and
    /// line breaks.
    /// </remarks>
    internal static class Rfc4180
    {
        private const int BufferSize = 4096;

        internal static IEnumerable<List<string>> ReadRecords(TextReader reader)
        {
            var parser = new Rfc4180Parser();
            var buffer = new char[BufferSize];
            int read;

            while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read; i++)
                {
                    var record = parser.Feed(buffer[i]);
                    if (record != null)
                        yield return record;
                }
            }

            var tail = parser.Flush();
            if (tail != null)
                yield return tail;
        }

        internal static async IAsyncEnumerable<List<string>> ReadRecordsAsync(TextReader reader)
        {
            var parser = new Rfc4180Parser();
            var buffer = new char[BufferSize];
            int read;

            while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                for (var i = 0; i < read; i++)
                {
                    var record = parser.Feed(buffer[i]);
                    if (record != null)
                        yield return record;
                }
            }

            var tail = parser.Flush();
            if (tail != null)
                yield return tail;
        }

        /// <summary>
        /// The CSV equivalent of an empty line: no fields at all, or exactly one blank field.
        /// </summary>
        /// <remarks>
        /// A line of nothing but separators (<c>,,</c>) is <b>not</b> blank — it is a row of empty
        /// values, and the previous line-based reader treated it that way too.
        /// </remarks>
        internal static bool IsBlank(List<string> record)
        {
            return record.Count == 0
                   || (record.Count == 1 && string.IsNullOrWhiteSpace(record[0]));
        }
    }

    /// <summary>
    /// Character-at-a-time state machine, so the same parsing rules serve both the synchronous
    /// and the streaming reader without either of them owning a second copy of the rules.
    /// </summary>
    internal sealed class Rfc4180Parser
    {
        private readonly StringBuilder _field = new StringBuilder();
        private List<string> _record = new List<string>();

        private bool _inQuotes;

        /// <summary>
        /// A quote seen inside a quoted field is ambiguous until the next character arrives:
        /// another quote makes it a literal <c>"</c>, anything else closes the field.
        /// Deciding it here (instead of peeking) keeps the parser usable over an async block reader.
        /// </summary>
        private bool _quoteJustClosed;

        private bool _skipNextLf;
        private bool _pending;

        /// <summary>Feed one character; returns a completed record, or <c>null</c> if still mid-record.</summary>
        internal List<string>? Feed(char ch)
        {
            if (_skipNextLf)
            {
                _skipNextLf = false;
                if (ch == '\n')
                    return null;
            }

            if (_quoteJustClosed)
            {
                _quoteJustClosed = false;

                if (ch == '"')
                {
                    _field.Append('"');
                    return null;
                }

                _inQuotes = false;
            }

            if (_inQuotes)
            {
                if (ch == '"')
                {
                    _quoteJustClosed = true;
                    return null;
                }

                _field.Append(ch);
                return null;
            }

            switch (ch)
            {
                case '"':
                    _inQuotes = true;
                    _pending = true;
                    return null;

                case ',':
                    _record.Add(_field.ToString());
                    _field.Clear();
                    _pending = true;
                    return null;

                case '\r':
                    _skipNextLf = true;
                    return CompleteRecord();

                case '\n':
                    return CompleteRecord();

                default:
                    _field.Append(ch);
                    _pending = true;
                    return null;
            }
        }

        /// <summary>Emit whatever is left when the stream ends without a trailing line break.</summary>
        internal List<string>? Flush()
        {
            if (!_pending && _record.Count == 0 && _field.Length == 0)
                return null;

            return CompleteRecord();
        }

        private List<string> CompleteRecord()
        {
            _record.Add(_field.ToString());
            _field.Clear();

            var completed = _record;
            _record = new List<string>();
            _pending = false;

            return completed;
        }
    }
}
