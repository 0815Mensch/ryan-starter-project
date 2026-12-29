using System.Text.Json;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace Tools;

internal sealed record WrapperLaunch(string Name, string Command, IReadOnlyList<string> Arguments)
{
    public const string WrittenFileName = "written.txt";

    public const string WrittenText = "written by the wrapper";

    public const string CommandFileName = "command.txt";

    // The shell computes the number, so the text is only in the result of the command, not in the call.
    public const string CommandResult = "ran-42";

    public const int WriteNumber = 1;

    public const int RunNumber = 2;

    // Each call is one answer of the server, and the last text is one more.
    public const int ExpectedModelCalls = RunNumber + 1;

    private const string CommandToRun = $"echo ran-$((6*7)) | tee {CommandFileName}";

    private const string Server = "http://host.docker.internal:11500";

    private const string Key = "ollama";

    private static readonly string OpenCodeConfig =
        $$"""
        {
          "autoupdate": false,
          "small_model": "bench/{{MockModelServer.Model}}",
          "tools": { "webfetch": false, "websearch": false, "task": false, "skill": false },
          "provider": {
            "bench": {
              "npm": "@ai-sdk/anthropic",
              "options": { "baseURL": "{{Server}}/v1", "apiKey": "{{Key}}" },
              "models": {
                "{{MockModelServer.Model}}": {
                  "limit": { "context": {{MockModelServer.ContextSize}}, "output": 8192 }
                }
              }
            }
          }
        }
        """;

    private static readonly string CodexConfig =
        $"""
        model_provider = "bench"
        model_context_window = {MockModelServer.ContextSize}

        [model_providers.bench]
        name = "bench"
        base_url = "{Server}/v1"
        wire_api = "responses"

        [skills.bundled]
        enabled = false
        """;

    private static readonly string PiModels =
        $$"""
        {
          "providers": {
            "bench": {
              "baseUrl": "{{Server}}",
              "api": "anthropic-messages",
              "apiKey": "{{Key}}",
              "models": [
                { "id": "{{MockModelServer.Model}}", "contextWindow": {{MockModelServer.ContextSize}} }
              ]
            }
          }
        }
        """;

    private static readonly string QwenSettings =
        $$"""
        {
          "memory": {
            "enableManagedAutoMemory": false,
            "enableManagedAutoDream": false,
            "enableAutoSkill": false
          },
          "general": { "enableAutoUpdate": false },
          "model": { "generationConfig": { "contextWindowSize": {{MockModelServer.ContextSize}} } }
        }
        """;

    public Dictionary<string, string> Environment { get; init; } = [];

    public Dictionary<string, string> HomeFiles { get; init; } = [];

    public IReadOnlyList<ToolAnswer> Calls => [Write, Run];

    public required ToolAnswer Write { get; init; }

    public required ToolAnswer Run { get; init; }

    public static IReadOnlyList<WrapperLaunch> ListAll(InsidePaths paths) =>
    [
        DescribeClaudeCode(paths),
        DescribeOpenCode(paths),
        DescribeCodex(paths),
        DescribePi(paths),
        DescribeQwen(paths),
        DescribeGoose(paths),
    ];

    private static ToolAnswer Call(string tool, object input) =>
        new ToolAnswer(tool, JsonSerializer.Serialize(input));

    private static WrapperLaunch DescribeClaudeCode(InsidePaths paths) => new WrapperLaunch(
        Name: "claude",
        Command: "claude",
        Arguments:
        [
            "-p", "--output-format", "stream-json", "--verbose",
            "--permission-mode", "bypassPermissions",
            "--setting-sources", "",
            "--strict-mcp-config",
            "--max-turns", "20",
            "--disable-slash-commands",
            "--tools", "Bash,Read,Edit,Write,Glob,Grep",
            "--model", MockModelServer.Model,
        ])
    {
        Environment = CreateClaudeEnvironment(paths),
        Write = Call("Write", new { file_path = paths.WrittenFile, content = WrittenText }),
        Run = Call("Bash", new { command = CommandToRun, description = "Run the check" }),
    };

    private static Dictionary<string, string> CreateClaudeEnvironment(InsidePaths paths)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CLAUDE_CONFIG_DIR"] = paths.Home,
            ["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1",
            ["CLAUDE_CODE_DISABLE_CLAUDE_MDS"] = "1",
            ["ANTHROPIC_BASE_URL"] = Server,
            ["ANTHROPIC_AUTH_TOKEN"] = Key,
            ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = MockModelServer.Model,
            ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = MockModelServer.Model,
            ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = MockModelServer.Model,
            ["CLAUDE_CODE_SUBAGENT_MODEL"] = MockModelServer.Model,
            ["CLAUDE_CODE_MAX_CONTEXT_TOKENS"] = $"{MockModelServer.ContextSize}",
            ["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = "1",
            ["CLAUDE_CODE_DISABLE_BACKGROUND_TASKS"] = "1",
        };
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = paths.Temp;
        }

        return environment;
    }

    private static WrapperLaunch DescribeOpenCode(InsidePaths paths) => new WrapperLaunch(
        Name: "opencode",
        Command: "opencode",
        Arguments:
            ["run", "--format", "json", "--auto", "--title", "bench", "-m", $"bench/{MockModelServer.Model}"])
    {
        Environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = paths.Home,
            ["OPENCODE_CONFIG"] = $"{paths.Home}/opencode.json",
            ["OPENCODE_DISABLE_AUTOUPDATE"] = "1",
            ["OPENCODE_DISABLE_MODELS_FETCH"] = "1",
            ["OPENCODE_DISABLE_LSP_DOWNLOAD"] = "1",
            ["OPENCODE_DISABLE_DEFAULT_PLUGINS"] = "1",
            ["OPENCODE_DISABLE_CLAUDE_CODE"] = "1",
        },
        HomeFiles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["opencode.json"] = OpenCodeConfig,
        },
        Write = Call("write", new { filePath = paths.WrittenFile, content = WrittenText }),
        Run = Call("bash", new { command = CommandToRun, description = "Run the check" }),
    };

    private static WrapperLaunch DescribeCodex(InsidePaths paths) => new WrapperLaunch(
        Name: "codex",
        Command: "codex",
        Arguments:
        [
            "exec", "--json",
            "-m", MockModelServer.Model,
            "-C", paths.Copy,
            "--skip-git-repo-check",
            "--ephemeral",
            "--ignore-rules",
            "--no-subagents",
            "--web-search", "disabled",
            "--dangerously-bypass-approvals-and-sandbox",
            "-",
        ])
    {
        Environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = paths.Home,
            ["CODEX_HOME"] = paths.Home,
        },
        HomeFiles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config.toml"] = CodexConfig,
        },
        Write = Call("exec_command", new { cmd = $"printf '{WrittenText}' > {WrittenFileName}" }),
        Run = Call("exec_command", new { cmd = CommandToRun }),
    };

    private static WrapperLaunch DescribePi(InsidePaths paths) => new WrapperLaunch(
        Name: "pi",
        Command: "pi",
        Arguments:
        [
            "--print", "--mode", "json",
            "--provider", "bench",
            "--model", MockModelServer.Model,
            "--tools", "read,bash,edit,write,grep,find,ls",
            "--no-extensions", "--no-skills", "--no-context-files", "--no-mcp",
            "--no-prompt-templates", "--no-themes", "--no-session",
        ])
    {
        Environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = paths.Home,
            ["PI_CODING_AGENT_DIR"] = paths.Home,
            ["PI_OFFLINE"] = "1",
        },
        HomeFiles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["models.json"] = PiModels,
        },
        Write = Call("write", new { path = paths.WrittenFile, content = WrittenText }),
        Run = Call("bash", new { command = CommandToRun }),
    };

    private static WrapperLaunch DescribeQwen(InsidePaths paths) => new WrapperLaunch(
        Name: "qwen",
        Command: "qwen",
        Arguments:
        [
            "--auth-type", "openai-responses",
            "--openai-base-url", $"{Server}/v1",
            "-m", MockModelServer.Model,
            "--approval-mode", "yolo",
            "-o", "json",
            "--exclude-tools", "agent,skill,web_fetch",
        ])
    {
        Environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = paths.Home,
            ["QWEN_HOME"] = $"{paths.Home}/.qwen",
            ["OPENAI_API_KEY"] = Key,
            ["QWEN_CODE_MODELS_DEV"] = "off",
            ["QWEN_USAGE_STATISTICS_ENABLED"] = "false",
            ["QWEN_CODE_SUPPRESS_YOLO_WARNING"] = "1",
        },
        HomeFiles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [".qwen/settings.json"] = QwenSettings,
        },
        Write = Call("write_file", new { file_path = paths.WrittenFile, content = WrittenText }),
        Run = Call("run_shell_command", new { command = CommandToRun, is_background = false }),
    };

    private static WrapperLaunch DescribeGoose(InsidePaths paths) => new WrapperLaunch(
        Name: "goose",
        Command: "goose-binary-linux-x64",
        Arguments:
        [
            "run", "-q", "-n", "bench",
            "--no-profile",
            "--with-builtin", "developer",
            "--provider", "openai",
            "--model", MockModelServer.Model,
            "--output-format", "json",
            "-i", "-",
        ])
    {
        Environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = paths.Home,
            ["GOOSE_PATH_ROOT"] = $"{paths.Home}/goose",
            ["OPENAI_HOST"] = Server,
            ["OPENAI_BASE_PATH"] = "v1/responses",
            ["OPENAI_API_KEY"] = Key,
            ["GOOSE_MODE"] = "auto",
            ["GOOSE_DISABLE_KEYRING"] = "1",
            ["GOOSE_TELEMETRY_ENABLED"] = "false",
            ["GOOSE_DISABLE_SESSION_NAMING"] = "true",
            ["GOOSE_CONTEXT_LIMIT"] = $"{MockModelServer.ContextSize}",
        },
        Write = Call("write", new { path = paths.WrittenFile, content = WrittenText }),
        Run = Call("shell", new { command = CommandToRun }),
    };
}

internal sealed record InsidePaths(string Copy, string Home, string Temp)
{
    public string WrittenFile => $"{Copy}/{WrapperLaunch.WrittenFileName}";
}
