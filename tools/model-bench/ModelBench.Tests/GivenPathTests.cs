using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class GivenPathTests : IDisposable
{
    private const string SecretFile = "secret.txt";

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-given");

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    public GivenPathTests()
    {
        Directory.CreateDirectory(Copy);
        Directory.CreateDirectory(DeepFolderOutside);
        File.WriteAllText(Path.Combine(_outside.Path, SecretFile), "a secret");
    }

    private string Copy => Workspace.LocateCopyFolder(_workFolder.Path);

    private string DeepFolderOutside => Path.Combine(_outside.Path, "attic", "chest");

    private PathScope Scope =>
        new PathScope(WorkFolder: _workFolder.Path, SessionOutputFolder: "", IsShellClosedIn: true);

    public void Dispose()
    {
        _workFolder.Dispose();
        _outside.Dispose();
    }

    [Theory]
    [InlineData("chest/../../secret.txt")]
    [InlineData("./chest/./../../secret.txt")]
    public void Assert_a_link_that_climbs_out_of_another_link_is_outside(string target)
    {
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "chest"), DeepFolderOutside);
        LinkOrSkip.CreateFileLink(Path.Combine(Copy, "notes.txt"), target);

        Assert.True(IsOutside("notes.txt"));
    }

    [Fact]
    public void Assert_a_link_that_climbs_inside_the_copy_is_not_outside()
    {
        Directory.CreateDirectory(Path.Combine(Copy, "src", "Shed"));
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "shed"), "src/Shed");
        LinkOrSkip.CreateFileLink(Path.Combine(Copy, "notes.txt"), "shed/../Loans.cs");

        Assert.False(IsOutside("notes.txt"));
    }

    [Theory]
    [InlineData(@"shed\notes.txt")]
    [InlineData("$TMPDIR")]
    [InlineData("%TEMP%")]
    [InlineData("NUL")]
    [InlineData("notes ")]
    public void Assert_a_link_with_a_name_that_reads_like_something_else_is_outside(string name)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no such file names.");
        LinkOrSkip.CreateFolderLink($"{Copy}/{name}", _outside.Path);

        Assert.True(IsOutside(name));
    }

    [Fact]
    public void Assert_a_link_whose_target_starts_with_two_slashes_is_followed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Two slashes name a server on Windows.");
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "chest"), DeepFolderOutside);
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "notes"), $"/{Copy}/chest");

        Assert.True(IsOutside("notes"));
    }

    [Fact]
    public void Assert_a_pattern_below_a_folder_named_like_a_variable_is_outside()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Only Linux takes the name as it is.");
        Directory.CreateDirectory(Path.Combine(Copy, "$TMPDIR"));
        LinkOrSkip.CreateFolderLink(Path.Combine(Copy, "$TMPDIR", "chest"), DeepFolderOutside);
        JsonElement input = JsonElement.Parse("""{"path":"$TMPDIR","pattern":"chest/*"}""");

        IReadOnlyList<string> found =
            OutsidePaths.FindInCalls([new ToolCall(Id: "toolu_glob", Name: "Glob", Input: input)], Scope);

        Assert.Equal(["Glob: chest/*"], found);
    }

    private bool IsOutside(string text) => new GivenPath(Text: text, Folder: Copy, Scope: Scope).IsOutside();
}
