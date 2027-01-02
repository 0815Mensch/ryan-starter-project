namespace ModelBench.Bubblewrap;

internal static class RepositorySettings
{
    private const string ItsOwnFolder = ".\n";

    public static string LocateFile(string repository) => Path.Combine(repository, "config");

    public static IReadOnlyList<string> CloseHooks(string repository)
    {
        string hooks = Path.Combine(repository, "hooks");
        string commonFolder = Path.Combine(repository, "commondir");
        Directory.CreateDirectory(hooks);
        File.WriteAllText(commonFolder, ItsOwnFolder);
        return [hooks, commonFolder];
    }
}
