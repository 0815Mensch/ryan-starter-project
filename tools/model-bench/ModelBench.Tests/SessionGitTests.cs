using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SessionGitTests : IDisposable
{
    private static readonly string Planted = Path.Combine("info", "planted");

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-session-git");

    private readonly Workspace _workspace;

    public SessionGitTests() =>
        _workspace = Workspace.Create(_repository.Files, _repository.ReadTicket(), _folder);

    public void Dispose()
    {
        _folder.Dispose();
        _repository.Dispose();
    }

    [Theory]
    [InlineData(true, "haiku@low", true)]
    [InlineData(false, "haiku@low", false)]
    [InlineData(true, "gpt-oss:20b@nothink", false)]
    public async Task Assert_only_a_claude_session_with_a_git_folder_of_its_own_hands_its_history_out(
        bool keepsWorkFolder,
        string model,
        bool isHandedOut)
    {
        using RunRecord record = new RunRecord(Path.Combine(_folder.Path, "run"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "guard"));
        MockSessions sessions = new MockSessions(_ =>
        {
            TestFile.Write(Path.Combine(_workspace.WorkFolder, "session.git", Planted), "");
            return MockSessions.Finish("");
        });

        await HoldSession(sessions, ModelChoice.Parse(model), keepsWorkFolder, record).AskAsync("");

        Assert.Equal(isHandedOut, File.Exists(Path.Combine(_workspace.Root, ".git", Planted)));
    }

    [Fact]
    public async Task Assert_history_of_a_session_that_filled_the_drive_is_not_handed_back()
    {
        using RunRecord record = new RunRecord(Path.Combine(_folder.Path, "run"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "guard"));
        MockSessions sessions = new MockSessions(_ =>
        {
            TestFile.Write(Path.Combine(_workspace.WorkFolder, "session.git", Planted), "");
            return new FilledDisk(Output: "", Errors: "");
        });

        await HoldSession(sessions, ModelChoice.Parse("haiku"), keepsWorkFolder: true, record).AskAsync("");

        Assert.False(File.Exists(Path.Combine(_workspace.Root, ".git", Planted)));
    }

    [Fact]
    public async Task Assert_history_above_the_size_limit_is_not_handed_back_and_fails_the_session()
    {
        using RunRecord record = new RunRecord(Path.Combine(_folder.Path, "run"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "guard"));
        MockSessions sessions = new MockSessions(_ =>
        {
            string planted = Path.Combine(_workspace.WorkFolder, "session.git", Planted);
            TestFile.Write(planted, "");
            using FileStream content = File.OpenWrite(planted);
            content.SetLength(WorkSize.MaxBytes + 1);
            return MockReviewedRun.Finish("session", "haiku", "Done.");
        });

        SessionOutcome outcome =
            await HoldSession(sessions, ModelChoice.Parse("haiku"), keepsWorkFolder: true, record).AskAsync("");

        Assert.Equal(new ModelFailed(FailReason.SizeLimit), outcome);
        Assert.False(File.Exists(Path.Combine(_workspace.Root, ".git", Planted)));
    }

    [Fact]
    public void Assert_history_is_not_written_into_a_folder_behind_a_link()
    {
        string outside = Path.Combine(_folder.Path, "outside");
        string kept = Path.Combine(outside, "kept");
        TestFile.Write(kept, "");
        TestFile.Write(Path.Combine(_workspace.WorkFolder, "session.git", Planted), "");
        string gitFolder = Path.Combine(_workspace.Root, ".git");
        Directory.Move(gitFolder, Path.Combine(_folder.Path, "moved"));
        LinkOrSkip.CreateFolderLink(gitFolder, outside);

        SessionGit.HandBack(_workspace);

        Assert.Equal([kept], Directory.GetFiles(outside, "*", SearchOption.AllDirectories));
    }

    private RoleSession HoldSession(
        MockSessions sessions,
        ModelChoice model,
        bool keepsWorkFolder,
        RunRecord record) => new RoleSession(
            sessions,
            new SessionRequest(
                Folder: _workspace.Root,
                TempFolder: _workspace.TempFolder,
                Model: model,
                ExactModel: MockSessions.ExactModel,
                Role: Role.Writer,
                Prompt: "",
                ResumeId: "",
                TurnsLeft: 1,
                TimeLeft: TimeSpan.FromMinutes(1),
                ExtraEnvironment: _workspace.GitEnvironment,
                SettingsFile: Path.Combine(_folder.Path, "guard", "settings.json"),
                Skills: SkillSet.None),
            new GuardedPlace(
                _workspace,
                new GuardFiles(SettingsFile: "", LogFile: Path.Combine(_folder.Path, "guard", GuardHook.LogFileName)),
                ShellWrapper.None with { KeepsWorkFolder = keepsWorkFolder }),
            new Budget(new Limits(Turns: 5, SessionMinutes: 5, BuildMinutes: 1), new Spent()),
            record);
}
