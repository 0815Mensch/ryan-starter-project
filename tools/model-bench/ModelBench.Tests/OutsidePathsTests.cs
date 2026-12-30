using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class OutsidePathsTests : IDisposable
{
    private const string CopyMark = "<copy>";

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-paths");

    private readonly TemporaryFolder _otherFolder = TemporaryFolder.Create("test-other");

    private readonly PathScope _scope;

    public OutsidePathsTests()
    {
        Directory.CreateDirectory(Copy);
        _scope = new PathScope(
            WorkFolder: _workFolder.Path,
            SessionOutputFolder: Path.Combine(_otherFolder.Path, "this-session", "tool-results"),
            IsShellClosedIn: false);
    }

    private string Copy => Path.Combine(_workFolder.Path, "copy");

    public void Dispose()
    {
        _workFolder.Dispose();
        _otherFolder.Dispose();
    }

    [Theory]
    [InlineData("Read", """{"file_path":"src/Loans.cs"}""")]
    [InlineData("Read", """{"file_path":"./src/../README.md"}""")]
    [InlineData("Read", """{"file_path":"src\\Loans.cs"}""")]
    [InlineData("Read", """{"file_path":"<copy>/src/Loans.cs"}""")]
    [InlineData("Read", """{"file_path":"..src/~Loans.cs"}""")]
    [InlineData("Edit", """{"file_path":"<copy>/README.md","old_string":"/etc/x","new_string":"../../../x"}""")]
    [InlineData("Write", """{"file_path":"../tmp/notes.txt","content":"/etc/x"}""")]
    [InlineData("Write", """{"file_path":"$TMPDIR/notes.txt"}""")]
    [InlineData("Glob", """{"pattern":"**/*.cs"}""")]
    [InlineData("Glob", """{"pattern":"../../*.md","path":"src/Loans"}""")]
    [InlineData("Glob", """{"pattern":"<copy>/**/*.cs","path":""}""")]
    [InlineData("Grep", """{"pattern":"/etc/x","path":"src","glob":"/**/*.cs"}""")]
    [InlineData("Read", """{"file_path":7}""")]
    [InlineData("Read", "{}")]
    public void Assert_paths_inside_the_work_folder_pass(string tool, string input) =>
        Assert.Empty(Find(tool, input));

    [Theory]
    [InlineData("Read", "../../x")]
    [InlineData("Read", "src/../../../x")]
    [InlineData("Read", @"..\..\x")]
    [InlineData("Edit", "/etc/x")]
    [InlineData("Write", "/tmp/x")]
    [InlineData("Read", @"C:\x")]
    [InlineData("Read", "C:/x")]
    [InlineData("Read", "/c/x")]
    [InlineData("Read", @"\\server\x")]
    [InlineData("Read", "~")]
    [InlineData("Read", "~/x")]
    [InlineData("Read", "$HOME/x")]
    [InlineData("Read", "${HOME}/x")]
    [InlineData("Read", @"%USERPROFILE%\x")]
    [InlineData("Read", "$TMPDIR/../../x")]
    [InlineData("Read", "/")]
    [InlineData("Read", "<copy>/../../x")]
    [InlineData("Read", "x\0/../../../y")]
    [InlineData("Read", " /etc/x")]
    [InlineData("Read", "\n~/x ")]
    [InlineData("Read", "///server/share")]
    [InlineData("Read", @"\\\\server\share")]
    [InlineData("Read", "\0\\\\server\\share")]
    public void Assert_outside_files_are_found(string tool, string path)
    {
        string given = Fill(path);

        Assert.Equal([$"{tool}: {given}"], Find(tool, JsonSerializer.Serialize(new { file_path = given })));
    }

    [Theory]
    [InlineData("Glob", """{"pattern":"../../**"}""", "../../**")]
    [InlineData("Glob", """{"pattern":"/**/*.cs"}""", "/**/*.cs")]
    [InlineData("Glob", """{"pattern":"../../../*","path":"src"}""", "../../../*")]
    [InlineData("Glob", """{"pattern":"/etc/*","path":"src"}""", "/etc/*")]
    [InlineData("Glob", """{"pattern":"*","path":"//server/share"}""", "//server/share")]
    [InlineData("Grep", """{"pattern":"x","path":"/etc"}""", "/etc")]
    public void Assert_outside_searches_are_found(string tool, string input, string path) =>
        Assert.Equal([$"{tool}: {path}"], Find(tool, input));

    [Fact]
    public void Assert_a_sibling_that_starts_with_the_name_of_the_work_folder_is_found()
    {
        string sibling = _workFolder.Path + "-2/x";

        Assert.Equal([$"Read: {sibling}"], FindFile(sibling));
    }

    [Fact]
    public void Assert_another_case_is_the_same_folder_on_Windows_only()
    {
        string path = Path.Combine(_workFolder.Path.ToUpperInvariant(), "copy");

        Assert.Equal(OperatingSystem.IsWindows(), FindFile(path).Count == 0);
    }

    [Theory]
    [InlineData("/dev/null")]
    [InlineData("NUL")]
    [InlineData("nul")]
    public void Assert_the_null_device_passes(string device)
    {
        Assert.Empty(FindFile(device));
        Assert.Empty(FindInCommand($"dotnet build > {device} 2>{device}"));
    }

    [Theory]
    [InlineData("this-session/tool-results/b1.txt", true)]
    [InlineData("this-session/tool-results/../b1.txt", false)]
    [InlineData("other-session/tool-results/b1.txt", false)]
    public void Assert_only_this_sessions_output_files_pass(string file, bool passes)
    {
        string path = Path.Combine(_otherFolder.Path, file);

        Assert.Equal(passes, FindFile(path).Count == 0);
    }

    [Fact]
    public void Assert_a_session_without_an_output_folder_has_no_exception()
    {
        IReadOnlyList<string> found = OutsidePaths.FindInCalls(
            [CreateCall("Read", """{"file_path":"/etc/x"}""")],
            _scope with { SessionOutputFolder = "" });

        Assert.Equal(["Read: /etc/x"], found);
    }

    [Theory]
    [InlineData("cat /etc/x", "/etc/x")]
    [InlineData("ls ~", "~")]
    [InlineData("ls ../..", "../..")]
    [InlineData("cat \"$HOME/x\"", "$HOME/x")]
    [InlineData("cat '/etc/my file'", "/etc/my file")]
    [InlineData(@"type C:\x", @"C:\x")]
    [InlineData("cat /c/x", "/c/x")]
    [InlineData("dotnet build -o /tmp/x", "/tmp/x")]
    [InlineData("dotnet build --output=/tmp/x", "/tmp/x")]
    [InlineData("dotnet build -p:OutDir=/tmp/x", "/tmp/x")]
    [InlineData("LOG=/tmp/x dotnet build", "/tmp/x")]
    [InlineData("dotnet build >/tmp/x", "/tmp/x")]
    [InlineData("echo done > /tmp/x", "/tmp/x")]
    [InlineData("dotnet build;cat /etc/x", "/etc/x")]
    [InlineData("echo $(cat /etc/x)", "/etc/x")]
    [InlineData("grep -rn /class/ /etc/x", "/etc/x")]
    [InlineData("grep -rn -A 3 /class/ /etc/x", "/etc/x")]
    [InlineData("grep 2>/dev/null /class/ /etc/x", "/etc/x")]
    [InlineData("grep -rf /etc/x src", "/etc/x")]
    [InlineData("grep -f/etc/x src", "/etc/x")]
    [InlineData("grep -rnf/etc/x src", "/etc/x")]
    [InlineData("grep -f../../x src", "../../x")]
    [InlineData("grep '-f/etc/my file' src", "/etc/my file")]
    [InlineData("rg -f/etc/x src", "/etc/x")]
    [InlineData("sed -nf/etc/x src/Loan.cs", "/etc/x")]
    [InlineData("awk -f/etc/x src/Loan.cs", "/etc/x")]
    [InlineData("dotnet build -orc:/tmp/x", "/tmp/x")]
    [InlineData("dotnet build -outputResultsCache:/tmp/x", "/tmp/x")]
    [InlineData("dotnet build -property:OutDir=/tmp/x", "/tmp/x")]
    [InlineData("grep -fC:/x src", "C:/x")]
    [InlineData(@"grep -f'C:\x' src", @"C:\x")]
    [InlineData("grep -fE:/x src", "E:/x")]
    [InlineData("rg -fC:/x src", "C:/x")]
    [InlineData("sed -nfC:/x src/Loan.cs", "C:/x")]
    [InlineData("grep -efoo:bar /etc/x", "/etc/x")]
    [InlineData("grep -e/class/ /etc/x", "/etc/x")]
    [InlineData("grep -fwords /etc/x", "/etc/x")]
    [InlineData("cut -d/ -f1 /etc/x", "/etc/x")]
    [InlineData("grep -e /a/ -e /b/ /etc/x", "/etc/x")]
    [InlineData("rg --files /etc/x", "/etc/x")]
    [InlineData("grep --regexp=x /etc/x", "/etc/x")]
    [InlineData("grep --color x /etc/x", "/etc/x")]
    [InlineData("git log --pretty /etc/x", "/etc/x")]
    [InlineData("git log --pretty --output=/etc/x", "/etc/x")]
    [InlineData("perl /etc/x", "/etc/x")]
    [InlineData("ls -e /etc/x", "/etc/x")]
    [InlineData("cd src && cat ../../../x", "../../../x")]
    [InlineData("cd /etc && cat x", "/etc")]
    [InlineData("cd //server/share && cat x", "//server/share")]
    [InlineData("cat <<END > /tmp/x\n// text\nEND\n", "/tmp/x")]
    [InlineData("cat <<'END'\n// text\nEND\ncat /etc/x", "/etc/x")]
    public void Assert_a_refused_command_with_an_outside_path_is_found(string command, string path) =>
        Assert.Equal([$"Bash: {path}"], FindInCommand(command));

    [Theory]
    [InlineData("cd \"<copy>\" && dotnet build src/Shed.csproj 2>&1 | tail -n 20")]
    [InlineData("ls ..")]
    [InlineData("cd src/Loans && cat ../../README.md")]
    [InlineData("dotnet build /p:NoWarn=1 /nologo //v:q")]
    [InlineData("grep -rn \"/// <summary>\" src")]
    [InlineData("find . -name '*.cs' | xargs grep -n '//'")]
    [InlineData("sed -n '/class Loan/,/^}/p' src/Loan.cs")]
    [InlineData("grep -rnA 3 \"/// <summary>\" src")]
    [InlineData("cut -d/ -f2 src/Loan.cs")]
    [InlineData("cut -sd/ -f2 src/Loan.cs")]
    [InlineData("awk -F/ '{print $1}' src/Loan.cs")]
    [InlineData("awk -vOFS=/ '{print $1}' src/Loan.cs")]
    [InlineData("grep -e/class/ src/Loan.cs")]
    [InlineData("grep -A3 '// Arrange' src/Loan.cs")]
    [InlineData("grep -fwords.txt src/Loan.cs")]
    [InlineData("rg -g/src/* Loan")]
    [InlineData("git log -S/class/")]
    [InlineData("dotnet test -nologo --filter-query \"/*/*/LoanTests/*\"")]
    [InlineData("grep -m 1 '// Arrange' src/Loan.cs")]
    [InlineData("grep --include '*.cs' '// Arrange' src")]
    [InlineData("grep 2>/dev/null '// Arrange' src")]
    [InlineData("rg -t cs '// Arrange'")]
    [InlineData("rg --max-depth 2 -M 100 --type-not md '// Arrange'")]
    [InlineData("rg --files -g '/src/*'")]
    [InlineData("grep --color=never --context 3 '// Arrange' src/Loan.cs")]
    [InlineData("dotnet test --treenode-filter \"/*/*/LoanTests/*\"")]
    [InlineData("awk -F ':' '/Loan/ {print $1}' src/Loan.cs")]
    [InlineData("perl -pe '/Loan/' src/Loan.cs")]
    [InlineData("find . -path '/src/*' -exec grep '// Arrange' {} +")]
    [InlineData("dotnet test --filter-query \"/*/*/LoanTests/*\"")]
    [InlineData("dotnet test --filter-query=/*/*/LoanTests/*")]
    [InlineData("git log --format=\"// %s\"")]
    [InlineData("cat <<< '// text'")]
    [InlineData("sed -e '/a/d' -e '/b/d' src/Loan.cs")]
    [InlineData("echo \"/// a comment\" >> src/Loan.cs")]
    [InlineData("ls src | tr / .")]
    [InlineData("cat > src/Loan.cs <<'END'\n/// <summary>\n</Project>\nEND\n")]
    [InlineData("cat <<< text\n# see /etc/x\nls src")]
    [InlineData("curl https://example.com/x")]
    [InlineData("python3 -c \"\n/x\n\"")]
    [InlineData("\"")]
    [InlineData("")]
    public void Assert_a_command_without_an_outside_path_passes(string command) =>
        Assert.Empty(FindInCommand(command));

    [Fact]
    public void Assert_a_very_long_word_is_read()
    {
        string longWord = new string('x', count: 5_000);

        Assert.Empty(FindInCommand($"echo {longWord}; cat {longWord}"));
    }

    [Fact]
    public void Assert_a_very_long_path_that_is_not_there_is_read()
    {
        string longPath = string.Join('/', Enumerable.Repeat("missing", count: 1_000));

        Assert.Empty(FindInCommand($"cat {longPath}"));
    }

    [Theory]
    [InlineData("a folder with spaces")]
    [InlineData("shed")]
    public void Assert_the_quoted_work_folder_passes_in_a_command(string name)
    {
        PathScope scope = _scope with { WorkFolder = Path.Combine(_workFolder.Path, name) };
        string copy = Path.Combine(scope.WorkFolder, "copy");
        ToolCall quoted = CreateCommand($"cat \"{copy}/README.md\"");
        ToolCall escaped = CreateCommand($"cat {copy.Replace(" ", "\\ ", StringComparison.Ordinal)}/README.md");

        Assert.Empty(OutsidePaths.FindInCalls([quoted, escaped], scope));
    }

    [Fact]
    public void Assert_a_link_out_of_the_copy_is_found()
    {
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "shortcut"), _otherFolder.Path);
        LinkOrSkip.CreateFileLink(Path.Combine(Copy, "missing.txt"), Path.Combine(_otherFolder.Path, "new.txt"));

        Assert.Equal(["Read: shortcut/x"], FindFile("shortcut/x"));
        Assert.Equal(["Read: missing.txt"], FindFile("missing.txt"));
        Assert.Equal(["Bash: shortcut/Shed.csproj"], FindInCommand("dotnet build shortcut/Shed.csproj"));
    }

    [Fact]
    public void Assert_a_link_that_stays_in_the_copy_passes()
    {
        Directory.CreateDirectory(Path.Combine(Copy, "src"));
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "shortcut"), "src");

        Assert.Empty(FindFile("shortcut/Loans.cs"));
    }

    [Fact]
    public void Assert_links_in_a_circle_end()
    {
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "there"), "back/again");
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "back"), "there");

        Assert.Empty(FindFile("there/x"));
    }

    [Fact]
    public void Assert_a_work_folder_behind_a_link_is_the_same_folder()
    {
        string link = Path.Combine(_otherFolder.Path, "link");
        LinkOrSkip.CreateFolderLink(link, _workFolder.Path);

        PathScope scope = _scope with { WorkFolder = link };

        Assert.Empty(OutsidePaths.FindInCalls([CreateFileCall(Path.Combine(Copy, "README.md"))], scope));
    }

    [Fact]
    public void Assert_each_path_is_named_once()
    {
        ToolCall call = CreateFileCall("/etc/x");

        Assert.Equal(["Read: /etc/x"], OutsidePaths.FindInCalls([call, call with { Id = "toolu_second" }], _scope));
    }

    private static ToolCall CreateCall(string tool, string input) =>
        new ToolCall(Id: "toolu_1", Name: tool, Input: JsonElement.Parse(input));

    private static ToolCall CreateFileCall(string path) =>
        CreateCall("Read", JsonSerializer.Serialize(new { file_path = path }));

    private static ToolCall CreateCommand(string command) =>
        CreateCall("Bash", JsonSerializer.Serialize(new { command }));

    private IReadOnlyList<string> FindFile(string path) => OutsidePaths.FindInCalls([CreateFileCall(path)], _scope);

    private IReadOnlyList<string> FindInCommand(string command) =>
        OutsidePaths.FindInCalls([CreateCommand(Fill(command))], _scope);

    private IReadOnlyList<string> Find(string tool, string input) =>
        OutsidePaths.FindInCalls([CreateCall(tool, Fill(input))], _scope);

    private string Fill(string text) =>
        text.Replace(CopyMark, Copy.Replace('\\', '/'), StringComparison.Ordinal);
}
