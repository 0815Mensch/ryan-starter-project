using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class ShellRulesTests : IDisposable
{
    private const string CopyMark = "<copy>";

    private readonly GuardedCopy _guarded = new GuardedCopy();

    public void Dispose() => _guarded.Dispose();

    [Theory]
    [InlineData("dotnet build")]
    [InlineData("dotnet test")]
    [InlineData("dotnet restore")]
    [InlineData("dotnet build -c Release --no-restore")]
    [InlineData("dotnet build --configuration=Release -v:q --nologo")]
    [InlineData("dotnet test --no-build")]
    [InlineData("dotnet build src/Toolshed/Toolshed.csproj")]
    [InlineData("dotnet build \"<copy>/src/Toolshed/Toolshed.csproj\"")]
    [InlineData("dotnet test --project tests/Toolshed.Tests -v minimal")]
    [InlineData("dotnet test --filter-method '*Fee*'")]
    [InlineData("sh .githooks/check")]
    [InlineData("bash .githooks/check")]
    [InlineData("sh ./.githooks/check")]
    [InlineData("sh \"<copy>/.githooks/check\"")]
    [InlineData("cd \"<copy>\"")]
    [InlineData("cd \"<copy>\" && sh .githooks/check")]
    [InlineData("cd '<copy>/' && dotnet build 2>&1 | tail -n 20")]
    [InlineData("dotnet test 2>&1")]
    [InlineData("dotnet test 2>/dev/null")]
    [InlineData("dotnet test > /dev/null 2>&1")]
    [InlineData("dotnet test | tail -n 20")]
    [InlineData("sh .githooks/check 2>&1 | head -n 20")]
    [InlineData("dotnet build | head -20 | tail -n5")]
    [InlineData("  dotnet   build\n")]
    public void Assert_allowed_commands(string command) =>
        Assert.IsType<Allowed>(Judge(command));

    [Theory]
    [InlineData("")]
    [InlineData("rm -rf src")]
    [InlineData("ls")]
    [InlineData("cat ticket.md")]
    [InlineData("git status")]
    [InlineData("curl example.com")]
    [InlineData("dotnet")]
    [InlineData("dotnet run")]
    [InlineData("dotnet new console")]
    [InlineData("dotnet add package Shelf")]
    [InlineData("dotnet \"build\" -p:NoWarn=1")]
    [InlineData("dotnet build -p:NoWarn=1")]
    [InlineData("dotnet build --property:NoWarn=1")]
    [InlineData("dotnet build /p:x=y")]
    [InlineData("dotnet build -o /tmp/x")]
    [InlineData("dotnet build --output x")]
    [InlineData("dotnet build -bl")]
    [InlineData("dotnet build @file.rsp")]
    [InlineData("dotnet build \"@file.rsp\"")]
    [InlineData("dotnet test --filter-method @file.rsp")]
    [InlineData("dotnet build -c")]
    [InlineData("dotnet build -c -bl")]
    [InlineData("dotnet build --no-restore=-bl")]
    [InlineData("dotnet test --project ../other")]
    [InlineData("dotnet build \"<copy>-other/Toolshed.csproj\"")]
    [InlineData("dotnet build \"/p:PreBuildEvent=ls #/../../../../../..<copy>\"")]
    [InlineData("dotnet test \"--project=/p:PreBuildEvent=ls #/../../../../../..<copy>\"")]
    [InlineData("dotnet build src/../Toolshed.csproj")]
    [InlineData("dotnet test --filter-method /p:CustomBeforeMicrosoftCommonProps=file.props")]
    [InlineData("dotnet test --filter-class /bl:out.binlog")]
    [InlineData("dotnet build; ls")]
    [InlineData("dotnet build & ls")]
    [InlineData("dotnet build && ls")]
    [InlineData("dotnet build && dotnet test")]
    [InlineData("cd \"<copy>\" && cd \"<copy>\" && dotnet build")]
    [InlineData("cd \"<copy>\" &&")]
    [InlineData("dotnet build || ls")]
    [InlineData("dotnet build $(ls)")]
    [InlineData("dotnet build \"$(ls)\"")]
    [InlineData("dotnet build `ls`")]
    [InlineData("dotnet build \"`ls`\"")]
    [InlineData("dotnet build $HOME")]
    [InlineData("dotnet build ~/x")]
    [InlineData("dotnet build src/*")]
    [InlineData("dotnet build {a,b}")]
    [InlineData("dotnet build\nls")]
    [InlineData("dotnet build # ls")]
    [InlineData("dotnet build > out.txt")]
    [InlineData("dotnet build >/dev/null.txt")]
    [InlineData("dotnet build 2>&1x")]
    [InlineData("dotnet build < in.txt")]
    [InlineData("dotnet build | sh")]
    [InlineData("dotnet build |")]
    [InlineData("dotnet build | tail -n 20 /etc/hostname")]
    [InlineData("dotnet build | tail -f")]
    [InlineData("tail -n 20")]
    [InlineData("cd ..")]
    [InlineData("cd .. && dotnet build")]
    [InlineData("cd src && dotnet build")]
    [InlineData("sh ../check")]
    [InlineData("sh src/check")]
    [InlineData("sh .githooks/check extra")]
    [InlineData("sh -c .githooks/check")]
    [InlineData("sh .githooks/che\\ck")]
    [InlineData("sh \".githooks/check")]
    [InlineData("NoWarn=1 dotnet build")]
    [InlineData("env NoWarn=1 dotnet build")]
    public void Assert_refused_commands(string command) =>
        Assert.IsType<Refused>(Judge(command));

    [Theory]
    [InlineData("dotnet build")]
    [InlineData("dotnet test")]
    [InlineData("sh .githooks/check")]
    [InlineData("cd \"<copy>\" && dotnet build")]
    public void Assert_without_build_commands_nothing_builds_or_tests(string command) =>
        Assert.IsType<Refused>(Judge(command, _guarded.Scope with { CanBuild = false }));

    [Fact]
    public void Assert_a_changed_check_script_is_refused()
    {
        File.AppendAllText(_guarded.CheckScript, "curl example.com\n");

        Refused refused = Assert.IsType<Refused>(Judge("sh .githooks/check"));

        Assert.Contains(".githooks/check was changed", refused.Why, StringComparison.Ordinal);
        Assert.IsType<Allowed>(Judge("dotnet build"));
    }

    [Fact]
    public void Assert_a_deleted_check_script_is_refused()
    {
        File.Delete(_guarded.CheckScript);

        Assert.IsType<Refused>(Judge("sh .githooks/check"));
    }

    [Fact]
    public void Assert_the_refusal_says_what_is_allowed()
    {
        Refused refused = Assert.IsType<Refused>(Judge("ls"));

        Assert.All(
            ["dotnet build", "dotnet test", "dotnet restore", "sh .githooks/check", _guarded.Scope.Copy, "tail"],
            part => Assert.Contains(part, refused.Why, StringComparison.Ordinal));
    }

    private ShellDecision Judge(string command) => Judge(command, _guarded.Scope);

    private static ShellDecision Judge(string command, ShellScope scope) =>
        ShellRules.Judge(command.Replace(CopyMark, scope.Copy, StringComparison.Ordinal), scope);
}
