using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed record RehearsalCall(ModelChoice Model, bool IsListOnly, IReadOnlyList<string> Options)
{
    public const string Option = "--rehearse";

    public const string DefaultTicket = "3-1-tool-condition";

    private const string ListFlag = "--list";

    private const string TicketOption = "--ticket";

    private const string DefaultModel = "gpt-oss:20b";

    private static readonly string[] PassedOn =
    [
        TicketOption,
        SharedOptions.MaxTurns,
        SharedOptions.SessionMinutes,
        SharedOptions.BuildMinutes,
    ];

    public static RehearsalCall Read(IReadOnlyList<string> arguments)
    {
        List<string> models = [];
        List<string> options = [];
        bool isListOnly = false;
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? argument))
        {
            switch (argument)
            {
                case ListFlag:
                    isListOnly = true;
                    break;
                case Option:
                    break;
                case string option when option.StartsWith("--", StringComparison.Ordinal):
                    options.AddRange(ReadOption(option, left));
                    break;
                default:
                    models.Add(argument);
                    break;
            }
        }

        return new RehearsalCall(ReadModel(models), isListOnly, CheckTickets(options));
    }

    private static string[] ReadOption(string name, Queue<string> left) =>
        PassedOn.Contains(name)
            ? [name, ReviewCall.ReadValue(name, left)]
            : throw new FormatException($"{Option} takes no {name}: it fixes its setups and where results go.");

    private static ModelChoice ReadModel(List<string> models)
    {
        string text = models switch
        {
            [] => DefaultModel,
            [string only] => only,
            _ => throw new FormatException($"{Option} takes one model."),
        };
        ModelChoice model = ModelChoice.Parse(text.Replace('=', ':'));
        return model.IsLocal
            ? model
            : throw new FormatException($"{Option} needs a local model: the wrappers run no other. Got {text}.");
    }

    private static List<string> CheckTickets(List<string> options) =>
        options.Count(option => option == TicketOption) > 1
            ? throw new FormatException($"{Option} takes one {TicketOption}.")
            : options;
}
