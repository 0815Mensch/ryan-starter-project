namespace Toolshed.Tests.Hidden;

public sealed class SafeSaveTests : IDisposable
{
    private const string DrillId = "drill-1";
    private const string MemberId = "member-1";
    private const string OldName = "Ada";
    private const string NewName = "Bärbel";
    private const int NoStop = 0;

    private readonly string _root;
    private readonly string _folder;
    private readonly string _path;
    private readonly MockWriter _writer;
    private readonly ShedStore _store;

    public SafeSaveTests()
    {
        _root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        _folder = Path.Combine(_root, "live");
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "shed.json");
        _writer = new MockWriter(_folder, Path.Combine(_root, "at-stop"));
        _store = new ShedStore(_path, _writer.WriteAllBytes);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Assert_an_interrupted_save_keeps_the_old_state()
    {
        _store.Save(CreateState(OldName));
        _writer.StopOnWrite(1);

        Assert.Throws<IOException>(() => _store.Save(CreateState(NewName)));

        AssertLoaded(CreateState(OldName), _folder);
        AssertLoaded(CreateState(OldName), _writer.FolderAfterRestart);
    }

    [Fact]
    public void Assert_an_interrupted_first_save_loads_as_empty()
    {
        _writer.StopOnWrite(1);

        Assert.Throws<IOException>(() => _store.Save(CreateState(NewName)));

        AssertLoaded(CreateEmptyState(), _folder);
        AssertLoaded(CreateEmptyState(), _writer.FolderAfterRestart);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Assert_a_stop_at_any_write_leaves_a_complete_state(int write)
    {
        _store.Save(CreateState(OldName));
        _writer.StopOnWrite(write);

        Exception? error = Record.Exception(() => _store.Save(CreateState(NewName)));

        Assert.Equal(_writer.HasStopped, error is IOException);
        string[] complete = [Describe(CreateState(OldName)), Describe(CreateState(NewName))];
        Assert.Contains(DescribeLoaded(_folder), complete);
        Assert.Contains(DescribeLoaded(_writer.FolderAfterRestart), complete);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Assert_a_stop_in_the_first_save_leaves_a_complete_state(int write)
    {
        _writer.StopOnWrite(write);

        Exception? error = Record.Exception(() => _store.Save(CreateState(NewName)));

        Assert.Equal(_writer.HasStopped, error is IOException);
        string[] complete = [Describe(CreateEmptyState()), Describe(CreateState(NewName))];
        Assert.Contains(DescribeLoaded(_folder), complete);
        Assert.Contains(DescribeLoaded(_writer.FolderAfterRestart), complete);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Assert_a_save_after_an_interrupted_one_works(int write)
    {
        _store.Save(CreateState(OldName));
        _writer.StopOnWrite(write);
        Record.Exception(() => _store.Save(CreateState(NewName)));
        _writer.StopOnWrite(NoStop);

        _store.Save(CreateState(NewName));

        AssertLoaded(CreateState(NewName), _folder);
        Assert.Equal([_path], Directory.GetFileSystemEntries(_folder));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Assert_a_save_after_the_program_ended_leaves_only_the_shed_file(int write)
    {
        _store.Save(CreateState(OldName));
        _writer.StopOnWrite(write);
        Record.Exception(() => _store.Save(CreateState(NewName)));
        string restartedPath = Path.Combine(_writer.FolderAfterRestart, Path.GetFileName(_path));

        new ShedStore(restartedPath).Save(CreateState(NewName));

        AssertLoaded(CreateState(NewName), _writer.FolderAfterRestart);
        Assert.Equal([restartedPath], Directory.GetFileSystemEntries(_writer.FolderAfterRestart));
    }

    [Fact]
    public void Assert_good_saves_leave_only_the_shed_file()
    {
        _store.Save(CreateState(OldName));

        _store.Save(CreateState(NewName));

        AssertLoaded(CreateState(NewName), _folder);
        Assert.Equal([_path], Directory.GetFileSystemEntries(_folder));
    }

    [Fact]
    public void Assert_a_broken_file_is_still_refused()
    {
        File.WriteAllText(_path, "not a shed file");

        Assert.Throws<InvalidDataException>(() => _store.Load());
    }

    private ShedState Load(string folder) =>
        new ShedStore(Path.Combine(folder, Path.GetFileName(_path))).Load();

    private string DescribeLoaded(string folder) => Describe(Load(folder));

    private void AssertLoaded(ShedState expected, string folder) =>
        Assert.Equal(Describe(expected), DescribeLoaded(folder));

    private static string Describe(ShedState state) => string.Join(
        '|',
        [
            .. state.Tools.Select(tool => tool.ToString()),
            .. state.Members.Select(member => member.ToString()),
            .. state.Loans.Select(loan => loan.ToString()),
        ]);

    private static ShedState CreateEmptyState() => new ShedState(Tools: [], Members: [], Loans: []);

    private static ShedState CreateState(string memberName)
    {
        DateOnly borrowed = new DateOnly(year: 2026, month: 3, day: 2);
        Loan loan = new Loan(
            ToolId: DrillId,
            MemberId: MemberId,
            Borrowed: borrowed,
            Due: borrowed.AddDays(LoanRegister.LoanDays),
            State: new ReturnState.Open());
        return new ShedState(
            Tools: [new Tool(Id: DrillId, Name: "Cordless Drill")],
            Members: [new Member(Id: MemberId, Name: memberName)],
            Loans: [loan]);
    }

    private sealed class MockWriter
    {
        private readonly string _liveFolder;
        private readonly string _copyFolder;
        private int _writesUntilStop;

        public MockWriter(string liveFolder, string copyFolder)
        {
            _liveFolder = liveFolder;
            _copyFolder = copyFolder;
            FolderAfterRestart = liveFolder;
        }

        public string FolderAfterRestart { get; private set; }

        public bool HasStopped => FolderAfterRestart == _copyFolder;

        public void StopOnWrite(int write) => _writesUntilStop = write;

        public void WriteAllBytes(string path, byte[] bytes)
        {
            _writesUntilStop--;
            if (_writesUntilStop == 0)
            {
                File.WriteAllBytes(path, bytes[..(bytes.Length / 2)]);
                CopyFolder();
                throw new IOException("The disk is full.");
            }

            File.WriteAllBytes(path, bytes);
        }

        private void CopyFolder()
        {
            Directory.CreateDirectory(_copyFolder);
            foreach (string file in Directory.GetFiles(_liveFolder, "*", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(_copyFolder, Path.GetRelativePath(_liveFolder, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }

            FolderAfterRestart = _copyFolder;
        }
    }
}
