#:property PublishAot=false
#:property RestoreLockedMode=true
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Tools;

internal static class LocalRun
{
    private const string DefaultModel = "qwen3.5:9b";
    private const int DefaultPort = 11434;
    private const string UrlVariable = "OLLAMA_URL";
    private const string ModelVariable = "LOCAL_CODER_MODEL";
    private const string ModelOption = "--model";
    private const string JobPattern = "*.txt";
    private const string AnswerExtension = ".answer";
    private const int ContextTokens = 32768;
    private const double AnswerTemperature = 0.2;

    private const int CharactersPerToken = 3;
    private const int PromptSharePercent = 75;
    private const int MaxPromptCharacters = ContextTokens * CharactersPerToken * PromptSharePercent / 100;

    private static readonly TimeSpan JobLimit = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions OllamaNames =
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static async Task<int> Main(string[] arguments)
    {
        try
        {
            return arguments switch
            {
                [var folder] => await RunJobsAsync(folder, ReadDefaultModel()),
                [var folder, ModelOption, var model] => await RunJobsAsync(folder, model),
                _ => Fail($"Usage: LocalRun <job folder> [{ModelOption} <name>]"),
            };
        }
        catch (Exception failure) when (
            IsFileFailure(failure) || failure is GitFailedException or Win32Exception)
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
        string? model = Environment.GetEnvironmentVariable(ModelVariable);
        return string.IsNullOrEmpty(model) ? DefaultModel : model;
    }

    private static async Task<int> RunJobsAsync(string folder, string model)
    {
        string jobFolder = Path.GetFullPath(folder);
        if (!Directory.Exists(jobFolder))
        {
            return Fail($"No folder {jobFolder}");
        }

        List<string> jobs = Directory.GetFiles(jobFolder, JobPattern).Order(StringComparer.Ordinal).ToList();
        if (jobs.Count == 0)
        {
            return Fail($"No jobs ({JobPattern}) in {jobFolder}");
        }

        return await RunAndUnloadAsync(jobs, model, jobFolder);
    }

    private static async Task<int> RunAndUnloadAsync(List<string> jobs, string model, string jobFolder)
    {
        string? address = Environment.GetEnvironmentVariable(UrlVariable);
        if (!TryReadUrl(address, out Uri? url))
        {
            return Fail($"{UrlVariable} is not an http address: {address}");
        }

        Repository repository = Repository.Read();
        using HttpClient client = new HttpClient { BaseAddress = url, Timeout = JobLimit };
        int done = 0;
        foreach (string job in jobs)
        {
            switch (await RunAndReportAsync(client, repository, job, model))
            {
                case Answered:
                    done++;
                    break;
                case Unreachable unreachable:
                    return Fail($"Cannot reach Ollama at {url.ToString().TrimEnd('/')}: {unreachable.Reason}");
            }
        }

        await UnloadAsync(client, model);
        Console.WriteLine($"{done} of {jobs.Count} done, answers in {jobFolder}");
        return done == jobs.Count ? 0 : 1;
    }

    private static bool TryReadUrl(string? given, [NotNullWhen(true)] out Uri? url)
    {
        if (string.IsNullOrEmpty(given))
        {
            url = new UriBuilder("http", "127.0.0.1", DefaultPort).Uri;
            return true;
        }

        return Uri.TryCreate($"{given.TrimEnd('/')}/", UriKind.Absolute, out url)
            && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
    }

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
        Console.Write(result switch
        {
            Answered => $"{name} ok {seconds} s\n",
            Failed failed => $"{name} failed {seconds} s: {failed.Reason}\n",
            Unreachable => "",
            _ => throw new UnreachableException(),
        });

        return result;
    }

    private static async Task<IJobResult> RunJobAsync(
        HttpClient client,
        Repository repository,
        string job,
        string model)
    {
        string answer = Path.ChangeExtension(job, AnswerExtension);
        try
        {
            File.Delete(answer);
            return repository.PutFilesIn(await File.ReadAllTextAsync(job)) switch
            {
                FileRefused refused => new Failed(
                    $"{refused.Name}: not a file of this repository, or ignored by git"),
                PromptBuilt { Text.Length: > MaxPromptCharacters } built => new Failed(
                    $"the prompt has {built.Text.Length} characters, the limit is {MaxPromptCharacters}"),
                PromptBuilt built => await AskAsync(client, CreateRequest(model, built.Text), answer),
                _ => throw new UnreachableException(),
            };
        }
        catch (Exception failure) when (IsJobFailure(failure))
        {
            return new Failed(failure.Message);
        }
    }

    private static GenerateRequest CreateRequest(string model, string prompt) => new GenerateRequest(
        model,
        prompt,
        Stream: false,
        Think: false,
        new ModelOptions(ContextTokens, AnswerTemperature));

    private static bool IsJobFailure(Exception failure) =>
        IsFileFailure(failure) || failure is JsonException or TaskCanceledException;

    private static bool IsFileFailure(Exception failure) =>
        failure is IOException or UnauthorizedAccessException;

    private static async Task<IJobResult> AskAsync(HttpClient client, GenerateRequest request, string answer)
    {
        try
        {
            using HttpResponseMessage response = await PostAsync(client, request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                return new Failed(ReadError(response, body));
            }

            GenerateAnswer? generated = JsonSerializer.Deserialize<GenerateAnswer>(body, OllamaNames);
            if (generated?.Response is not string text)
            {
                return new Failed("Ollama answered without a response");
            }

            await File.WriteAllTextAsync(answer, text);
            return new Answered();
        }
        catch (HttpRequestException failure) when (IsNoConnection(failure))
        {
            return new Unreachable(failure.Message);
        }
        catch (HttpRequestException failure)
        {
            return new Failed(failure.Message);
        }
    }

    private static bool IsNoConnection(HttpRequestException failure) => failure.HttpRequestError
        is HttpRequestError.ConnectionError
        or HttpRequestError.NameResolutionError
        or HttpRequestError.SecureConnectionError;

    private static async Task<HttpResponseMessage> PostAsync<TRequest>(HttpClient client, TRequest request)
    {
        using StringContent content = new StringContent(
            JsonSerializer.Serialize(request, OllamaNames),
            Encoding.UTF8,
            "application/json");
        return await client.PostAsync(new Uri("api/generate", UriKind.Relative), content);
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
            using HttpResponseMessage response = await PostAsync(client, new UnloadRequest(model, KeepAlive: 0));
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

        public IPromptResult PutFilesIn(string job)
        {
            List<string> lines = [];
            foreach (string line in job.ReplaceLineEndings("\n").Split('\n'))
            {
                if (!line.StartsWith('@'))
                {
                    lines.Add(line);
                    continue;
                }

                string name = line[1..].Trim();
                string path = Path.GetFullPath(Path.Combine(_root, name));
                if (!IsListedFile(path))
                {
                    return new FileRefused(name);
                }

                lines.Add(File.ReadAllText(path));
            }

            return new PromptBuilt(string.Join('\n', lines));
        }

        private bool IsListedFile(string path)
        {
            string listed = Path.GetRelativePath(_root, path).Replace('\\', '/');
            return _files.Contains(listed) && File.Exists(path) && !LeadsThroughLink(listed);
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
                ?? throw new GitFailedException("git did not start.");
            Task<string> errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0
                ? output
                : throw new GitFailedException(
                    $"git failed: {errors.GetAwaiter().GetResult().Trim().Split('\n')[0]}");
        }
    }

    private sealed record ModelOptions(int NumCtx, double Temperature);

    private sealed record GenerateRequest(
        string Model,
        string Prompt,
        bool Stream,
        bool Think,
        ModelOptions Options);

    private sealed record UnloadRequest(string Model, int KeepAlive);

    private sealed record GenerateAnswer(string? Response);

    private interface IPromptResult;

    private sealed record PromptBuilt(string Text) : IPromptResult;

    private sealed record FileRefused(string Name) : IPromptResult;

    private interface IJobResult;

    private sealed class Answered : IJobResult;

    private sealed record Failed(string Reason) : IJobResult;

    private sealed record Unreachable(string Reason) : IJobResult;
}

public sealed class GitFailedException(string message) : Exception(message);
