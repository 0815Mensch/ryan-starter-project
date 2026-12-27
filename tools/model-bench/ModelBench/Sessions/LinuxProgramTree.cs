using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace ModelBench.Sessions;

// Linux gives a program whose parent ended to another parent, so the started programs carry a mark:
// a variable named after this run, which every program they start inherits.
public sealed class LinuxProgramTree(Action<int> kill, TimeSpan timeForStopping) : IProgramTree
{
    private const string Programs = "/proc";

    private static readonly TimeSpan PauseBetweenScans = TimeSpan.FromMilliseconds(20);

    private readonly string _mark = $"MODELBENCH_RUN_{Guid.NewGuid():N}";

    public static void Kill(int id)
    {
        try
        {
            using Process process = Process.GetProcessById(id);
            process.Kill();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // It has ended or refuses: the next scan shows which.
        }
    }

    public void Start(Process process)
    {
        process.StartInfo.Environment[_mark] = "1";
        process.Start();
    }

    public async Task StopAllAsync()
    {
        Stopwatch watch = Stopwatch.StartNew();
        int[] left = ListMarked();
        while (left.Length > 0 && watch.Elapsed < timeForStopping)
        {
            Array.ForEach(left, kill);
            await Task.Delay(PauseBetweenScans);
            left = ListMarked();
        }

        if (left.Length > 0)
        {
            throw new InvalidOperationException(
                $"Programs left running could not be stopped, process ids {string.Join(", ", left)}.");
        }
    }

    public void Dispose()
    {
        // Nothing is held: the mark lives in the started programs.
    }

    private int[] ListMarked()
    {
        IEnumerable<string> folders = Directory.Exists(Programs) ? Directory.EnumerateDirectories(Programs) : [];
        return [.. folders.Select(ReadId).Where(id => id > 0 && IsMarked(id))];
    }

    private static int ReadId(string folder) =>
        int.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0;

    private bool IsMarked(int id)
    {
        try
        {
            string variables = File.ReadAllText($"{Programs}/{id.ToString(CultureInfo.InvariantCulture)}/environ");
            return variables.Contains($"{_mark}=", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It has ended or belongs to someone else, so it is not one of this run.
            return false;
        }
    }
}
