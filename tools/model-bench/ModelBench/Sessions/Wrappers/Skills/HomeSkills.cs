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
            CopyPlainFiles(skills, Path.Combine(homeFolder, ".agents", "skills"));
        }
    }

    private static void CopyPlainFiles(DirectoryInfo source, string target)
    {
        foreach (FileInfo file in source.EnumerateFiles("*", FileSystemEntries.EveryPlainFile))
        {
            string targetFile = Path.Combine(target, Path.GetRelativePath(source.FullName, file.FullName));
            Directory.CreateDirectory(Path.Combine(targetFile, ".."));
            file.CopyTo(targetFile);
        }
    }

    private static bool IsPlainFolder(DirectoryInfo folder) =>
        folder.Exists && !FileSystemEntries.IsLink(folder.Attributes);
}
