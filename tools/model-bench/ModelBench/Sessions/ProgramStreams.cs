using System.Diagnostics;

namespace ModelBench.Sessions;

internal sealed class ProgramStreams
{
    private readonly OutputBudget _budget;

    private readonly StreamCollector _output;

    private readonly StreamCollector _errors;

    private ProgramStreams(OutputBudget budget, StreamCollector output, StreamCollector errors)
    {
        _budget = budget;
        _output = output;
        _errors = errors;
    }

    public Task Closed { get; private init; } = Task.CompletedTask;

    public Task LastLine => _output.LastLine;

    public Task Overflow => _budget.Overflow;

    public string Output => _output.Text;

    public string Errors => _errors.Text;

    public static ProgramStreams Open(Process process, ProcessRequest request)
    {
        OutputBudget budget = new OutputBudget(request.OutputLimit);
        StreamCollector output = new StreamCollector(request.IsLastLine, budget);
        StreamCollector errors = new StreamCollector(_ => false, budget);
        return new ProgramStreams(budget, output, errors)
        {
            Closed = Task.WhenAll(
                WriteInputAsync(process.StandardInput, request.Input),
                output.CollectAsync(process.StandardOutput),
                errors.CollectAsync(process.StandardError)),
        };
    }

    private static async Task WriteInputAsync(StreamWriter input, string text)
    {
        try
        {
            await using (input)
            {
                await input.WriteAsync(text);
            }
        }
        catch (IOException)
        {
            // The program ended without reading all of its input: its exit code and output say why.
        }
    }
}
