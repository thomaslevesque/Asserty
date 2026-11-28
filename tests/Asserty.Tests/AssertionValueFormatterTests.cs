using System.Collections;
using Asserty.Assertions;

namespace Asserty.Tests;

public class AssertionValueFormatterTests
{
    [Fact]
    public void Format_Null_ReturnsNullPlaceholder()
    {
        var result = AssertionValueFormatter.Format(null);

        Assert.Equal("(null)", result);
    }

    [Theory]
    [InlineData("hello", "\"hello\"")]
    [InlineData("", "\"\"")]
    public void Format_String_WrapsInQuotes(string input, string expected)
    {
        var result = AssertionValueFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(@"C:\path\to\file", @"""C:\\path\\to\\file""")]
    [InlineData(@"He said ""hello""", @"""He said \""hello\""""")]
    [InlineData("line1\nline2", "\"line1\\nline2\"")]
    [InlineData("line1\rline2", "\"line1\\rline2\"")]
    [InlineData("col1\tcol2", "\"col1\\tcol2\"")]
    [InlineData("beep\a", "\"beep\\a\"")]
    [InlineData("text\b", "\"text\\b\"")]
    [InlineData("esc\e", "\"esc\\e\"")]
    [InlineData("page1\fpage2", "\"page1\\fpage2\"")]
    [InlineData("text\0end", "\"text\\0end\"")]
    [InlineData("line1\n\tline2\r\n", "\"line1\\n\\tline2\\r\\n\"")]
    public void Format_String_EscapesSpecialCharacters(string input, string expected)
    {
        var result = AssertionValueFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Format_EmptyCollection_ReturnsEmptyBrackets()
    {
        var result = AssertionValueFormatter.Format(new List<int>());

        Assert.Equal("[]", result);
    }

    [Fact]
    public void Format_CollectionWithOneElement_FormatsElement()
    {
        var result = AssertionValueFormatter.Format(new List<int> { 42 });

        Assert.Equal("[42]", result);
    }

    [Fact]
    public void Format_CollectionWithTwoElements_FormatsBothElements()
    {
        var result = AssertionValueFormatter.Format(new List<int> { 1, 2 });

        Assert.Equal("[1, 2]", result);
    }

    [Fact]
    public void Format_CollectionWithThreeElements_FormatsAllElements()
    {
        var result = AssertionValueFormatter.Format(new List<int> { 1, 2, 3 });

        Assert.Equal("[1, 2, 3]", result);
    }

    [Fact]
    public void Format_CollectionWithFiveShortElements_FormatsInline()
    {
        var result = AssertionValueFormatter.Format(Enumerable.Range(1, 5).ToArray());

        Assert.Equal("[1, 2, 3, 4, 5]", result);
    }

    [Fact]
    public void Format_CollectionWithManyElements_FormatsFirstFiveWithRemainingCount()
    {
        var result = AssertionValueFormatter.Format(Enumerable.Range(1, 7).ToArray());

        Assert.Equal("[1, 2, 3, 4, 5, … (2 more)]", result);
    }

    [Fact]
    public void Format_CollectionWithUnknownCount_FormatsFirstFiveWithUnknownRemainingMarker()
    {
        var result = AssertionValueFormatter.Format(new UnknownCountSequence());

        Assert.Equal("[1, 2, 3, 4, 5, …]", result);
    }

    [Fact]
    public void Format_CollectionWithUnknownCountAtLimit_DoesNotShowTruncation()
    {
        var result = AssertionValueFormatter.Format(Enumerable.Range(1, 5).Where(_ => true));

        Assert.Equal("[1, 2, 3, 4, 5]", result);
    }

    [Fact]
    public void Format_Collection_UsesTruncationMarkerInLength()
    {
        var result = AssertionValueFormatter.Format(Enumerable.Range(1000000, 6).ToArray());

        Assert.Equal(
            """
            [
              1000000,
              1000001,
              1000002,
              1000003,
              1000004,
              … (1 more)
            ]
            """, result);
    }

    [Fact]
    public void Format_CollectionWithLongStrings_FormatsMultiline()
    {
        var result = AssertionValueFormatter.Format(new[] { "abcdefghijklmnopqrstuvwxyz", "abcdefghijklmnopqrstuvwxyz" });

        Assert.Equal(
            """
            [
              "abcdefghijklmnopqrstuvwxyz",
              "abcdefghijklmnopqrstuvwxyz"
            ]
            """, result);
    }

    [Fact]
    public void Format_CollectionWithMultilineItem_FormatsMultilineEvenWhenShort()
    {
        var result = AssertionValueFormatter.Format(new[] { new Inner("x") });

        Assert.Equal(
            """
            [
              Inner {
                Name = "x"
              }
            ]
            """, result);
    }

    [Theory]
    [InlineData(46, false)]
    [InlineData(47, true)]
    public void Format_Collection_UsesFormattedLengthIncludingBrackets(int stringLength, bool multiline)
    {
        var value = new string('x', stringLength);
        var result = AssertionValueFormatter.Format(new[] { value });
        var expected = multiline
            ? $"""
               [
                 "{value}"
               ]
               """
            : $"[\"{value}\"]";

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Format_Collection_UsesEscapedStringLength()
    {
        var value = new string('\\', 24);
        var result = AssertionValueFormatter.Format(new[] { value });

        Assert.Equal(
            $"""
             [
               "{new string('\\', 48)}"
             ]
             """, result);
    }

    [Fact]
    public void Format_CollectionOfStrings_FormatsStringsWithQuotes()
    {
        var result = AssertionValueFormatter.Format(new List<string> { "one", "two", "three" });

        Assert.Equal("[\"one\", \"two\", \"three\"]", result);
    }

    [Fact]
    public void Format_CollectionWithNullElements_FormatsNullsAsPlaceholder()
    {
        var result = AssertionValueFormatter.Format(new List<string?> { "one", null, "three" });

        Assert.Equal("[\"one\", (null), \"three\"]", result);
    }

    [Fact]
    public void Format_Array_FormatsAsCollection()
    {
        var result = AssertionValueFormatter.Format(new[] { 1, 2, 3 });

        Assert.Equal("[1, 2, 3]", result);
    }

    [Fact]
    public void Format_CollectionOfMixedTypes_FormatsEachElementCorrectly()
    {
        var result = AssertionValueFormatter.Format(new List<object?> { 42, "hello", null });

        Assert.Equal("[42, \"hello\", (null)]", result);
    }

    [Fact]
    public void Format_Integer_UsesToString()
    {
        var result = AssertionValueFormatter.Format(42);

        Assert.Equal("42", result);
    }

    [Fact]
    public void Format_Boolean_UsesToString()
    {
        var result = AssertionValueFormatter.Format(true);

        Assert.Equal("True", result);
    }

    [Fact]
    public void Format_Double_UsesToString()
    {
        var result = AssertionValueFormatter.Format(3.14);

        Assert.Equal("3.14", result);
    }

    [Fact]
    public void Format_CustomObject_ShowsStructuredProperties()
    {
        var obj = new CustomObject("test");

        var result = AssertionValueFormatter.Format(obj);

        Assert.Equal(
            """
            CustomObject {
              Name = "test"
            }
            """, result);
    }

    [Fact]
    public void Format_NestedObject_ShowsTypeAndNestedProperties()
    {
        var result = AssertionValueFormatter.Format(new Outer(new Inner("test")));

        Assert.Equal(
            """
            Outer {
              Inner = Inner {
                Name = "test"
              }
            }
            """, result);
    }

    [Fact]
    public void Format_Dictionary_ShowsKeyValuePairs()
    {
        var result = AssertionValueFormatter.Format(new Dictionary<string, int>
        {
            ["one"] = 1,
            ["two"] = 2
        });

        Assert.Equal("{ \"one\" = 1, \"two\" = 2 }", result);
    }

    [Fact]
    public void Format_DictionaryWithFourShortEntries_FormatsInline()
    {
        var result = AssertionValueFormatter.Format(new Dictionary<int, int>
        {
            [1] = 1, [2] = 2, [3] = 3, [4] = 4
        });

        Assert.Equal("{ 1 = 1, 2 = 2, 3 = 3, 4 = 4 }", result);
    }

    [Fact]
    public void Format_DictionaryWithMultilineValue_FormatsMultiline()
    {
        var result = AssertionValueFormatter.Format(new Dictionary<string, Inner> { ["key"] = new("x") });

        Assert.Equal(
            """
            {
              "key" = Inner {
                Name = "x"
              }
            }
            """, result);
    }

    [Fact]
    public void Format_Dictionary_UsesFormattedLengthIncludingBracesAndPadding()
    {
        var inline = AssertionValueFormatter.Format(new Dictionary<string, string> { ["key"] = new string('x', 36) });
        var multiline = AssertionValueFormatter.Format(new Dictionary<string, string> { ["key"] = new string('x', 37) });

        Assert.Equal("{ \"key\" = \"" + new string('x', 36) + "\" }", inline);
        Assert.Equal(
            $$"""
            {
              "key" = "{{new string('x', 37)}}"
            }
            """, multiline);
    }

    [Fact]
    public void Format_DictionaryWithManyEntries_ShowsRemainingCount()
    {
        var result = AssertionValueFormatter.Format(new Dictionary<int, int>
        {
            [1] = 1,
            [2] = 2,
            [3] = 3,
            [4] = 4,
            [5] = 5,
            [6] = 6,
            [7] = 7
        });

        Assert.Equal("{ 1 = 1, 2 = 2, 3 = 3, 4 = 4, 5 = 5, … (2 more) }", result);
    }

    [Fact]
    public void Format_CyclicObject_ShowsCycleMarker()
    {
        var obj = new CyclicObject();
        obj.Child = obj;

        var result = AssertionValueFormatter.Format(obj);

        Assert.Equal(
            """
            CyclicObject {
              Child = (cycle)
            }
            """, result);
    }

    [Fact]
    public void Format_GetterException_ShowsFailureMarker()
    {
        var result = AssertionValueFormatter.Format(new ThrowingProperty());

        Assert.Equal(
            """
            ThrowingProperty {
              Name = (Failed to read value: InvalidOperationException: boom)
            }
            """, result);
    }

    [Fact]
    public void Format_Type_ShowsNamespaceQualifiedName()
    {
        var result = AssertionValueFormatter.Format(typeof(string));

        Assert.Equal("System.String", result);
    }

    [Fact]
    public void Format_PropertyInfo_TreatedAsScalar()
    {
        var property = typeof(CustomObject).GetProperty(nameof(CustomObject.Name))!;

        var result = AssertionValueFormatter.Format(property);

        Assert.Equal(property.ToString(), result);
    }

    private class CustomObject
    {
        public CustomObject(string name)
        {
            Name = name;
        }

        public string Name { get; }
        public override string ToString() => $"CustomObject: {Name}";
    }

    private class Outer(Inner inner)
    {
        public Inner Inner { get; } = inner;
    }

    private class Inner(string name)
    {
        public string Name { get; } = name;
    }

    private class CyclicObject
    {
        public CyclicObject? Child { get; set; }
    }

    private class ThrowingProperty
    {
        public string Name => throw new InvalidOperationException("boom");
    }

    private class UnknownCountSequence : IEnumerable<int>
    {
        public IEnumerator<int> GetEnumerator()
        {
            for (var i = 1; i <= 6; i++)
                yield return i;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
