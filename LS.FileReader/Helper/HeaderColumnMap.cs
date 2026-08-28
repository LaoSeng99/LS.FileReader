using System;
using System.Collections.Generic;
using System.Reflection;
using LS.FileReader.Attributes;

namespace LS.FileReader.Helper
{
    /// <summary>One property of the model bound to the column name it is written out as.</summary>
    internal sealed class ColumnBinding
    {
        internal ColumnBinding(string header, Func<object, object?> getter)
        {
            Header = header;
            Getter = getter;
        }

        internal string Header { get; }

        internal Func<object, object?> Getter { get; }
    }

    /// <summary>
    /// Resolves the column name a property is written under.
    /// </summary>
    /// <remarks>
    /// The header comes from the same <see cref="HeaderColumnAttribute"/> the reader matches
    /// against — its <b>first alias</b> is the canonical spelling. That is the point of putting the
    /// writer in this package: exported headers and accepted import headers are one literal, so a
    /// column cannot be renamed on one side only.
    /// </remarks>
    internal static class HeaderColumnMap
    {
        internal static List<ColumnBinding> Describe<T>()
        {
            var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var columns = new List<ColumnBinding>(props.Length);

            foreach (var prop in props)
            {
                if (prop.GetGetMethod() == null || prop.GetIndexParameters().Length > 0)
                    continue;

                columns.Add(new ColumnBinding(HeaderOf(prop), PropertyGetterCache.GetOrCreateGetter(prop)));
            }

            return columns;
        }

        internal static string HeaderOf(PropertyInfo prop)
        {
            var attr = prop.GetCustomAttribute<HeaderColumnAttribute>();

            if (attr != null)
            {
                foreach (var alias in attr.Aliases)
                {
                    if (!string.IsNullOrWhiteSpace(alias))
                        return alias.Trim();
                }
            }

            return prop.Name;
        }
    }
}
