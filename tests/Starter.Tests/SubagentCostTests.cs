using System.Diagnostics;
using System.Text.Json;

namespace Starter.Tests;

public sealed class SubagentCostTests : IDisposable
{
    private const string ToolFile = "subagent-cost/SubagentCost.cs";
    private const string Session = "kitchen";
    private const string Sonnet = "claude-sonnet-5-6";
    private const string Haiku = "claude-haiku-5-5";
    private const string Opus = "claude-opus-5-6";
    private const int Million = 1_000_000;

    private readonly string _config = Directory.CreateTempSubdirectory("subagent-cost-").FullName;

    public void Dispose() => TempFolder.Delete(_config);

    [Fact]
    public void Assert_each_kind_of_token_has_its_own_price()
    {
        WriteMain(Call("writer", Sonnet, new Tokens()));
        WriteAgent("one", Call("priced-apart", Sonnet, new Tokens
        {
            Input = Million,
            CacheWrite5m = 2 * Million,
            CacheWrite1h = 3 * Million,
            CacheRead = 4 * Million,
            Output = 5 * Million,
        }));

        ProgramRun run = RunTool();

        Assert.Equal(
            """
            agent-one claude-sonnet-5-6: $69.4000
            subagents: $69.4000
            main claude-sonnet-5-6: $0.0000
            session: $69.4000

            """.ReplaceLineEndings("\n"),
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_call_written_on_several_lines_counts_once_with_its_last_usage()
    {
        WriteMain(Call("writer", Sonnet, new Tokens()));
        WriteAgent(
            "one",
            Call("soup-in-parts", Sonnet, new Tokens { Output = 1 }),
            Call("soup-in-parts", Sonnet, new Tokens { Output = Million }));

        ProgramRun run = RunTool();

        Assert.Contains("subagents: $10.0000\n", run.Output);
    }

    [Fact]
    public void Assert_the_subagents_the_main_transcript_and_the_session_have_their_own_sums()
    {
        WriteMain(Call("writer", Opus, new Tokens { Input = Million }));
        WriteAgent("one", Call("soup", Sonnet, new Tokens { Input = Million }));
        WriteAgent("two", Call("bread", Opus, new Tokens { Output = Million }));

        ProgramRun run = RunTool();

        Assert.Equal(
            """
            agent-one claude-sonnet-5-6: $2.0000
            agent-two claude-opus-5-6: $20.0000
            subagents: $22.0000
            main claude-opus-5-6: $4.0000
            session: $26.0000

            """.ReplaceLineEndings("\n"),
            run.Output);
    }

    [Fact]
    public void Assert_a_call_a_subagent_copied_from_the_main_transcript_counts_only_there()
    {
        WriteMain(Call("copied-from-writer", Sonnet, new Tokens { Input = Million }));
        WriteAgent(
            "fork",
            Call("copied-from-writer", Sonnet, new Tokens { Input = Million }),
            Call("own", Sonnet, new Tokens { Output = Million }));

        ProgramRun run = RunTool();

        Assert.Contains("subagents: $10.0000\n", run.Output);
        Assert.Contains("session: $12.0000\n", run.Output);
    }

    [Fact]
    public void Assert_every_subagent_counts_once_however_deep_its_transcript_lies()
    {
        WriteMain(Call("writer", Sonnet, new Tokens { Input = Million }));
        WriteAgent("soup", Call("soup", Sonnet, new Tokens { Input = Million }));
        WriteAgent(
            "waiter",
            Call("soup", Sonnet, new Tokens { Input = Million }),
            Call("bread", Sonnet, new Tokens { Input = Million }));
        WriteNestedAgent("cook", Call("salt", Sonnet, new Tokens { Input = Million }));

        ProgramRun run = RunTool();

        Assert.Equal(
            """
            agent-soup claude-sonnet-5-6: $2.0000
            agent-waiter claude-sonnet-5-6: $2.0000
            agent-cook claude-sonnet-5-6: $2.0000
            subagents: $6.0000
            main claude-sonnet-5-6: $2.0000
            session: $8.0000

            """.ReplaceLineEndings("\n"),
            run.Output);
    }

    [Fact]
    public void Assert_a_model_without_a_price_is_named_in_every_sum_it_is_missing_from()
    {
        WriteMain(Call("writer", Sonnet, new Tokens { Input = Million }));
        WriteAgent(
            "one",
            Call("unpriced-soup", "claude-soup-9", new Tokens { Input = Million }),
            Call("priced-bread", Sonnet, new Tokens { Input = Million }));

        ProgramRun run = RunTool();

        Assert.Equal(
            """
            agent-one claude-sonnet-5-6, claude-soup-9: $2.0000 (not priced: claude-soup-9)
            subagents: $2.0000 (not priced: claude-soup-9)
            main claude-sonnet-5-6: $2.0000
            session: $4.0000 (not priced: claude-soup-9)

            """.ReplaceLineEndings("\n"),
            run.Output);
    }

    [Theory]
    [InlineData(100_000, "subagents: $0.0100\n")]
    [InlineData(100_001, "subagents: $0.0500\n")]
    public void Assert_haiku_costs_more_above_100000_prompt_tokens(int promptTokens, string sum)
    {
        WriteMain(Call("writer", Haiku, new Tokens()));
        WriteAgent("one", Call("long-recipe", Haiku, new Tokens { Input = promptTokens }));

        ProgramRun run = RunTool();

        Assert.Contains(sum, run.Output);
    }

    [Fact]
    public void Assert_cached_tokens_count_towards_the_length_of_a_haiku_prompt()
    {
        WriteMain(Call("writer", Haiku, new Tokens()));
        WriteAgent("one", Call("cached-recipe", Haiku, new Tokens
        {
            Input = 1,
            CacheWrite5m = 20_000,
            CacheWrite1h = 20_000,
            CacheRead = 60_000,
        }));

        ProgramRun run = RunTool();

        Assert.Contains("subagents: $0.0355\n", run.Output);
    }

    [Theory]
    [InlineData("fast", "global", "subagents: $8.0000\n")]
    [InlineData("standard", "us", "subagents: $4.4000\n")]
    [InlineData("fast", "us", "subagents: $8.8000\n")]
    public void Assert_fast_mode_and_us_inference_raise_the_price(string speed, string region, string sum)
    {
        WriteMain(Call("writer", Opus, new Tokens()));
        WriteAgent("one", Call("rushed-order", Opus, new Tokens { Input = Million, Speed = speed, Region = region }));

        ProgramRun run = RunTool();

        Assert.Contains(sum, run.Output);
    }

    [Fact]
    public void Assert_fast_mode_of_a_model_without_a_fast_price_is_not_priced()
    {
        WriteMain(Call("writer", Sonnet, new Tokens()));
        WriteAgent("one", Call("rushed-order", Sonnet, new Tokens { Input = Million, Speed = "fast" }));

        ProgramRun run = RunTool();

        Assert.Contains("subagents: $0.0000 (not priced: claude-sonnet-5-6 fast)\n", run.Output);
    }

    [Fact]
    public void Assert_a_model_with_a_date_has_the_price_of_the_model()
    {
        WriteMain(Call("writer", Sonnet, new Tokens()));
        WriteAgent("one", Call("dated-recipe", "claude-haiku-4-5-20251001", new Tokens { Input = Million }));

        ProgramRun run = RunTool();

        Assert.Contains("subagents: $1.0000\n", run.Output);
    }

    [Fact]
    public void Assert_a_message_claude_code_made_up_itself_is_left_out()
    {
        WriteMain(Call("writer", Sonnet, new Tokens()));
        WriteAgent("one", Call("made-up", "<synthetic>", new Tokens()), Call("soup", Sonnet, new Tokens()));

        ProgramRun run = RunTool();

        Assert.Contains("agent-one claude-sonnet-5-6: $0.0000\n", run.Output);
    }

    [Fact]
    public void Assert_a_line_still_being_written_is_left_out()
    {
        WriteMain(Call("writer", Sonnet, new Tokens { Input = Million }));
        File.AppendAllText(Path.Combine(ProjectFolder(), $"{Session}.jsonl"), """{"type":"assist""");

        ProgramRun run = RunTool();

        Assert.Contains("session: $2.0000\n", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_lines_that_are_no_answer_of_a_model_are_left_out()
    {
        WriteMain(
            """{"type":"queue-operation"}""",
            """{"type":"user","message":{"role":"user","content":"soup"}}""",
            Call("writer", Sonnet, new Tokens { Input = Million }));

        ProgramRun run = RunTool();

        Assert.Contains("session: $2.0000\n", run.Output);
    }

    [Fact]
    public void Assert_a_missing_session_id_is_an_error()
    {
        ProgramRun run = RunTool(session: "");

        Assert.Equal("", run.Output);
        Assert.Equal("CLAUDE_CODE_SESSION_ID is not set: run this in a Claude Code session\n", run.Errors);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_session_without_a_transcript_is_an_error()
    {
        ProgramRun run = RunTool();

        Assert.Equal("", run.Output);
        Assert.StartsWith("No transcript of session 'kitchen' (CLAUDE_CODE_SESSION_ID)", run.Errors);
        Assert.Equal(1, run.ExitCode);
    }

    private static string Call(string id, string model, Tokens tokens) => JsonSerializer.Serialize(new
    {
        type = "assistant",
        message = new
        {
            id,
            model,
            usage = new
            {
                input_tokens = tokens.Input,
                cache_creation_input_tokens = tokens.CacheWrite5m + tokens.CacheWrite1h,
                cache_read_input_tokens = tokens.CacheRead,
                output_tokens = tokens.Output,
                cache_creation = new
                {
                    ephemeral_5m_input_tokens = tokens.CacheWrite5m,
                    ephemeral_1h_input_tokens = tokens.CacheWrite1h,
                },
                speed = tokens.Speed,
                inference_geo = tokens.Region,
            },
        },
    });

    private string ProjectFolder() =>
        Directory.CreateDirectory(Path.Combine(_config, "projects", "-home-cook")).FullName;

    private void WriteMain(params string[] lines) =>
        File.WriteAllText(Path.Combine(ProjectFolder(), $"{Session}.jsonl"), JoinLines(lines));

    private void WriteAgent(string name, params string[] lines) => WriteTranscript(SubagentFolder(), name, lines);

    private void WriteNestedAgent(string name, params string[] lines) =>
        WriteTranscript(Path.Combine(SubagentFolder(), "workflows", "dinner"), name, lines);

    private string SubagentFolder() => Path.Combine(ProjectFolder(), Session, "subagents");

    private static void WriteTranscript(string folder, string name, string[] lines)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"agent-{name}.jsonl"), JoinLines(lines));
    }

    private static string JoinLines(string[] lines) => string.Concat(lines.Select(line => $"{line}\n"));

    private ProgramRun RunTool(string session = Session)
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(toolFile: ToolFile, workingFolder: _config);
        start.Environment["CLAUDE_CONFIG_DIR"] = _config;
        start.Environment["CLAUDE_CODE_SESSION_ID"] = session;
        return ProgramRun.Start(start);
    }

    private sealed record Tokens
    {
        public int Input { get; init; }

        public int CacheWrite5m { get; init; }

        public int CacheWrite1h { get; init; }

        public int CacheRead { get; init; }

        public int Output { get; init; }

        public string Speed { get; init; } = "standard";

        public string Region { get; init; } = "global";
    }
}
