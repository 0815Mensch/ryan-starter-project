namespace Starter.Core;

public static class Greeting
{
    public static string Create(string? name) => string.IsNullOrWhiteSpace(name) ? "Hello!" : $"Hello, {name.Trim()}!";
}
