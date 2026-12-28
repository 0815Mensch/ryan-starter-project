using System.Text.Json;

namespace Toolshed;

public class ShedStore
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly string _path;
    private readonly Action<string, byte[]> _writeAllBytes;

    public ShedStore(string path)
        : this(path, File.WriteAllBytes)
    {
    }

    public ShedStore(string path, Action<string, byte[]> writeAllBytes)
    {
        _path = path;
        _writeAllBytes = writeAllBytes;
    }

    public void Save(ShedState state)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(ToFile(state));
        _writeAllBytes(_path, json);
    }

    public ShedState Load()
    {
        if (!File.Exists(_path))
        {
            return new ShedState(Tools: [], Members: [], Loans: []);
        }

        ShedFile file = ReadFile();
        return new ShedState(
            Tools: file.Tools,
            Members: file.Members,
            Loans: [.. file.Loans.Select(ToLoan)]);
    }

    private ShedFile ReadFile()
    {
        ShedFile file = ParseFile(File.ReadAllBytes(_path));
        if (HasNullEntry(file))
        {
            throw new InvalidDataException(BrokenMessage);
        }

        return file;
    }

    private ShedFile ParseFile(byte[] json)
    {
        try
        {
            return JsonSerializer.Deserialize<ShedFile>(json, ReadOptions)
                ?? throw new InvalidDataException(BrokenMessage);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException(BrokenMessage, error);
        }
    }

    private static bool HasNullEntry(ShedFile file) =>
        file.Tools.Exists(tool => tool is null)
        || file.Members.Exists(member => member is null)
        || file.Loans.Exists(loan => loan is null);

    private string BrokenMessage => $"The shed file {_path} cannot be read. It was not changed.";

    private static ShedFile ToFile(ShedState state) => new(
        Tools: [.. state.Tools],
        Members: [.. state.Members],
        Loans: [.. state.Loans.Select(ToStored)]);

    private static StoredLoan ToStored(Loan loan) => new(
        ToolId: loan.ToolId,
        MemberId: loan.MemberId,
        Borrowed: loan.Borrowed,
        Due: loan.Due,
        ReturnedOn: loan.State switch
        {
            ReturnState.ReturnedOn returned => returned.Day,
            _ => null,
        });

    private static Loan ToLoan(StoredLoan stored) => new(
        ToolId: stored.ToolId,
        MemberId: stored.MemberId,
        Borrowed: stored.Borrowed,
        Due: stored.Due,
        State: stored.ReturnedOn switch
        {
            DateOnly day => new ReturnState.ReturnedOn(day),
            null => new ReturnState.Open(),
        });
}

internal sealed record ShedFile(List<Tool> Tools, List<Member> Members, List<StoredLoan> Loans);

internal sealed record StoredLoan(
    string ToolId,
    string MemberId,
    DateOnly Borrowed,
    DateOnly Due,
    DateOnly? ReturnedOn);
