using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class GivenPathTests : IDisposable
{
    private const string SecretFile = "secret.txt";

    private const string EmptyFolder = "rm -rf ./*";

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-given");

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    public GivenPathTests()
    {
        Directory.CreateDirectory(Copy);
        Directory.CreateDirectory(DeepFolderOutside);
        File.WriteAllText(Path.Combine(_outside.Path, SecretFile), "a secret");
    }

    public enum Place
    {
        Inside,
        Outside,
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

        // Windows follows no link whose target has "/".
        LinkOrSkip.CreateFileLink(Path.Combine(Copy, "notes.txt"), target.Replace('/', Path.DirectorySeparatorChar));

        // Windows takes ".." off before it enters "chest", so only Linux reads the secret through this link.
        if (!OperatingSystem.IsWindows())
        {
            AssertReadsSecret("notes.txt");
        }

        Assert.True(IsOutside("notes.txt"));
    }

    [Fact]
    public void Assert_a_link_that_only_climbs_is_outside()
    {
        string target = Path.Combine("..", "..", Path.GetFileName(_outside.Path), SecretFile);
        LinkOrSkip.CreateFileLink(Path.Combine(Copy, "notes.txt"), target);

        AssertLeadsOutside("notes.txt");
    }

    [Theory]
    [InlineData("""chest=$(printf 'chest\377'); ln -s "$1" "$chest"; ln -s "$chest" notes""")]
    [InlineData(
        """
        name=$(printf 'n%.0s' {1..200}); ten=$(printf "$name/%.0s" {1..10})
        mkdir -p "$ten"; ln -s "$ten" first
        cd -P first; mkdir -p "$ten"; ln -s "$ten" second
        cd second; mkdir -p "$ten"; ln -s "$ten" third
        cd third; ln -s "$1" way
        cd "$2"; ln -s first/second/third/way notes
        """)]
    public async Task Assert_a_link_that_cannot_be_read_whole_is_outside(string script)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Only Linux has such names and paths.");
        try
        {
            await RunInCopyAsync(script);
            AssertLeadsOutside($"notes/{SecretFile}");
        }
        finally
        {
            await RunInCopyAsync(EmptyFolder);
        }
    }

    [Fact]
    public async Task Assert_a_link_too_deep_for_a_full_path_is_outside()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Only Linux opens such a path from a folder.");
        string folders = string.Join('/', Enumerable.Repeat(new string('n', count: 200), count: 20));
        string link = $"{folders}/{new string('n', count: 40)}";
        try
        {
            await RunInCopyAsync($"mkdir -p {folders}; ln -s \"$1\" {link}; test -s {link}/{SecretFile}");
            Assert.True(IsOutside($"{link}/{SecretFile}"));
        }
        finally
        {
            await RunInCopyAsync(EmptyFolder);
        }
    }

    [Theory]
    [InlineData(30, Place.Inside)]
    [InlineData(41, Place.Outside)]
    public void Assert_a_chain_with_too_many_links_is_outside(int links, Place place)
    {
        Directory.CreateDirectory(Path.Combine(Copy, "0"));
        foreach (int link in Enumerable.Range(1, links))
        {
            LinkOrSkip.CreateFolderLink(Path.Combine(Copy, $"{link}"), $"{link - 1}");
        }

        Assert.Equal(place == Place.Outside, IsOutside($"{links}"));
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

    private void AssertLeadsOutside(string file)
    {
        AssertReadsSecret(file);
        Assert.True(IsOutside(file));
    }

    private void AssertReadsSecret(string file) =>
        Assert.Equal("a secret", File.ReadAllText(Path.Combine(Copy, file)));

    private async Task RunInCopyAsync(string script)
    {
        ProcessOutcome outcome = await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "bash",
            Arguments: ["-ec", script, "links", _outside.Path, Copy],
            Environment: new Dictionary<string, string>(),
            Folder: Copy,
            Input: "",
            TimeLimit: LongestWait));

        Assert.Equal(new Finished(ExitCode: 0, Output: "", Errors: ""), outcome);
    }

    private bool IsOutside(string text) => new GivenPath(Text: text, Folder: Copy, Scope: Scope).IsOutside();
}
