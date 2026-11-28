namespace Asserty.Tests;

public class EitherTests
{
    [Theory]
    [InlineData("hello")]
    [InlineData(null)]
    public void Either_Should_Pass_When_Any_Assertion_Passes(string? value)
    {
        Verify.That(() => value.Should().Either(s => s.BeNull(), s => s.HaveLength(5))).Passes();
    }

    [Fact]
    public void Either_Should_Fail_When_All_Assertions_Fail()
    {
        string value = "foo";
        Verify.That(() => value.Should().Either(s => s.BeNull(), s => s.HaveLength(5))).Fails(
            """
            Expected either of multiple assertions to pass, but none does. Assertion failure messages:
            - Expected `value` to be null, but it's not. Actual value: "foo"
            - Expected `value` to have a length of 5 characters, but its length is 3. Actual value: "foo"
            """);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData(null)]
    public void Either_Should_Pass_When_Any_Negative_Assertion_Passes(string? value)
    {
        Verify.That(() => value.Should().Either(s => s.Not.BeNull(), s => s.Not.HaveLength(5))).Passes();
    }

    [Fact]
    public void Either_Should_Fail_When_All_Negative_Assertions_Pass()
    {
        string value = "hello";
        Verify.That(() => value.Should().Either(s => s.Not.StartWith("hell"), s => s.Not.HaveLength(5))).Fails(
            """
            Expected either of multiple assertions to pass, but none does. Assertion failure messages:
            - Expected `value` not to start with "hell", but it does. Actual value: "hello"
            - Expected `value` not to have a length of 5 characters, but it does. Actual value: "hello"
            """);
    }

    [Fact]
    public void Either_Should_Indent_Multiline_Values()
    {
        var value = new Person("Ada");
        Verify.That(() => value.Should().Either(s => s.BeEqualTo(new Person("Grace")))).Fails(
            """
            Expected either of multiple assertions to pass, but none does. Assertion failure messages:
            - Expected `value` to be equal to Person {
                  Name = "Grace"
                }, but it's not. Actual value:
                Person {
                  Name = "Ada"
                }
            """);
    }

    private class Person(string name)
    {
        public string Name { get; } = name;
    }
}
