using ModelBench.Copies;

namespace ModelBench.Sessions.Wrappers;

public static class HomeFolder
{
    // What .NET says of an entry that is not there.
    private const FileAttributes Missing = (FileAttributes)(-1);

    public static string Locate(string workFolder) => Path.Combine(workFolder, "home");

    public static string EmptyUnlessResumed(SessionRequest request)
    {
        string home = Locate(request.WorkFolder);
        SharedCopy.ReplaceUnlessFolder(home);
        if (request.ResumeId.Length == 0)
        {
            TemporaryFolder.Empty(home);
        }

        return home;
    }

    public static void WriteNew(string homeFolder, HomeFile file)
    {
        string[] names = file.PathBelowHome.Split('/');
        string folder = homeFolder;
        foreach (string name in names[..^1])
        {
            folder = Path.Combine(folder, name);
            ThrowUnlessMissingOr(FileAttributes.Directory, folder);
            Directory.CreateDirectory(folder);
        }

        string path = Path.Combine(folder, names[^1]);
        ThrowUnlessMissingOr(FileAttributes.None, path);
        File.Delete(path);
        using StreamWriter writer = new StreamWriter(new FileStream(path, FileMode.CreateNew));
        writer.Write(file.Content);
    }

    private static void ThrowUnlessMissingOr(FileAttributes kind, string path)
    {
        FileAttributes found = new FileInfo(path).Attributes;
        FileAttributes foundKind = found & (FileAttributes.Directory | FileAttributes.ReparsePoint);
        if (found != Missing && foundKind != kind)
        {
            throw new InvalidOperationException(
                $"Not written, a session left a link or another kind of entry at {path}");
        }
    }
}
