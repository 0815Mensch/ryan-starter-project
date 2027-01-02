using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;

namespace ModelBench;

public sealed partial class CommandLine
{
    private async Task<ExitCode> ReportAsync(string resultsFolder, RepositoryFiles files)
    {
        ReportInputs inputs = ReportInputs.Read(files, resultsFolder);
        CampaignState campaign = CampaignState.Read(files, inputs.CurrentTicketKeys) with
        {
            SpecTicketHashes = inputs.CurrentSpecTicketKeys,
        };
        string report = Printable.Clean(Report.Write(inputs) + campaign.Describe());
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, Report.FileName), report);
        await _output.WriteAsync(report);
        return ExitCode.Done;
    }
}
