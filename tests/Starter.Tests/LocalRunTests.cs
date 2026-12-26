using System.Diagnostics;
using System.Text.Json;

namespace Starter.Tests;

public sealed class LocalRunTests : IDisposable
{
    private const string UrlVariable = "OLLAMA_URL";

    private const string ModelVariable = "LOCAL_CODER_MODEL";

    private const string DefaultModel = "qwen3.5:9b";

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly string _clone;

    private readonly string _jobs;

    private readonly MockOllama _ollama = new MockOllama();

    public LocalRunTests()
    {
        _clone = Directory.CreateDirectory(Path.Combine(_folder, "clone")).FullName;
        _jobs = Directory.CreateDirectory(Path.Combine(_folder, "jobs")).FullName;
        RunGit("init", "-q");
        Write(_clone, ".gitignore", "secret.txt\n");
        Write(_clone, "menu.txt", "Soup and pie\n");
        RunGit("add", ".");
    }

    public void Dispose()
    {
        _ollama.Dispose();
        foreach (string file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assert_every_job_is_answered_and_reported()
    {
        Write(_jobs, "b-dessert.txt", "Name a dessert");
        Write(_jobs, "a-starter.txt", "Name a starter");

        ProgramRun run = RunScript();

        string[] lines = run.Output.Split('\n');
        Assert.Matches(@"^a-starter ok \d+ s$", lines[0]);
        Assert.Matches(@"^b-dessert ok \d+ s$", lines[1]);
        Assert.Equal($"2 of 2 done, answers in {_jobs}", lines[2]);
        Assert.Equal("answer to: Name a starter", File.ReadAllText(Path.Combine(_jobs, "a-starter.answer")));
        Assert.Equal(0, run.ExitCode);
    }

    [Theory]
    [InlineData("", "", DefaultModel)]
    [InlineData("llama:8b", "", "llama:8b")]
    [InlineData("llama:8b", "phi:4b", "phi:4b")]
    public void Assert_the_model_and_settings_are_sent(string fromEnvironment, string named, string expected)
    {
        Write(_jobs, "starter.txt", "Name a starter");

        RunScript(fromEnvironment, named.Length == 0 ? [] : ["--model", named]);

        JsonElement sent = _ollama.Requests[0];
        Assert.Equal(expected, sent.GetProperty("model").GetString());
        Assert.False(sent.GetProperty("stream").GetBoolean());
        Assert.False(sent.GetProperty("think").GetBoolean());
        Assert.Equal(32768, sent.GetProperty("options").GetProperty("num_ctx").GetInt32());
        Assert.Equal(0.2, sent.GetProperty("options").GetProperty("temperature").GetDouble());
    }

    [Fact]
    public void Assert_a_named_file_is_put_into_the_prompt()
    {
        Write(_jobs, "sum.txt", "Sum up:\r\n@menu.txt\r\nThanks");

        RunScript();

        Assert.Equal("Sum up:\nSoup and pie\n\nThanks", _ollama.ReadPrompt(0));
    }

    [Theory]
    [InlineData("@secret.txt")]
    [InlineData("@../jobs/outside.txt")]
    [InlineData("@.git/config")]
    [InlineData("@missing.txt")]
    public void Assert_a_file_git_does_not_list_is_never_sent(string line)
    {
        Write(_clone, "secret.txt", "password");
        Write(_jobs, "outside.txt", "Name a starter");
        Write(_jobs, "leak.txt", line);

        ProgramRun run = RunScript();

        Assert.Contains("leak failed", run.Output);
        Assert.DoesNotContain(_ollama.Requests, request => request.ToString().Contains("password"));
        Assert.False(File.Exists(Path.Combine(_jobs, "leak.answer")));
        Assert.Equal(1, run.ExitCode);
    }

    [Theory]
    [InlineData("@link.txt")]
    [InlineData("@pantry/list.txt")]
    public void Assert_a_link_out_of_the_repository_is_never_followed(string line)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Making a link needs extra rights on Windows.");
        string outside = Path.Combine(_folder, "outside");
        Write(outside, "password.txt", "password");
        Write(_clone, "pantry/list.txt", "flour");
        RunGit("add", ".");
        Directory.Delete(Path.Combine(_clone, "pantry"), recursive: true);
        File.CreateSymbolicLink(Path.Combine(_clone, "link.txt"), Path.Combine(outside, "password.txt"));
        Write(outside, "list.txt", "password");
        Directory.CreateSymbolicLink(Path.Combine(_clone, "pantry"), outside);
        Write(_jobs, "leak.txt", line);

        ProgramRun run = RunScript();

        Assert.Contains("leak failed", run.Output);
        Assert.DoesNotContain(_ollama.Requests, request => request.ToString().Contains($"\"password\""));
    }

    [Theory]
    [InlineData(73714, "ok")]
    [InlineData(73715, "failed")]
    public void Assert_the_length_counts_with_the_files_put_in(int letters, string expected)
    {
        Write(_jobs, "long.txt", "@menu.txt\n" + new string('a', letters));

        ProgramRun run = RunScript();

        Assert.StartsWith($"long {expected}", run.Output);
    }

    [Fact]
    public void Assert_a_failed_job_leaves_no_answer_and_the_next_one_runs()
    {
        Write(_jobs, "a-fail.txt", MockOllama.FailingPrompt);
        Write(_jobs, "a-fail.answer", "old answer");
        Write(_jobs, "b-starter.txt", "Name a starter");

        ProgramRun run = RunScript();

        Assert.Matches(@"a-fail failed \d+ s: Ollama answered 404: .*model not found", run.Output);
        Assert.Contains("b-starter ok", run.Output);
        Assert.Contains("1 of 2 done", run.Output);
        Assert.False(File.Exists(Path.Combine(_jobs, "a-fail.answer")));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_an_unreachable_ollama_is_said_once_and_ends_the_run()
    {
        Write(_jobs, "a-starter.txt", "Name a starter");
        Write(_jobs, "b-dessert.txt", "Name a dessert");
        _ollama.Dispose();

        ProgramRun run = RunScript();

        Assert.StartsWith("Cannot reach Ollama at http://127.0.0.1:", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
    }

    [Theory]
    [InlineData("http://nosuchhost.invalid:11434")]
    public void Assert_a_host_that_does_not_exist_counts_as_unreachable(string url)
    {
        Write(_jobs, "a-starter.txt", "Name a starter");
        Write(_jobs, "b-dessert.txt", "Name a dessert");

        ProgramRun run = RunScriptAt(url);

        Assert.StartsWith($"Cannot reach Ollama at {url}: ", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
    }

    [Theory]
    [InlineData("localhost:11434")]
    [InlineData("127.0.0.1:11434")]
    public void Assert_an_address_that_is_none_is_said_in_one_line(string url)
    {
        Write(_jobs, "starter.txt", "Name a starter");

        ProgramRun run = RunScriptAt(url);

        Assert.Equal($"OLLAMA_URL is not an http address: {url}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_an_empty_address_means_the_usual_one()
    {
        Write(_jobs, "starter.txt", "Name a starter");
        ProcessStartInfo start = PrepareRun("", [], _jobs);
        start.Environment[UrlVariable] = "";
        _ollama.Dispose();
        // A closed port as proxy: the run shows the address it wants and never reaches a real Ollama.
        SetProxy(start, _ollama.Url);
        start.Environment["NO_PROXY"] = "";
        start.Environment["no_proxy"] = "";

        ProgramRun run = ProgramRun.Start(start);

        Assert.StartsWith("Cannot reach Ollama at http://127.0.0.1:11434: ", run.Output);
    }

    [Fact]
    public void Assert_a_folder_outside_a_clone_is_said_in_one_line()
    {
        Write(_jobs, "starter.txt", "Name a starter");
        ProcessStartInfo start = PrepareRun("", [], _jobs);
        start.WorkingDirectory = _folder;

        ProgramRun run = ProgramRun.Start(start);

        Assert.StartsWith("git failed: ", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_path_in_the_address_is_kept()
    {
        Write(_jobs, "starter.txt", "Name a starter");

        RunScriptAt($"{_ollama.Url}/kitchen");

        Assert.NotEmpty(_ollama.Paths);
        Assert.All(_ollama.Paths, path => Assert.Equal("/kitchen/api/generate", path));
    }

    [Theory]
    [InlineData("missing", "No folder ")]
    [InlineData("jobs", "No jobs (*.txt) in ")]
    public void Assert_a_folder_without_jobs_is_said_in_one_line(string folder, string expected)
    {
        ProgramRun run = RunScript("", [], Path.Combine(_folder, folder));

        Assert.StartsWith(expected, run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
        Assert.Empty(_ollama.Requests);
    }

    [Fact]
    public void Assert_the_model_is_unloaded_at_the_end()
    {
        Write(_jobs, "starter.txt", "Name a starter");

        RunScript();

        JsonElement last = _ollama.Requests[^1];
        Assert.Equal(0, last.GetProperty("keep_alive").GetInt32());
        Assert.Equal(DefaultModel, last.GetProperty("model").GetString());
    }

    private static void SetProxy(ProcessStartInfo start, string url)
    {
        start.Environment["HTTP_PROXY"] = url;
        start.Environment["http_proxy"] = url;
    }

    private static void Write(string folder, string file, string text)
    {
        string path = Path.Combine(folder, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }

    private void RunGit(params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _clone });
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private ProgramRun RunScript() => RunScript("", []);

    private ProgramRun RunScript(string modelFromEnvironment, string[] options) =>
        RunScript(modelFromEnvironment, options, _jobs);

    private ProgramRun RunScript(string modelFromEnvironment, string[] options, string jobs) =>
        ProgramRun.Start(PrepareRun(modelFromEnvironment, options, jobs));

    private ProgramRun RunScriptAt(string url)
    {
        ProcessStartInfo start = PrepareRun("", [], _jobs);
        start.Environment[UrlVariable] = url;
        SetProxy(start, "");
        return ProgramRun.Start(start);
    }

    private ProcessStartInfo PrepareRun(string modelFromEnvironment, string[] options, string jobs)
    {
        ProcessStartInfo start = ProgramRun.PrepareScript("local-run/LocalRun.cs", _clone, [jobs, .. options]);
        start.Environment[UrlVariable] = _ollama.Url;
        start.Environment[ModelVariable] = modelFromEnvironment;
        return start;
    }
}
