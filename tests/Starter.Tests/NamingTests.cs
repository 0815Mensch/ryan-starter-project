using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit.v3;

namespace Starter.Tests;

public class NamingTests
{
    private const string WordPattern = "[A-Z]+(?![a-z])|[A-Z]?[a-z]+";

    private const string OtherWordForMockPattern = @"\b(fakes?|stubs?|dumm(y|ies)|stand ?ins?)\b";

    private static readonly string[] TestNameStarts = ["Assert_", "I_"];

    private static readonly string[] BuildFolders = ["bin", "obj"];

    [Fact]
    public void Assert_every_test_and_mock_has_an_agreed_name()
    {
        List<MethodInfo> tests = FindTests();
        List<string> typeNames = FindTypeNames();
        List<string> fileNames = FindFileNames();
        Assert.Contains(tests, test => test.Name == nameof(Assert_every_test_and_mock_has_an_agreed_name));
        Assert.Contains(nameof(NamingTests), typeNames);
        Assert.Contains($"{nameof(NamingTests)}.cs", fileNames);

        IEnumerable<string> wrongTests = tests
            .Where(test => !HasAgreedStart(test.Name))
            .Select(test => $"{test.DeclaringType?.Name}.{test.Name}: a test name starts with "
                + string.Join(" or ", TestNameStarts));
        IEnumerable<string> wrongMocks = typeNames.Concat(fileNames)
            .Where(CallsAMockByAnotherWord)
            .Select(name => $"{name}: a mock is called mock, by no other word");
        List<string> problems = wrongTests.Concat(wrongMocks).ToList();

        // Assert.Empty would shorten the list and the names.
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Theory]
    [InlineData("The_file_is_logged")]
    [InlineData("Asserts_the_file_is_logged")]
    [InlineData("assert_the_file_is_logged")]
    [InlineData("I quit")]
    public void Assert_a_test_name_with_another_start_is_refused(string testName) =>
        Assert.False(HasAgreedStart(testName));

    [Theory]
    [InlineData("Assert_the_file_is_logged")]
    [InlineData("I_quit_and_the_file_is_logged")]
    public void Assert_a_test_name_with_an_agreed_start_is_free(string testName) =>
        Assert.True(HasAgreedStart(testName));

    [Theory]
    [InlineData("FakeGh")]
    [InlineData("GhStub.cs")]
    [InlineData("DummyOrder")]
    [InlineData("Dummies")]
    [InlineData("StandInClock")]
    [InlineData("stand_in.sh")]
    [InlineData("stand-ins.json")]
    [InlineData("Standin")]
    [InlineData("HTTPFake")]
    [InlineData("FAKE_GH")]
    [InlineData("Stub2")]
    public void Assert_another_word_for_a_mock_is_refused(string name) =>
        Assert.True(CallsAMockByAnotherWord(name));

    [Theory]
    [InlineData("MockGh.cs")]
    [InlineData("StubbornOven")]
    [InlineData("StandardInput")]
    [InlineData("Unfaked")]
    [InlineData("StandInside")]
    public void Assert_a_name_without_another_word_for_mock_is_free(string name) =>
        Assert.False(CallsAMockByAnotherWord(name));

    private static List<MethodInfo> FindTests() =>
        typeof(NamingTests).Assembly.GetTypes()
            .SelectMany(type => type.GetTypeInfo().DeclaredMethods)
            .Where(method => method.GetCustomAttributes(inherit: false).OfType<IFactAttribute>().Any())
            .ToList();

    private static List<string> FindTypeNames() =>
        typeof(NamingTests).Assembly.GetTypes()
            .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Select(type => type.Name)
            .ToList();

    private static List<string> FindFileNames()
    {
        string testsFolder = Path.Combine(Repository.FindRoot(), "tests");
        return Directory.EnumerateFiles(testsFolder, "*", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(testsFolder, path)
                .Split(Path.DirectorySeparatorChar)
                .Intersect(BuildFolders)
                .Any())
            .Select(path => Path.GetFileName(path))
            .ToList();
    }

    private static bool HasAgreedStart(string testName) =>
        Array.Exists(TestNameStarts, start => testName.StartsWith(start, StringComparison.Ordinal));

    private static bool CallsAMockByAnotherWord(string name)
    {
        IEnumerable<string> words = Regex.Matches(name, WordPattern).Select(match => match.Value);
        return Regex.IsMatch(string.Join(' ', words), OtherWordForMockPattern, RegexOptions.IgnoreCase);
    }
}
