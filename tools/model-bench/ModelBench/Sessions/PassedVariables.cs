namespace ModelBench.Sessions;

public static class PassedVariables
{
    private static readonly string[] ProgramsAndHome =
    [
        "PATH",
        "PATHEXT",
        "HOME",
        "USER",
        "LOGNAME",
        "SHELL",
        "TERM",
        "LANG",
        "LC_ALL",
        "LC_CTYPE",
        "TZ",
    ];

    private static readonly string[] Windows =
    [
        "USERPROFILE",
        "USERNAME",
        "HOMEDRIVE",
        "HOMEPATH",
        "APPDATA",
        "LOCALAPPDATA",
        "PROGRAMDATA",
        "ALLUSERSPROFILE",
        "PUBLIC",
        "SYSTEMROOT",
        "SYSTEMDRIVE",
        "WINDIR",
        "COMSPEC",
        "OS",
        "PROGRAMFILES",
        "PROGRAMFILES(X86)",
        "PROGRAMW6432",
        "COMMONPROGRAMFILES",
        "COMMONPROGRAMFILES(X86)",
        "COMMONPROGRAMW6432",
        "NUMBER_OF_PROCESSORS",
        "PROCESSOR_ARCHITECTURE",
    ];

    private static readonly string[] DotNet =
    [
        "DOTNET_ROOT",
        "DOTNET_CLI_HOME",
        "DOTNET_CLI_TELEMETRY_OPTOUT",
        "DOTNET_NOLOGO",
        "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",
        "NUGET_PACKAGES",
    ];

    private static readonly string[] Network =
    [
        "HTTP_PROXY",
        "HTTPS_PROXY",
        "ALL_PROXY",
        "NO_PROXY",
        "NODE_EXTRA_CA_CERTS",
        "SSL_CERT_FILE",
        "SSL_CERT_DIR",
    ];

    private static readonly HashSet<string> Names = new HashSet<string>(
        [.. ProgramsAndHome, .. Windows, .. DotNet, .. Network],
        StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<KeyValuePair<string, string>> Select(IReadOnlyDictionary<string, string> environment) =>
        environment.Where(variable => Names.Contains(variable.Key));
}
