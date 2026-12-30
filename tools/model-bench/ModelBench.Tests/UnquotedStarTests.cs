using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class UnquotedStarTests
{
    private const string Reason = "An unquoted * is a reason";

    [Theory]
    [InlineData(CopyKind.WithoutSkills, "dotnet test --filter-method *Fee*")]
    [InlineData(CopyKind.WithSkills, "dotnet test --filter-method *Fee*")]
    [InlineData(CopyKind.WithSkills, "ls *.md")]
    public void Assert_the_refusal_names_an_unquoted_star(CopyKind kind, string command) =>
        Assert.Contains(Reason, ReadRefusal(kind, command), StringComparison.Ordinal);

    [Theory]
    [InlineData(CopyKind.WithoutSkills, "curl '*Fee*'")]
    [InlineData(CopyKind.WithoutSkills, "curl example.com")]
    [InlineData(CopyKind.WithoutSkills, "dotnet build \"$HOME *\"")]
    [InlineData(CopyKind.WithSkills, "curl '*Fee*'")]
    [InlineData(CopyKind.WithSkills, "curl example.com")]
    [InlineData(CopyKind.WithSkills, "dotnet build \"$HOME *\"")]
    public void Assert_the_refusal_names_no_star_that_is_no_reason(CopyKind kind, string command) =>
        Assert.DoesNotContain(Reason, ReadRefusal(kind, command), StringComparison.Ordinal);

    private static string ReadRefusal(CopyKind kind, string command)
    {
        using GuardedCopy guarded = new GuardedCopy(kind);
        return Assert.IsType<Refused>(ShellRules.Judge(command, guarded.Scope)).Why;
    }
}
