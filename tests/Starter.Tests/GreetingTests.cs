using Starter.Core;

namespace Starter.Tests;

public class GreetingTests
{
    [Theory]
    [InlineData(null, "Hello!")]
    [InlineData("  ", "Hello!")]
    [InlineData(" Ada ", "Hello, Ada!")]
    public void Assert_the_greeting_holds_the_trimmed_name_if_there_is_one(string? name, string expected) =>
        Assert.Equal(expected, Greeting.Create(name));
}
