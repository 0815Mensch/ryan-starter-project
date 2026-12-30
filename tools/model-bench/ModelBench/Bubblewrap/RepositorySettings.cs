namespace ModelBench.Bubblewrap;

internal static class RepositorySettings
{
    private const string ItsOwnFolder = ".\n";

    // Without a `commondir`, one written inside could name another repository, whose settings git would then read.
    public static IReadOnlyList<string> Close(string repository)
    {
        string hooks = Path.Combine(repository, "hooks");
        string commonFolder = Path.Combine(repository, "commondir");
        Directory.CreateDirectory(hooks);
        File.WriteAllText(commonFolder, ItsOwnFolder);
        return [Path.Combine(repository, "config"), hooks, commonFolder];
    }
}
