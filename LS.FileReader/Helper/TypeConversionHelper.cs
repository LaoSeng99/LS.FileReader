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
        /// <summary>
        /// Convert one raw cell into the target property type.
        /// </summary>
        /// <remarks>
        /// A blank cell means "no value", not "bad value". For <see cref="string"/> and
        /// <see cref="Nullable{T}"/> targets that is a successful <c>null</c>; only a
        /// non-nullable value type has nowhere to put it, so blank stays an error there.
        /// Parsing is culture-invariant: the same file must import the same way on every machine.
        /// </remarks>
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

        private static object? GetDefault(Type type)
        {
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
