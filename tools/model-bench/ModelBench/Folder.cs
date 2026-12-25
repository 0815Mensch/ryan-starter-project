namespace ModelBench;

public static class Folder
{
    public static void Delete(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(path, recursive: true);
    }

    public static void Copy(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source))
        {
            CopyFile(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(folder);
            if (name is not ("bin" or "obj"))
            {
                Copy(folder, Path.Combine(destination, name));
            }
        }
    }

    public static void CopyFile(string source, string destination)
    {
        Directory.CreateDirectory(Path.Combine(destination, ".."));
        File.Copy(source, destination);
    }
}
