// Copyright (c) 2026. All rights reserved.

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Extend the same public-value owner used by contract comparison. Serializing
// a base-typed property directly would omit derived length/access requirements.
internal static partial class IcContractStructuralComparer
{
    internal static JsonElement FrozenContract(object? value)
    {
        return IcFrozenOracle.Element(FreezePublicValue(value));
    }

    private static object? FreezePublicValue(object? value)
    {
        if (value is null)
        {
            return null;
        }
        Type type = value.GetType();
        if (value is string || type.IsPrimitive || type.IsEnum ||
            value is decimal or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or Guid)
        {
            return value;
        }
        if (value is JsonElement element)
        {
            return element.Clone();
        }
        if (value is IDictionary dictionary)
        {
            Dictionary<string, object?> entries = new(StringComparer.Ordinal);
            foreach (DictionaryEntry entry in dictionary)
            {
                string key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture)
                    ?? throw new InvalidDataException("Null contract dictionary key.");
                entries.Add(key, FreezePublicValue(entry.Value));
            }
            return entries;
        }
        if (value is IEnumerable sequence)
        {
            object?[] items = [.. sequence.Cast<object?>().Select(FreezePublicValue)];
            return items;
        }
        Dictionary<string, object?> properties = new(StringComparer.Ordinal)
        {
            ["$type"] = type.FullName ?? type.Name,
        };
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.GetIndexParameters().Length == 0 && property.GetMethod?.IsPublic == true)
            .OrderBy(static property => property.Name, StringComparer.Ordinal))
        {
            properties.Add(JsonNamingPolicy.CamelCase.ConvertName(property.Name), FreezePublicValue(property.GetValue(value)));
        }
        return properties;
    }
}
