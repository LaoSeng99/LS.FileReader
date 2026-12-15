using System;

namespace LS.FileReader.Attributes
{
    public class HeaderColumnAttribute : Attribute
    {
        /// <summary>Accepted header spellings. The first one is what writers emit.</summary>
        public string[] Aliases { get; }

        public HeaderColumnAttribute(params string[] aliases)
        {
            Aliases = aliases;
        }

        /// <summary>Column position when writing. Ties keep declaration order.</summary>
        public int Order { get; set; } = int.MaxValue;

        /// <summary>A missing header fails the whole file (<c>MissingHeaders</c>). A blank cell fails the row.</summary>
        public bool Required { get; set; }

        public ColumnFormat Format { get; set; } = ColumnFormat.Auto;

        /// <summary>Shown on the xlsx Instructions sheet.</summary>
        public string? Description { get; set; }

        /// <summary>Shown on the xlsx Instructions sheet.</summary>
        public string? Example { get; set; }

        /// <summary>Dropdown columns only: <c>true</c> rejects values outside the list, <c>false</c> warns.</summary>
        public bool ListStrict { get; set; } = true;
    }
}
