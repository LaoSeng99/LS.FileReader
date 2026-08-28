using LS.FileReader.Attributes;

namespace LS.FileReader.Tests.Dtos
{
    /// <summary>
    /// Shaped like a real import model: mostly optional columns, one required number, one boolean.
    /// The optional columns are the point — a spreadsheet exported from a real system is full of
    /// blanks, and every one of them used to fail the whole row.
    /// </summary>
    public class TestRecord
    {
        [HeaderColumn("Company Name", "Name")]
        public string? Name { get; set; }

        [HeaderColumn("UEN")]
        public string? Uen { get; set; }

        [HeaderColumn("Headcount")]
        public int Headcount { get; set; }

        [HeaderColumn("Fee")]
        public decimal? Fee { get; set; }

        [HeaderColumn("Active")]
        public bool Active { get; set; }

        [HeaderColumn("Notes")]
        public string? Notes { get; set; }
    }
}
