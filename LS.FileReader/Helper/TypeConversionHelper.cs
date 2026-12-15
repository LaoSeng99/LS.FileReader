using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("LS.FileReader.Tests")]
namespace LS.FileReader.Helper
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class TypeConversionHelper
    {
        /// <summary>Blank is a successful <c>null</c> for nullable targets and an error only for non-nullable
        /// value types. Parsing is culture-invariant so a file imports the same on every machine.</summary>
        internal static bool TryConvert(string? input, Type type, out object? value)
        {
            var underlying = Nullable.GetUnderlyingType(type);
            var target = underlying ?? type;
            var acceptsNull = underlying != null || !type.IsValueType;

            if (string.IsNullOrWhiteSpace(input))
            {
                value = GetDefault(type);
                return acceptsNull;
            }

            var text = input!.Trim();

            try
            {
                if (target == typeof(string)) { value = input; return true; }
                if (target == typeof(bool)) { value = ParseBoolean(text); return true; }
                if (target == typeof(int)) { value = int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture); return true; }
                if (target == typeof(decimal)) { value = decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture); return true; }
                if (target == typeof(DateTime)) { value = DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.None); return true; }
                if (target.IsEnum) { value = Enum.Parse(target, text, true); return true; }
#if NET6_0_OR_GREATER
                if (target == typeof(DateOnly)) { value = ParseDateOnly(text); return true; }
                if (target == typeof(TimeOnly)) { value = ParseTimeOnly(text); return true; }
#endif

                value = Convert.ChangeType(text, target, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                value = GetDefault(type);
                return false;
            }
        }

        /// <summary>
        /// Spreadsheets spell booleans in more than one way, and a human editing an exported
        /// file will type <c>Yes</c>. <c>Convert.ChangeType</c> only accepts "True"/"False".
        /// </summary>
        private static bool ParseBoolean(string text)
        {
            switch (text.ToLowerInvariant())
            {
                case "true":
                case "yes":
                case "y":
                case "1":
                    return true;
                case "false":
                case "no":
                case "n":
                case "0":
                    return false;
                default:
                    throw new FormatException($"'{text}' is not a valid boolean value.");
            }
        }

#if NET6_0_OR_GREATER
        private static DateOnly ParseDateOnly(string text)
        {
            if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;

            // xlsx date cells arrive as "yyyy-MM-ddTHH:mm:ss"; the time part is dropped.
            return DateOnly.FromDateTime(DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.None));
        }

        private static TimeOnly ParseTimeOnly(string text)
        {
            if (TimeOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                return time;

            // xlsx time cells arrive as a full timestamp on Excel's 1899-12-30 epoch.
            return TimeOnly.FromDateTime(DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.None));
        }
#endif

        private static object? GetDefault(Type type)
        {
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
