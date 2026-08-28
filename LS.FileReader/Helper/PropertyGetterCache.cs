using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace LS.FileReader.Helper
{
    internal static class PropertyGetterCache
    {
        private static readonly ConcurrentDictionary<string, Func<object, object?>> _getterCache =
            new ConcurrentDictionary<string, Func<object, object?>>();

        internal static Func<object, object?> GetOrCreateGetter(PropertyInfo propertyInfo)
        {
            if (propertyInfo == null)
                throw new ArgumentNullException(nameof(propertyInfo));

            var key = $"{propertyInfo.DeclaringType!.FullName}.{propertyInfo.Name}";

            return _getterCache.GetOrAdd(key, _ =>
            {
                var targetType = propertyInfo.DeclaringType!;

                var propertyGetter = propertyInfo.GetGetMethod();
                if (propertyGetter == null)
                    throw new InvalidOperationException($"Property '{propertyInfo.Name}' does not have a getter.");

                var targetParam = Expression.Parameter(typeof(object), "target");
                var targetCast = Expression.Convert(targetParam, targetType);

                var body = Expression.Convert(Expression.Call(targetCast, propertyGetter), typeof(object));

                return Expression.Lambda<Func<object, object?>>(body, targetParam).Compile();
            });
        }
    }
}
