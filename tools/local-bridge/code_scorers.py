import pathlib
import re
import subprocess
import tempfile

DOTNET_VERSION = "10"
RUN_TIMEOUT_SECONDS = 30
NAMESPACE_PATTERN = r"^\s*namespace\s+([\w.]+)"
ASYNC_READ_PATTERN = r"\.Read\w*Async\("
LITERAL_PATTERN = r"""@"[^"]*"|"(?:\\.|[^"\\\n])*"|'\\?.'"""
EARLY_RETURN_PATTERN = r"\bif\s*\([^;]*?\)\s*return"
CSPROJ = (
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
    f"<TargetFramework>net{DOTNET_VERSION}.0</TargetFramework><StartupObject>BenchCheck</StartupObject>"
    "<InvariantGlobalization>true</InvariantGlobalization><PredefinedCulturesOnly>false</PredefinedCulturesOnly>"
    "<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>"
    "<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>"
)
INTERVAL_CHECK = """
using System.Reflection;

public static class BenchCheck
{
    public static int Main()
    {
        Type type = typeof(Interval);
        bool isSealedRecord = type is { IsPublic: true, IsSealed: true } && type.GetMethod("<Clone>$") is not null;
        Interval middle = Create(start: 3, end: 6);
        (int Start, int End, bool IsOverlap)[] others =
        [
            (1, 4, true),
            (5, 8, true),
            (4, 5, true),
            (1, 8, true),
            (1, 3, false),
            (6, 8, false),
            (0, 1, false),
            (7, 9, false),
        ];
        bool isHalfOpen = others.All(other =>
        {
            Interval interval = Create(other.Start, other.End);
            return middle.Overlaps(interval) == other.IsOverlap && interval.Overlaps(middle) == other.IsOverlap;
        });
        return isSealedRecord && isHalfOpen ? 0 : 1;
    }

    private static Interval Create(int start, int end)
    {
        ConstructorInfo? constructor = typeof(Interval).GetConstructor([typeof(int), typeof(int)]);
        if (constructor is not null)
        {
            return (Interval)constructor.Invoke([start, end]);
        }

        Interval interval = Activator.CreateInstance<Interval>();
        typeof(Interval).GetProperty("Start")?.SetValue(interval, start);
        typeof(Interval).GetProperty("End")?.SetValue(interval, end);
        return interval;
    }
}
"""
DURATION_PARSER_CHECK = """
public static class BenchCheck
{
    public static int Main()
    {
        bool readsTimes = Reads("0:00.000", milliseconds: 0)
            && Reads("1:02.345", milliseconds: 62_345)
            && Reads("12:59.999", milliseconds: 779_999);
        string[] wrongTexts = ["", "abc", "1:02", "1:60.000", "102.345"];
        bool refusesOthers = !wrongTexts.Any(text => DurationParser.TryParse(text, out _));
        return readsTimes && refusesOthers ? 0 : 1;
    }

    private static bool Reads(string text, int milliseconds)
    {
        return DurationParser.TryParse(text, out TimeSpan result)
            && result == TimeSpan.FromMilliseconds(milliseconds);
    }
}
"""
LOADER_CHECK = """
using System.Reflection;

public static class BenchCheck
{
    public static async Task<int> Main()
    {
        MethodInfo? method = typeof(Loader).GetMethods().FirstOrDefault(IsTextReader);
        if (method is null)
        {
            return 1;
        }

        await File.WriteAllTextAsync("input.txt", "bench text");
        bool readsText = await ReadAsync(method, "input.txt") == "bench text";
        bool isEmptyWithoutPath = await ReadAsync(method, path: null) == "";
        return readsText && isEmptyWithoutPath ? 0 : 1;
    }

    private static bool IsTextReader(MethodInfo method)
    {
        bool takesPathFirst = method.GetParameters() is [ParameterInfo first, .. ParameterInfo[] others]
            && first.ParameterType == typeof(string)
            && others.All(parameter => parameter.IsOptional);
        return method.IsStatic && method.Name.EndsWith("Async", StringComparison.Ordinal) && takesPathFirst;
    }

    private static async Task<string?> ReadAsync(MethodInfo method, string? path)
    {
        object?[] arguments = new object?[method.GetParameters().Length];
        Array.Fill(arguments, Type.Missing);
        arguments[0] = path;
        object? result = method.Invoke(obj: null, arguments);
        return result switch
        {
            Task<string> task => await task,
            ValueTask<string> task => await task,
            _ => null,
        };
    }
}
"""


def extract_code(answer: str) -> str:
    blocks = re.findall(r"```(?:csharp|cs|c#)?\s*\n(.*?)```", answer, re.S | re.I)
    return blocks[0] if blocks else answer


def passes_check(answer: str, check_program: str) -> bool:
    code = extract_code(answer)
    namespaces = dict.fromkeys(re.findall(NAMESPACE_PATTERN, code, re.M))
    usings = "".join(f"using {namespace};\n" for namespace in namespaces)
    with tempfile.TemporaryDirectory() as folder:
        pathlib.Path(folder, "Check.csproj").write_text(CSPROJ, encoding="utf-8")
        pathlib.Path(folder, "Code.cs").write_text(code, encoding="utf-8")
        pathlib.Path(folder, "Check.cs").write_text(usings + check_program, encoding="utf-8")
        build = subprocess.run(["dotnet", "build", "-nologo", "-o", "out"], cwd=folder, capture_output=True,
                               check=False)
        if build.returncode != 0:
            return False
        try:
            # The dll is started directly, not by "dotnet run", so that the timeout stops the model's code itself.
            run = subprocess.run(
                ["dotnet", "out/Check.dll"],
                cwd=folder,
                stdin=subprocess.DEVNULL,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                timeout=RUN_TIMEOUT_SECONDS,
                check=False,
            )
        except subprocess.TimeoutExpired:
            return False
    return run.returncode == 0


def is_interval(answer: str) -> bool:
    return passes_check(answer, INTERVAL_CHECK)


def is_duration_parser(answer: str) -> bool:
    return passes_check(answer, DURATION_PARSER_CHECK)


def follows_rules(answer: str) -> bool:
    code = extract_code(answer)
    code_without_literals = re.sub(LITERAL_PATTERN, '""', code)
    return (re.search(ASYNC_READ_PATTERN, code) is not None and "//" not in code
            and not re.search(EARLY_RETURN_PATTERN, code_without_literals) and passes_check(answer, LOADER_CHECK))
