using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public static class ClosedInGit
{
    private const string RunInFolder = "cd \"$0\" && exec git \"$@\"";

    public static OwnFolder? CreateFolder(string parent, ShellWrapper wrapper)
    {
        if (OperatingSystem.IsWindows() || !wrapper.KeepsWorkFolder)
        {
            return null;
        }

        OwnFolder folder = new OwnFolder(
            Programs: Path.Combine(parent, "programs"),
            Temp: Path.Combine(parent, "tmp"));
        Directory.CreateDirectory(folder.Programs);
        Directory.CreateDirectory(folder.Temp);
        string program = Path.Combine(folder.Programs, "git");
        File.WriteAllText(
            program,
            $"""
             #!/bin/sh
             {wrapper.FormatWords()} bash -c '{RunInFolder}' "$PWD" "$@"
             exit $?

             """);
        File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return folder;
    }
}
