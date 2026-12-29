namespace Starter.Tests;

internal sealed class JiraWorkspace : IDisposable
{
    public JiraWorkspace()
    {
        TicketPath = Path.Combine(Folder, "ticket.md");
        Jira.Start();
    }

    public string Folder { get; } = Directory.CreateTempSubdirectory().FullName;

    public string TicketPath { get; }

    public MockServer Jira { get; } = new MockServer();

    public ProgramRun Run(params string[] arguments) =>
        JiraScript.Run(new JiraSettings(Jira.Address), arguments);

    public void Dispose()
    {
        Jira.Dispose();
        Directory.Delete(Folder, recursive: true);
    }
}
