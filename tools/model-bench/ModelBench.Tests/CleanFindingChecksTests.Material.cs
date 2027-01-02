using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CleanFindingChecksTests
{
    [Fact]
    public async Task Assert_the_judge_of_a_finding_on_a_change_gets_every_source_and_test_file()
    {
        _repository.AddProjectFile(file: "src/Toolshed/Untouched.cs", line: "An untouched source file.");
        _repository.AddProjectFile(file: "tests/Toolshed.Tests/UntouchedTests.cs", line: "An untouched test file.");
        _repository.AddProjectFile(file: "notes.txt", line: "A file outside both folders.");
        Save(caseName: Clean, findings: Finding);

        await CheckAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.All(
            [
                $"<file path=\"{MockRepository.CodeFile}\">",
                MockRepository.ProjectLine,
                "<file path=\"src/Toolshed/Untouched.cs\">\nAn untouched source file.",
                "<file path=\"tests/Toolshed.Tests/UntouchedTests.cs\">\nAn untouched test file.",
            ],
            part => Assert.Contains(part, prompt, StringComparison.Ordinal));
        Assert.DoesNotContain("A file outside both folders.", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_judge_of_a_clean_code_case_gets_the_finalized_spec()
    {
        Save(caseName: Clean, findings: Finding);

        await CheckAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.Contains(MockRepository.FinalSpecMark, prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(MockRepository.SpecText, prompt, StringComparison.Ordinal);
    }
}
