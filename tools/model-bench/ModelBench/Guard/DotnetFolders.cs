using System.Runtime.InteropServices;

namespace ModelBench.Guard;

public static class DotnetFolders
{
    private static readonly string[] InstallFolders =
        ["host", "library-packs", "metadata", "packs", "sdk", "sdk-manifests", "shared", "templates"];

    private static readonly string HomeFolder =
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static readonly IReadOnlyList<string> Roots = ListRoots(RuntimeEnvironment.GetRuntimeDirectory());

    public static bool Holds(string followedPath) =>
        Roots.SelectMany(ListReadable).Any(folder => ShellPath.IsInside(followedPath, folder));

    // The runtime lies in <root>/shared/Microsoft.NETCore.App/<version>.
    public static IReadOnlyList<string> ListRoots(string runtimeFolder) =>
    [
        Path.GetFullPath(Path.Combine(runtimeFolder, "..", "..", "..")),
        Path.GetFullPath("/usr/share/dotnet"),
        Path.GetFullPath("/usr/lib/dotnet"),
        Path.Combine(HomeFolder, ".dotnet"),
    ];

    private static IEnumerable<string> ListReadable(string root)
    {
        if (!LinkFollower.TryFollow(root, out string real) || !LinkFollower.TryFollow(HomeFolder, out string home))
        {
            return [];
        }

        return ShellPath.IsInside(real, home) ? InstallFolders.Select(name => Path.Combine(real, name)) : [real];
    }
}
