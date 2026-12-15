using System.Collections.Generic;

namespace LS.FileReader.Models
{
    public sealed class XlsxOptions
    {
        /// <summary>Name of the first sheet, the one the reader reads by default.</summary>
        public string DataSheetName { get; set; } = "Data";

        public bool IncludeInstructions { get; set; } = true;

        /// <summary>Rows below the header that get dropdowns and the text-format error suppression.</summary>
        public int ValidationRowCount { get; set; } = 1000;

        /// <summary>Runtime dropdown values keyed by property name, e.g. per-tenant customer names.</summary>
        public IDictionary<string, IReadOnlyList<string>> Lists { get; } = new Dictionary<string, IReadOnlyList<string>>();
    }
}
