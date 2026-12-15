using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using LS.FileReader.Attributes;

[assembly: InternalsVisibleTo("LS.FileReader.Tests")]
namespace LS.FileReader.Helper
{
    /// <summary>One column of the file bound to one property of the model.</summary>
    internal sealed class PropertyBinding
    {
        internal PropertyBinding(PropertyInfo prop, Action<object, object?> setter, Type type)
        {
            Prop = prop;
            Setter = setter;
            Type = type;
            Header = HeaderColumnMap.HeaderOf(prop);
            Required = prop.GetCustomAttribute<HeaderColumnAttribute>()?.Required ?? false;
        }

        /// <summary>Canonical header, as writers emit it and as <c>MissingHeaders</c> reports it.</summary>
        internal string Header { get; }

        internal bool Required { get; }

        internal PropertyInfo Prop { get; }

        internal Action<object, object?> Setter { get; }

        internal Type Type { get; }
    }

    internal static class PropertyMappingCache
    {
        internal static Dictionary<string, PropertyBinding> Build<T>() where T : new()
        {
            var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var dict = new Dictionary<string, PropertyBinding>(StringComparer.OrdinalIgnoreCase);

            foreach (var prop in props)
            {
                // A computed, get-only property has nothing to import into. Building a setter for
                // it throws, which used to take down the whole read for a model that merely had one.
                if (prop.GetSetMethod() == null || prop.GetIndexParameters().Length > 0)
                    continue;

                var binding = new PropertyBinding(
                    prop,
                    PropertySetterCache.GetOrCreateSetter(prop),
                    prop.PropertyType);

                var attr = prop.GetCustomAttribute<HeaderColumnAttribute>();
                if (attr != null)
                {
                    foreach (var alias in attr.Aliases)
                    {
                        if (!string.IsNullOrWhiteSpace(alias))
                            dict[alias.Trim()] = binding;
                    }
                }

                dict[prop.Name] = binding;
            }

            return dict;
        }
    }
}
