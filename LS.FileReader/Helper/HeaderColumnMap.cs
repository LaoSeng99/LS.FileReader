using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LS.FileReader.Attributes;

namespace LS.FileReader.Helper
{
    /// <summary>One property of the model bound to the column name it is written out as.</summary>
    internal sealed class ColumnBinding
    {
        internal ColumnBinding(PropertyInfo prop, string header, Func<object, object?> getter, HeaderColumnAttribute? attr)
        {
            Property = prop;
            Header = header;
            Getter = getter;
            Required = attr?.Required ?? false;
            Format = Resolve(attr?.Format ?? ColumnFormat.Auto, prop.PropertyType);
            Description = attr?.Description;
            Example = attr?.Example;
            ListStrict = attr?.ListStrict ?? true;
        }

        internal PropertyInfo Property { get; }

        internal string Header { get; }

        internal Func<object, object?> Getter { get; }

        internal bool Required { get; }

        /// <summary>Never <see cref="ColumnFormat.Auto"/>; that is resolved from the property type.</summary>
        internal ColumnFormat Format { get; }

        internal string? Description { get; }

        internal string? Example { get; }

        internal bool ListStrict { get; }

        private static ColumnFormat Resolve(ColumnFormat declared, Type type)
        {
            if (declared != ColumnFormat.Auto)
                return declared;

            var t = Nullable.GetUnderlyingType(type) ?? type;

            if (t == typeof(string))
                return ColumnFormat.Text;
            if (t == typeof(DateTime) || t.FullName == "System.DateOnly")
                return ColumnFormat.Date;
            if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)
                || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte))
                return ColumnFormat.Integer;
            if (t == typeof(decimal) || t == typeof(double) || t == typeof(float))
                return ColumnFormat.Decimal;

            return ColumnFormat.Auto;
        }
    }

    /// <summary>The first alias of the reader's own <see cref="HeaderColumnAttribute"/> is the written header,
    /// so exported and accepted headers cannot drift apart.</summary>
    internal static class HeaderColumnMap
    {
        internal static List<ColumnBinding> Describe<T>()
        {
            var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var columns = new List<(ColumnBinding Column, int Order)>(props.Length);

            foreach (var prop in props)
            {
                if (prop.GetGetMethod() == null || prop.GetIndexParameters().Length > 0)
                    continue;

                var attr = prop.GetCustomAttribute<HeaderColumnAttribute>();
                var column = new ColumnBinding(prop, HeaderOf(prop), PropertyGetterCache.GetOrCreateGetter(prop), attr);
                columns.Add((column, attr?.Order ?? int.MaxValue));
            }

            // OrderBy is stable, so equal Order keeps declaration order.
            return columns.OrderBy(c => c.Order).Select(c => c.Column).ToList();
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
