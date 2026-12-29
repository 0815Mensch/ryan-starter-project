namespace Starter.Tests;

internal sealed class JiraWorkspace : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public JiraWorkspace()
    {
        TicketPath = Path.Combine(_folder, "ticket.md");
        Jira.Start();
    }

    public string TicketPath { get; }

    public MockServer Jira { get; } = new MockServer();

    public ProgramRun Run(params string[] arguments) =>
        JiraScript.Run(new JiraSettings(Jira.Address), arguments);

    public void Dispose()
    {
        Jira.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
