#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Tools;

internal static class LocalRun
{
    private const string DefaultModel = "qwen3.5:9b";
    private const int DefaultPort = 11434;
    private const int ContextTokens = 32768;
    private const double Temperature = 0.2;

    // About 3 characters per token, with room left for the answer. Ollama cuts longer prompts silently.
    private const int MaxPromptCharacters = ContextTokens * 3 * 3 / 4;

    private static readonly TimeSpan JobLimit = TimeSpan.FromMinutes(10);

    public static async Task<int> Main(string[] arguments)
    {
        try
        {
            return arguments switch
            {
                [var folder] => await RunJobsAsync(folder, ReadDefaultModel()),
                [var folder, "--model", var model] => await RunJobsAsync(folder, model),
                _ => Fail("Usage: LocalRun <job folder> [--model <name>]"),
            };
        }
        catch (Exception failure) when (IsFileFailure(failure) || failure is Win32Exception)
        {
            return Fail(failure.Message);
        }
    }

    private static int Fail(string reason)
    {
        Console.WriteLine(reason);
        return 1;
    }

    private static string ReadDefaultModel()
    {
        string? model = Environment.GetEnvironmentVariable("LOCAL_CODER_MODEL");
        return string.IsNullOrEmpty(model) ? DefaultModel : model;
    }

    private static async Task<int> RunJobsAsync(string folder, string model)
    {
        string jobFolder = Path.GetFullPath(folder);
        if (!Directory.Exists(jobFolder))
        {
            return Fail($"No folder {jobFolder}");
        }

        List<string> jobs = Directory.GetFiles(jobFolder, "*.txt").Order(StringComparer.Ordinal).ToList();
        if (jobs.Count == 0)
        {
            return Fail($"No jobs (*.txt) in {jobFolder}");
        }

        return await RunAndUnloadAsync(jobs, model, jobFolder);
    }

    private static async Task<int> RunAndUnloadAsync(List<string> jobs, string model, string jobFolder)
    {
        Repository repository = Repository.Read();
        string url = ReadUrl();
        using HttpClient client = new HttpClient { BaseAddress = new Uri(url), Timeout = JobLimit };
        int done = 0;
        foreach (string job in jobs)
        {
            switch (await RunAndReportAsync(client, repository, job, model))
            {
                case Answered:
                    done++;
                    break;
                case Unreachable unreachable:
                    return Fail($"Cannot reach Ollama at {url}: {unreachable.Reason}");
            }
        }

        await UnloadAsync(client, model);
        Console.WriteLine($"{done} of {jobs.Count} done, answers in {jobFolder}");
        return done == jobs.Count ? 0 : 1;
    }

    private static string ReadUrl() => Environment.GetEnvironmentVariable("OLLAMA_URL")
        ?? new UriBuilder("http", "127.0.0.1", DefaultPort).Uri.ToString().TrimEnd('/');

    private static async Task<IJobResult> RunAndReportAsync(
        HttpClient client,
        Repository repository,
        string job,
        string model)
    {
        string name = Path.GetFileNameWithoutExtension(job);
        Stopwatch watch = Stopwatch.StartNew();
        IJobResult result = await RunJobAsync(client, repository, job, model);
        string seconds = ((long)watch.Elapsed.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        if (result is Answered)
        {
            Console.WriteLine($"{name} ok {seconds} s");
        }
        else if (result is Failed failed)
        {
            Console.WriteLine($"{name} failed {seconds} s: {failed.Reason}");
        }

        return result;
    }

    private static async Task<IJobResult> RunJobAsync(
        HttpClient client,
        Repository repository,
        string job,
        string model)
    {
        string answer = Path.ChangeExtension(job, ".answer");
        try
        {
            File.Delete(answer);
            string prompt = repository.PutFilesIn(await File.ReadAllTextAsync(job));
            if (prompt.Length > MaxPromptCharacters)
            {
                return new Failed($"the prompt has {prompt.Length} characters, the limit is {MaxPromptCharacters}");
            }

            object request = new
            {
                model,
                prompt,
                stream = false,
                think = false,
                options = new { num_ctx = ContextTokens, temperature = Temperature },
            };
            return await AskAsync(client, request, answer);
        }
        catch (Exception failure) when (IsJobFailure(failure))
        {
            return new Failed(failure.Message);
        }
    }

    private static bool IsJobFailure(Exception failure) =>
        IsFileFailure(failure) || failure is JsonException or TaskCanceledException or KeyNotFoundException;

    private static bool IsFileFailure(Exception failure) =>
        failure is InvalidOperationException or IOException or UnauthorizedAccessException;

    private static async Task<IJobResult> AskAsync(HttpClient client, object request, string answer)
    {
        try
        {
            using HttpResponseMessage response = await PostAsync(client, request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                return new Failed(ReadError(response, body));
            }

            using JsonDocument document = JsonDocument.Parse(body);
            await File.WriteAllTextAsync(answer, document.RootElement.GetProperty("response").GetString());
            return new Answered();
        }
        catch (HttpRequestException failure) when (failure.HttpRequestError == HttpRequestError.ConnectionError)
        {
            return new Unreachable(failure.Message);
        }
        catch (HttpRequestException failure)
        {
            return new Failed(failure.Message);
        }
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, object request)
    {
        using StringContent content = new StringContent(
            JsonSerializer.Serialize(request),
            Encoding.UTF8,
            "application/json");
        return await client.PostAsync(new Uri("/api/generate", UriKind.Relative), content);
    }

    private static string ReadError(HttpResponseMessage response, string body)
    {
        string status = $"Ollama answered {(int)response.StatusCode}";
        return body.Length == 0 ? status : $"{status}: {body.ReplaceLineEndings(" ")}";
    }

    private static async Task UnloadAsync(HttpClient client, string model)
    {
        try
        {
            using HttpResponseMessage response = await PostAsync(client, new { model, keep_alive = 0 });
            response.EnsureSuccessStatusCode();
        }
        catch (Exception failure) when (failure is HttpRequestException or TaskCanceledException)
        {
            Console.WriteLine($"Could not unload the model: {failure.Message}");
        }
    }

    private sealed class Repository
    {
        private readonly string _root;
        private readonly HashSet<string> _files;

        private Repository(string root, HashSet<string> files)
        {
            _root = root;
            _files = files;
        }

        public static Repository Read()
        {
            string root = Path.GetFullPath(RunGit("rev-parse", "--show-toplevel").TrimEnd('\n', '\r'));
            string list = RunGit("-C", root, "ls-files", "-z", "--cached", "--others", "--exclude-standard");
            return new Repository(root, list.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet());
        }

        public string PutFilesIn(string job)
        {
            IEnumerable<string> lines = job.ReplaceLineEndings("\n").Split('\n')
                .Select(line => line.StartsWith('@') ? ReadFile(line[1..].Trim()) : line);
            return string.Join('\n', lines);
        }

        // Git lists neither ignored files nor anything outside; a link could still lead out.
        private string ReadFile(string name)
        {
            string path = Path.GetFullPath(Path.Combine(_root, name));
            string listed = Path.GetRelativePath(_root, path).Replace('\\', '/');
            if (!_files.Contains(listed) || !File.Exists(path) || LeadsThroughLink(listed))
            {
                throw new InvalidOperationException($"{name}: not a file of this repository, or ignored by git");
            }

            return File.ReadAllText(path);
        }

        private bool LeadsThroughLink(string listed)
        {
            string path = _root;
            foreach (string part in listed.Split('/'))
            {
                path = Path.Combine(path, part);
                if (new FileInfo(path).LinkTarget is not null)
                {
                    return true;
                }
            }

            return false;
        }

        private static string RunGit(params string[] arguments)
        {
            ProcessStartInfo start = new ProcessStartInfo("git", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using Process process = Process.Start(start)
                ?? throw new InvalidOperationException("git did not start.");
            Task<string> errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0
                ? output
                : throw new InvalidOperationException(
                    $"git failed: {errors.GetAwaiter().GetResult().Trim().Split('\n')[0]}");
        }
    }

    private interface IJobResult;

    private sealed class Answered : IJobResult;

    private sealed record Failed(string Reason) : IJobResult;

    private sealed record Unreachable(string Reason) : IJobResult;
}
