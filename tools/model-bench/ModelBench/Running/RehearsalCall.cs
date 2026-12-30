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
            if (argument == ListFlag)
            {
                isListOnly = true;
            }
            else if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                options.AddRange(ReadOption(argument, left));
            }
            else
            {
                models.Add(argument);
            }
        }

        return new RehearsalCall(ReadModel(models), isListOnly, CheckTickets(options));
    }

    private static string[] ReadOption(string name, Queue<string> left)
    {
        if (name == Option)
        {
            return [];
        }

        return PassedOn.Contains(name)
            ? [name, ReviewCall.ReadValue(name, left)]
            : throw new FormatException($"{Option} takes no {name}: it fixes its setups and where results go.");
    }

    private static ModelChoice ReadModel(List<string> models)
    {
        if (models.Count > 1)
        {
            throw new FormatException($"{Option} takes one model.");
        }

        string text = models.Count == 0 ? DefaultModel : models[0];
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
