using ModelBench.Running;

namespace ModelBench;

public sealed partial class CommandLine
{
    private const string PackFlag = "--pack";

    private async Task<ExitCode> PackAsync(string resultsFolder)
    {
        Packed packed = new ResultPack(resultsFolder).Write();
        await _output.WriteLineAsync(packed.Count == 0
            ? $"Nothing to pack in {resultsFolder}."
            : $"Packed {packed.Count} files into {packed.File}. A cloud session hands it out before it ends.");
        return ExitCode.Done;
    }
}
