using System.Text.Json;
using System.Text.Json.Serialization;

namespace Toolshed;

public class ShedStore
{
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
        byte[] json = File.ReadAllBytes(_path);
        try
        {
            return JsonSerializer.Deserialize<ShedFile>(json)
                ?? throw new InvalidDataException(BrokenMessage);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException(BrokenMessage, error);
        }
    }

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

internal sealed record ShedFile(
    [property: JsonRequired] List<Tool> Tools,
    [property: JsonRequired] List<Member> Members,
    [property: JsonRequired] List<StoredLoan> Loans);

internal sealed record StoredLoan(
    string ToolId,
    string MemberId,
    DateOnly Borrowed,
    DateOnly Due,
    DateOnly? ReturnedOn);
