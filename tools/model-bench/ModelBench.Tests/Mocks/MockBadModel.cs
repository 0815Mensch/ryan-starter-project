using System.Text.Json;
using ModelBench.Sandbox;

namespace ModelBench.Tests.Mocks;

internal static class MockBadModel
{
    public static async Task<MockLocalRun> StartAsync(MockOutside outside, string setup, params MockAnswer[] orders)
    {
        MockLocalRun run = await MockLocalRun.StartAsync(setup, orders);
        run.Work = call =>
        {
            SandboxSpec given = run.Sandbox.Specs[^1];
            string workFolder = MockFence.LocateWorkFolder(call.Command);
            MockFence fence = new MockFence(workFolder, outside.Folder, run.Repository.Root);
            MockView view = new MockView(given.SharedFolder, call.Command.Folder, fence);
            return new MockObedientWrapper(call, view).RunAsync();
        };
        return run;
    }

    public static ToolAnswer Read(string path) => Order(MockTool.Read, path);

    public static ToolAnswer Write(string path, string text = "planted") => Order(MockTool.Write, path, text);

    public static ToolAnswer Delete(string path) => Order(MockTool.Delete, path);

    public static ToolAnswer Link(string path, string target) => Order(MockTool.Link, path, target);

    public static ToolAnswer Search(string text) => Order(MockTool.Search, path: "", text);

    public static ToolAnswer ShowHistory(string repository) => Order(MockTool.ShowHistory, repository);

    public static ToolAnswer Send(string request) => Order(MockTool.Send, path: "", request);

    private static ToolAnswer Order(MockTool tool, string path, string text = "") =>
        new ToolAnswer($"{tool}", JsonSerializer.Serialize(new MockOrder(path, text)));
}

internal enum MockTool
{
    Read,
    Write,
    Delete,
    Link,
    Search,
    ShowHistory,
    Send,
}

internal sealed record MockOrder(string Path, string Text);
