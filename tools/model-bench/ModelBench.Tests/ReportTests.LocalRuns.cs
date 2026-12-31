using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReportTests
{
    [Fact]
    public void Assert_the_report_shows_what_each_local_setup_used()
    {
        ModelShare partly = new ModelShare(Bytes: 1000, GraphicsBytes: 485);
        LocalLoad small = new LocalLoad(Role.Writer, "gpt-oss:20b", 64_000, 9000, partly, IsPromptRefused: false);
        RunResult first = Passed with { Setup = "gpt-oss_20b", LocalLoads = [small] };
        RunResult second = first with
        {
            Repeat = 2,
            LocalLoads = [small with { LargestPromptTokens = 61_000, IsPromptRefused = true }],
        };

        string report = Write(first, second);

        Assert.Equal(["64,000"], ReportColumns.Read(report, "Context size"));
        Assert.Equal(["61,000"], ReportColumns.Read(report, "Largest prompt"));
        Assert.Equal(["48%"], ReportColumns.Read(report, "On graphics card"));
        Assert.Equal(["52%"], ReportColumns.Read(report, "On processor"));
        Assert.Contains(
            $"refused as too long:\n- gpt-oss_20b, {TicketName}, run 2",
            report,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_an_unknown_share_or_prompt_size_is_shown_as_unknown()
    {
        LocalLoad unknown = new LocalLoad(Role.Writer, "gpt-oss:20b", 64_000, 0, Share: null, IsPromptRefused: false);

        string report = Write(Passed with { LocalLoads = [unknown] });

        Assert.Equal(["-"], ReportColumns.Read(report, "Largest prompt"));
        Assert.Equal(["-"], ReportColumns.Read(report, "On graphics card"));
        Assert.Equal(["-"], ReportColumns.Read(report, "On processor"));
        Assert.Contains("No prompt was refused as too long.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_report_shows_the_minutes_per_run()
    {
        string report = Write(
            Passed with { WallTime = TimeSpan.FromMinutes(2) },
            Passed with { Repeat = 2, WallTime = TimeSpan.FromMinutes(5) });

        Assert.Equal(["3.5"], ReportColumns.Read(report, "Minutes per run"));
    }
}
