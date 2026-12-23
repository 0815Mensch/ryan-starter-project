using Starter.Core;

namespace Starter.Tests;

public class GreetingTests
{
    [Theory]
    [InlineData(null, "Hello!")]
    [InlineData("  ", "Hello!")]
    [InlineData(" Ada ", "Hello, Ada!")]
    public void Greets(string? name, string expected) => Assert.Equal(expected, Greeting.For(name));
}
