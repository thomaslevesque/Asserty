using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Asserty.Assertions;

/// <summary>
/// Exposes a method to format values in assertion failure messages.
/// </summary>
public static class AssertionValueFormatter
{
    private const int InlineCollectionLimit = 3;
    private const int CollectionDisplayLimit = 5;
    private const int MaximumDepth = 16;
    private const string CycleMarker = "(cycle)";

    /// <summary>
    /// Format values to be included in assertion failure messages.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>A string representation of the value, suitable for including it in an assertion failure message.</returns>
    public static string Format(object? value)
    {
        var context = new FormattingContext();
        return context.FormatValue(value);
    }

    internal static string IndentMultiline(string text, int spaces)
    {
        var prefix = new string(' ', spaces);
        var builder = new StringBuilder();
        var firstLine = true;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            if (!firstLine)
                builder.Append(Environment.NewLine);

            if (!firstLine && line.Length > 0)
                builder.Append(prefix);

            builder.Append(line);
            firstLine = false;
        }
        return builder.ToString();
    }

    internal static string IndentAllLines(string text, int spaces)
    {
        var prefix = new string(' ', spaces);
        var builder = new StringBuilder();
        var firstLine = true;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            if (!firstLine)
                builder.Append(Environment.NewLine);

            if (line.Length > 0)
                builder.Append(prefix);

            builder.Append(line);
            firstLine = false;
        }
        return builder.ToString();
    }

    private static string FormatStringValue(string value) => $"\"{value.EscapeSpecialCharacters()}\"";

    private static string? GetTruncationText(int? knownCount, int shownCount)
    {
        if (knownCount is null)
            return "…";

        var remaining = knownCount.Value - shownCount;
        return remaining > 0 ? $"… ({remaining} more)" : null;
    }

    private static readonly SearchValues<char> CharactersToEscape = SearchValues.Create("\\\"\n\r\t\a\b\e\f\v\0");

    private static string EscapeSpecialCharacters(this string input)
    {
        if (input.AsSpan().IndexOfAny(CharactersToEscape) < 0)
            return input;

        var builder = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            var substitution = c switch
            {
                '\\' => @"\\",
                '\"' => @"\""",
                '\n' => @"\n",
                '\r' => @"\r",
                '\t' => @"\t",
                '\a' => @"\a",
                '\b' => @"\b",
                '\e' => @"\e",
                '\f' => @"\f",
                '\0' => @"\0",
                _ => null
            };
            if (substitution is null)
            {
                builder.Append(c);
            }
            else
            {
                builder.Append(substitution);
            }
        }
        return builder.ToString();
    }

    private sealed class FormattingContext
    {
        private static readonly Type[] TypesTreatedAsScalar =
        [
            typeof(MemberInfo),
            typeof(ParameterInfo),
            typeof(Assembly),
            typeof(Module),
            typeof(CustomAttributeData)
        ];

        private readonly HashSet<object> _activeReferences = new(ReferenceEqualityComparer.Instance);
        private int _depth;

        public string FormatValue(object? value)
        {
            if (value is null)
                return "(null)";

            if (value is string s)
                return FormatStringValue(s);

            if (IsScalar(value))
            {
                if (value is IFormattable formattable)
                    return formattable.ToString(null, CultureInfo.InvariantCulture);

                return value.ToString() ?? "";
            }

            if (_depth >= MaximumDepth)
                return "(max depth reached)";

            if (value is IDictionary dictionary)
                return FormatDictionary(dictionary);

            if (value is IEnumerable collection)
                return FormatCollection(collection);

            return FormatObject(value);
        }

        private static bool IsScalar(object value)
        {
            var type = value.GetType();
            if (typeof(IFormattable).IsAssignableFrom(type))
                return true;

            if (type.IsPrimitive || type.IsEnum)
                return true;

            return TypesTreatedAsScalar.Any(scalarType => scalarType.IsAssignableFrom(type));
        }

        private string FormatDictionary(IDictionary dictionary)
        {
            if (!_activeReferences.Add(dictionary))
                return CycleMarker;

            try
            {
                _depth++;
                var count = dictionary.Count;
                if (count == 0)
                    return "{}";

                var entryLimit = Math.Min(count, CollectionDisplayLimit);
                var entries = EnumerateDictionaryEntries(dictionary).Take(entryLimit).ToList();

                var formattedEntries = entries.Take(CollectionDisplayLimit)
                    .Select(entry => $"{FormatValue(entry.Key)} = {FormatValue(entry.Value)}")
                    .ToList();

                var truncation = GetTruncationText(count, formattedEntries.Count);

                var multiline = formattedEntries.Count > InlineCollectionLimit ||
                    formattedEntries.Any(entry => entry.Contains('\n'));
                if (truncation is not null)
                    multiline = true;

                if (!multiline)
                    return "{ " + string.Join(", ", formattedEntries) + " }";

                var builder = new StringBuilder();
                builder.Append("{");
                foreach (var entry in formattedEntries)
                {
                    builder.Append(Environment.NewLine);
                    builder.Append("  ");
                    builder.Append(IndentMultiline(entry, 2));
                    if (entry != formattedEntries[^1] || truncation is not null)
                        builder.Append(',');
                }
                if (truncation is not null)
                {
                    builder.Append(Environment.NewLine);
                    builder.Append("  ");
                    builder.Append(truncation);
                }
                builder.Append(Environment.NewLine);
                builder.Append('}');
                return builder.ToString();
            }
            finally
            {
                _depth--;
                _activeReferences.Remove(dictionary);
            }
        }

        private string FormatCollection(IEnumerable collection)
        {
            if (!_activeReferences.Add(collection))
                return CycleMarker;

            try
            {
                _depth++;
                var genericItems = collection.Cast<object?>();
                var hasKnownCount = false;
                var knownCount = 0;

                if (collection is IEnumerable<object?> genericCollection &&
                    genericCollection.TryGetNonEnumeratedCount(out knownCount))
                {
                    hasKnownCount = true;
                }
                else if (collection is ICollection countable)
                {
                    hasKnownCount = true;
                    knownCount = countable.Count;
                }
                else
                {
                    hasKnownCount = genericItems.TryGetNonEnumeratedCount(out knownCount);
                }

                var itemLimit = hasKnownCount && knownCount <= CollectionDisplayLimit
                    ? knownCount
                    : CollectionDisplayLimit + 1;

                var items = genericItems.Take(itemLimit).ToList();
                var formattedItems = items.Take(CollectionDisplayLimit)
                    .Select(FormatValue)
                    .ToList();

                if (formattedItems.Count == 0)
                    return "[]";

                var isTruncated = hasKnownCount || items.Count > CollectionDisplayLimit;
                var truncation = isTruncated
                    ? GetTruncationText(hasKnownCount ? knownCount : null, formattedItems.Count)
                    : null;

                var multiline = formattedItems.Count > InlineCollectionLimit ||
                    formattedItems.Any(item => item.Contains('\n')) ||
                    truncation is not null;

                if (!multiline)
                    return "[" + string.Join(", ", formattedItems) + "]";

                var builder = new StringBuilder();
                builder.Append("[");
                for (var i = 0; i < formattedItems.Count; i++)
                {
                    builder.Append(Environment.NewLine);
                    builder.Append("  ");
                    builder.Append(IndentMultiline(formattedItems[i], 2));
                    if (truncation is not null || i < formattedItems.Count - 1)
                        builder.Append(',');
                }
                if (truncation is not null)
                {
                    builder.Append(Environment.NewLine);
                    builder.Append("  ");
                    builder.Append(truncation);
                }
                builder.Append(Environment.NewLine);
                builder.Append(']');
                return builder.ToString();
            }
            finally
            {
                _depth--;
                _activeReferences.Remove(collection);
            }
        }

        private string FormatObject(object value)
        {
            if (!_activeReferences.Add(value))
                return CycleMarker;

            try
            {
                _depth++;
                var properties = value.GetType()
                    .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
                    .OrderBy(property => property.Name, StringComparer.Ordinal)
                    .ToList();

                var typeName = value.GetType().Name;
                if (properties.Count == 0)
                    return $"{typeName} {{ }}";

                var builder = new StringBuilder();
                builder.Append(typeName);
                builder.Append(" {");
                foreach (var property in properties)
                {
                    string formattedValue;
                    try
                    {
                        var propertyValue = property.GetValue(value);
                        formattedValue = FormatValue(propertyValue);
                    }
                    catch (TargetInvocationException ex)
                    {
                        var exception = ex.InnerException ?? ex;
                        formattedValue = $"(Failed to read value: {exception.GetType().Name}: {exception.Message})";
                    }
                    catch (Exception ex)
                    {
                        formattedValue = $"(Failed to read value: {ex.GetType().Name}: {ex.Message})";
                    }

                    builder.Append(Environment.NewLine);
                    builder.Append("  ");
                    builder.Append(property.Name);
                    builder.Append(" = ");
                    builder.Append(IndentMultiline(formattedValue, 2));
                }
                builder.Append(Environment.NewLine);
                builder.Append('}');
                return builder.ToString();
            }
            finally
            {
                _depth--;
                _activeReferences.Remove(value);
            }
        }

        private IEnumerable<DictionaryEntry> EnumerateDictionaryEntries(IDictionary dictionary)
        {
            IDictionaryEnumerator? enumerator = null;
            try
            {
                enumerator = dictionary.GetEnumerator();
                while (enumerator.MoveNext())
                    yield return enumerator.Entry;
            }
            finally
            {
                if (enumerator is IDisposable disposable)
                    disposable.Dispose();
            }
        }
    }
}
