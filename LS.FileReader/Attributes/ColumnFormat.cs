namespace LS.FileReader.Attributes
{
    /// <summary>How a column is formatted when written to xlsx.</summary>
    public enum ColumnFormat
    {
        /// <summary>Inferred from the property type: string → Text, DateTime/DateOnly → Date, integers → Integer, decimal/double → Decimal.</summary>
        Auto,

        /// <summary>Cell format <c>@</c>: what the user types stays text, so leading zeros survive.</summary>
        Text,

        /// <summary>Cell format <c>yyyy-mm-dd</c>.</summary>
        Date,

        Integer,

        Decimal
    }
}
