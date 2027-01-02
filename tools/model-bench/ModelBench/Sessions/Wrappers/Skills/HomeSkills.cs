using ModelBench.Copies;

namespace ModelBench.Sessions.Wrappers.Skills;

internal static class HomeSkills
{
    public static void CopySkills(string copy, string homeFolder)
    {
        DirectoryInfo settings = new DirectoryInfo(Path.Combine(copy, ".claude"));
        DirectoryInfo skills = new DirectoryInfo(Path.Combine(settings.FullName, "skills"));
        if (IsPlainFolder(settings) && IsPlainFolder(skills))
        {
            CopyListedFiles(skills, Path.Combine(homeFolder, ".agents", "skills"));
        }
    }

    private static void CopyListedFiles(DirectoryInfo source, string target)
    {
        foreach (string name in WorkFiles.List(source.FullName))
        {
            FileInfo file = new FileInfo(Path.Combine(source.FullName, name));
            if (!FileSystemEntries.IsLink(file.Attributes))
            {
                string targetFile = Path.Combine(target, name);
                Directory.CreateDirectory(Path.Combine(targetFile, ".."));
                file.CopyTo(targetFile);
            }
        }
    }

    private static bool IsPlainFolder(DirectoryInfo folder) =>
        folder.Exists && !FileSystemEntries.IsLink(folder.Attributes);
}
