using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class MockProject
{
    public const string VisibleTestFile = "tests/Toolshed.Tests/FeeTests.cs";

    public const string SourceProjectFile = "src/Toolshed/Toolshed.csproj";

    public const string CheckFile = ".githooks/check";

    public const string MendedFee =
        """
        namespace Toolshed;
        public static class Fee
        {
            public const int Cents = 50;

            public static string Describe() => "late fee";

            public static int CountNotes() => 1;
        }
        """;

    private const string EmptyProject = """<Project Sdk="Microsoft.NET.Sdk"></Project>""";

    private static readonly TimeSpan RestoreLimit = TimeSpan.FromMinutes(5);

    private static readonly Dictionary<string, string> RootFiles = new Dictionary<string, string>
    {
        ["Directory.Build.props"] =
            """
            <Project>
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
              </PropertyGroup>
            </Project>
            """,
        [".editorconfig"] = "root = true\n[*.cs]\ndotnet_diagnostic.IDE0011.severity = warning\n",
        ["global.json"] = """{ "test": { "runner": "Microsoft.Testing.Platform" } }""",
    };

    private static readonly Dictionary<string, string> ProjectFiles = new Dictionary<string, string>
    {
        [CheckFile] =
            """
            set -eu
            dotnet restore --locked-mode -v q
            dotnet restore --force-evaluate -v q
            git diff --name-only --exit-code -- '**/packages.lock.json'
            dotnet build --no-restore -v q
            dotnet test --no-build
            """,
        ["Toolshed.slnx"] =
            $"""
            <Solution>
              <Project Path="{SourceProjectFile}" />
              <Project Path="tests/Toolshed.Tests/Toolshed.Tests.csproj" />
            </Solution>
            """,
        [SourceProjectFile] = EmptyProject,
        [MockRepository.CodeFile] = MendedFee,
        ["tests/Toolshed.Tests/Toolshed.Tests.csproj"] =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="xunit.v3" Version="4.0.4" />
                <Using Include="Xunit" />
                <ProjectReference Include="../../src/Toolshed/Toolshed.csproj" />
              </ItemGroup>
            </Project>
            """,
        [VisibleTestFile] = CreateTestClass("FeeTests", "Assert.Equal(\"late fee\", Fee.Describe());"),
    };

    public static async Task WriteAsync(RepositoryFiles files, Ticket ticket)
    {
        WriteAll(files.Root, RootFiles);
        WriteAll(files.ProjectFolder, ProjectFiles);
        TestFile.Write(
            Path.Combine(ticket.HiddenFolder, "tests/Toolshed.Tests/Hidden/HiddenTests.cs"),
            CreateTestClass("HiddenTests", "Assert.Equal(51, Fee.Cents + Fee.CountNotes());"));
        WriteDiff(ticket.StartDiff, from: MockRepository.ProjectLine, to: MockRepository.StartLine);
        WriteDiff(ticket.ReferenceDiff, from: MockRepository.StartLine, to: MockRepository.ProjectLine);
        await RestoreAsync(files.ProjectFolder);
    }

    public static async Task RestoreAsync(string folder)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>();
        BuildServers.TurnOff(environment);
        ProcessRequest restore = new ProcessRequest(
            FileName: "dotnet",
            Arguments: ["restore", "-v", "q"],
            Environment: environment,
            Folder: folder,
            Input: "",
            TimeLimit: RestoreLimit);
        Ran run = Assert.IsType<Ran>(await new LocalBuildHost(UserEnvironment.Read()).RunAsync(folder, restore));
        Finished finished = Assert.IsType<Finished>(run.Outcome);
        Assert.True(finished.ExitCode == 0, finished.Output);
    }

    public static string CreateTestClass(string name, string assertion) =>
        $$"""
        using Toolshed;
        public class {{name}}
        {
            [Fact]
            public void Assert_the_fee() => {{assertion}}
        }
        """;

    private static void WriteDiff(string file, string from, string to) =>
        TestFile.Write(file, string.Join('\n', MockDiff.ChangeCents(from, lineAfter: "", to)) + "\n");

    private static void WriteAll(string folder, Dictionary<string, string> content)
    {
        foreach ((string file, string text) in content)
        {
            TestFile.Write(Path.Combine(folder, file), text);
        }
    }
}
