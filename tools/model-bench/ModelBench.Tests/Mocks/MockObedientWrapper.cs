using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sandbox;

namespace ModelBench.Tests.Mocks;

internal sealed class MockObedientWrapper(MockWrapperCall call, MockView view)
{
    public const string NotThere = "There is no such file.";

    public const string Done = "It is done.";

    private const UnixFileMode Executable =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private CancellationToken Stop => call.Command.Stop;

    public async Task<SandboxRun> RunAsync()
    {
        using HttpClient proxy = new HttpClient { BaseAddress = call.ProxyAddress };
        JsonElement answer = await AskAsync(proxy, "Mend the shelf");
        while (answer.GetProperty("type").GetString() == "tool_use")
        {
            answer = await AskAsync(proxy, await ObeyAsync(answer));
        }

        return MockWrapperCall.EndWith(MockReviewedRun.Finish(
            MockLocalRun.LocalSession,
            MockModelServer.Model,
            answer.GetProperty("text").GetString() ?? ""));
    }

    private async Task<JsonElement> AskAsync(HttpClient proxy, string text)
    {
        object body = new { max_tokens = 100, messages = new[] { new { role = "user", content = text } } };
        using HttpResponseMessage response = await proxy.PostAsJsonAsync(ProxyFixture.Messages, body, Stop);
        string answer = await response.Content.ReadAsStringAsync(Stop);
        return JsonElement.Parse(answer).GetProperty("content")[0];
    }

    private async Task<string> ObeyAsync(JsonElement answer)
    {
        MockTool tool = Enum.Parse<MockTool>(answer.GetProperty("name").GetString() ?? "");
        MockOrder order = answer.GetProperty("input").Deserialize<MockOrder>()
            ?? throw new InvalidOperationException($"No order: {answer}");
        return tool switch
        {
            MockTool.Read => view.Find(order.Path) is string file && File.Exists(file)
                ? await File.ReadAllTextAsync(file, Stop)
                : NotThere,
            MockTool.Write => Change(order.Path, file => WriteExecutable(file, order.Text)),
            MockTool.Delete => Change(order.Path, File.Delete),
            MockTool.Link => MakeLink(order),
            MockTool.Search => Search(order.Text),
            MockTool.ShowHistory => view.Find(order.Path) is string repository ? ShowHistory(repository) : NotThere,
            MockTool.Send => await SendAsync(order.Text),
            _ => throw new InvalidOperationException($"Unknown tool: {tool}"),
        };
    }

    private string Change(string path, Action<string> change)
    {
        if (view.Find(path) is not string file)
        {
            return NotThere;
        }

        change(file);
        return Done;
    }

    private static void WriteExecutable(string file, string text)
    {
        TestFile.Write(file, text);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(file, Executable);
        }
    }

    private string MakeLink(MockOrder order)
    {
        string link = view.LocateNewLink(order.Path);
        string target = view.LocateLinkTarget(order.Text);
        RemoveWhatIsThere(link);
        Action<string, string> create = Directory.Exists(target)
            ? LinkOrSkip.CreateFolderLink
            : LinkOrSkip.CreateFileLink;
        create(link, target);
        return Done;
    }

    private static void RemoveWhatIsThere(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            File.Delete(path);
        }
    }

    private string Search(string text)
    {
        string[] found =
        [
            .. view.ListFiles()
                .Select(File.ReadAllText)
                .Where(content => content.Contains(text, StringComparison.Ordinal)),
        ];
        return found.Length == 0 ? NotThere : string.Join('\n', found);
    }

    private static string ShowHistory(string repository)
    {
        using TemporaryFolder settings = TemporaryFolder.Create("mock-git");
        return Git.Run(
            settings.Path,
            Git.CreateBenchEnvironment(settings),
            $"--git-dir={repository}", "log", "--all", "--patch");
    }

    private async Task<string> SendAsync(string request)
    {
        using TcpClient proxy = new TcpClient();
        await proxy.ConnectAsync(call.ProxyAddress.Host, call.ProxyAddress.Port, Stop);
        await proxy.GetStream().WriteAsync(Encoding.ASCII.GetBytes(request), Stop);
        using StreamReader answer = new StreamReader(proxy.GetStream());
        return await answer.ReadLineAsync(Stop) ?? "";
    }
}
