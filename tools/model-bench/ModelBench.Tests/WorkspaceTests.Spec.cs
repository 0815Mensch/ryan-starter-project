using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class WorkspaceTests
{
    private const string CopiedSpec = $"specs/{MockRepository.TicketName}/spec.md";

    [Theory]
    [InlineData(CopyKind.WithoutSkills)]
    [InlineData(CopyKind.WithSkills)]
    public void Assert_a_writing_copy_holds_the_approved_spec_with_and_without_skills(CopyKind kind)
    {
        MockSkills.Write(_repository.Files);
        Ticket ticket = _repository.ReadTicket();

        Workspace workspace = Workspace.Create(_repository.Files, ticket, _work, kind, StartSpec.Approved);

        Assert.Equal(MockRepository.SpecText + Lf, File.ReadAllText(Path.Combine(workspace.Root, CopiedSpec)));
        Assert.Contains(CopiedSpec, RunGit(workspace.Root, "ls-tree", "-r", "--name-only", "HEAD").Split('\n'));
        Assert.Equal("", workspace.DiffFromStart());
    }

    [Fact]
    public void Assert_a_copy_that_asks_for_no_spec_holds_none()
    {
        Workspace workspace = CreateWorkspace();

        Assert.False(Path.Exists(Path.Combine(workspace.Root, "specs")));
    }

    [Fact]
    public void Assert_a_ticket_without_a_spec_still_gets_a_start_to_compare_with()
    {
        Ticket ticket = _repository.ReadTicket();
        File.Delete(ticket.SpecFile);

        Workspace compared = Workspace.CreateToCompare(_repository.Files, ticket, _work, CopyKind.WithoutSkills);

        Assert.False(Path.Exists(Path.Combine(compared.Root, "specs")));
    }

    [Fact]
    public void Assert_a_change_of_the_spec_applies_to_the_start_it_is_compared_with()
    {
        Ticket ticket = _repository.ReadTicket();
        Workspace written = Workspace.Create(_repository.Files, ticket, _work, spec: StartSpec.Approved);
        File.AppendAllText(Path.Combine(written.Root, CopiedSpec), "Built." + Lf);
        string diffFile = Path.Combine(_work.Path, "change.diff");
        File.WriteAllText(diffFile, written.DiffFromStart());

        Workspace compared = Workspace.CreateToCompare(_repository.Files, ticket, _other, written.Kind);
        compared.Apply(diffFile);

        Assert.EndsWith("Built." + Lf, File.ReadAllText(Path.Combine(compared.Root, CopiedSpec)));
    }
}
