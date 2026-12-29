#:project ../ModelBench/ModelBench.csproj
#:property PublishAot=false
#:property RestoreLockedMode=true
#:property MocksHash=f6ad5fcba8f5
using System.Collections;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;

namespace Tools;

internal static class WrapperCheck
{
    private const int FailedExitCode = 1;

    private const int WrongCallExitCode = 2;

    private static readonly string[] Wrappers =
        [.. WrapperLaunch.ListAll(new InsidePaths(Copy: "", Home: "", Temp: "")).Select(launch => launch.Name)];

    public static async Task<int> Main(string[] arguments)
    {
        if (arguments.Except(Wrappers, StringComparer.Ordinal).Any())
        {
            Console.WriteLine(
                "Call: dotnet run tools/model-bench/wrapper-check/WrapperCheck.cs -- [wrapper ...]\n"
                + $"Without a name it checks all: {string.Join(", ", Wrappers)}");
            return WrongCallExitCode;
        }

        try
        {
            return await CheckAsync(arguments.Length == 0 ? Wrappers : arguments);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            Console.WriteLine($"Nothing was checked: {exception.Message}");
            return FailedExitCode;
        }
    }

    private static async Task<int> CheckAsync(IReadOnlyList<string> wrappers)
    {
        RepositoryFiles files = new RepositoryFiles(Git
            .Run(Environment.CurrentDirectory, new Dictionary<string, string>(), "rev-parse", "--show-toplevel")
            .Trim());
        TemplateManifest manifest = ReadManifest(files);
        SandboxProgram program = new SandboxProgram(SandboxProgram.UsualName, ReadEnvironment());
        if (await program.IsDaemonStoppedAsync())
        {
            throw new InvalidOperationException(SandboxProgram.HowToStartDaemon);
        }

        string resultFile = CreateResultFile(files, manifest);
        Console.WriteLine($"Checking {string.Join(", ", wrappers)} with {manifest.Name}, some minutes in all.");
        List<string> summary = [];
        foreach (string wrapper in wrappers)
        {
            TrialRecord trial = await TryAsync(new WrapperTrial(program, manifest.Name, wrapper), wrapper);
            string failure = TrialReport.DescribeFailure(trial);
            summary.Add(failure.Length == 0 ? $"PASS {wrapper}" : $"FAIL {wrapper}: {failure}");
            await File.AppendAllTextAsync(resultFile, $"{TrialReport.Describe(trial)}\n");
            Console.WriteLine($"{summary[^1]}\n");
        }

        string result = string.Join('\n', summary);
        await File.AppendAllTextAsync(resultFile, $"## Summary\n\n~~~~\n{result}\n~~~~\n");
        Console.WriteLine($"{result}\n\nAll facts are in {resultFile}");
        return summary.TrueForAll(line => line.StartsWith("PASS", StringComparison.Ordinal)) ? 0 : FailedExitCode;
    }

    private static async Task<TrialRecord> TryAsync(WrapperTrial trial, string wrapper)
    {
        try
        {
            return await trial.RunAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException
            or UnauthorizedAccessException)
        {
            return new TrialRecord(wrapper) { Problem = $"The check itself failed: {exception.Message}" };
        }
    }

    private static TemplateManifest ReadManifest(RepositoryFiles files)
    {
        string manifestFile = Template.LocateManifest(files);
        return File.Exists(manifestFile)
            ? TemplateManifest.Read(manifestFile)
            : throw new InvalidOperationException($"{manifestFile} is missing. {Template.HowToPrepare}");
    }

    private static Dictionary<string, string> ReadEnvironment() =>
        Environment.GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);

    private static string CreateResultFile(RepositoryFiles files, TemplateManifest manifest)
    {
        string time = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string folder = Path.Combine(files.Root, ResultStore.FolderName, "wrapper-check");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"{time}.md");
        IEnumerable<string> versions = manifest.WrapperVersions.Select(version => $"- {version.Key} {version.Value}");
        File.WriteAllText(file, $"# Wrapper check with {manifest.Name}\n\n{string.Join('\n', versions)}\n\n");
        return file;
    }
}
