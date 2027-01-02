using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed record RunKey(string Ticket, string Shared)
{
    private static readonly string[] TicketInputs = ["ticket.md", "spec.md", "start.diff", "hidden"];

    private static readonly string[] SpecTestTicketInputs = ["ticket.md", "start.diff"];

    public static RunKey Of(RunInputs inputs)
    {
        SharedContent shared = ListSharedContent(inputs);

        // Only a sandbox key holds more, so the keys of results built elsewhere stay as they were stored.
        return new RunKey(
            Ticket: inputs.IsSpecTest
                ? HashSpecTestTicket(inputs.Files, inputs.Ticket)
                : HashTicket(inputs.Files, inputs.Ticket),
            Shared: inputs.Place == BuildPlace.Sandbox
                ? Hash(new SandboxContent(shared, inputs.Sandbox))
                : Hash(shared));
    }

    public static string HashTicket(RepositoryFiles files, Ticket ticket) =>
        Hash(ListTicketContent(files, ticket, TicketInputs));

    public static string HashSpecTestTicket(RepositoryFiles files, Ticket ticket) =>
        Hash(ListTicketContent(files, ticket, SpecTestTicketInputs));

    public static string HashSkills(RepositoryFiles files) =>
        Hash(SkillCopy.Paths.SelectMany(path => ReadRootFiles(files.Root, path)).ToList());

    public static RunKey ForCase(RunKey run, ReviewCase reviewCase)
    {
        string[] diffs = [.. reviewCase.Diffs.Select(Encode)];
        string? finalSpec = File.Exists(reviewCase.FinalSpecFile) ? Encode(reviewCase.FinalSpecFile) : null;
        return run with { Ticket = Hash(new CaseContent(run.Ticket, diffs) { FinalSpec = finalSpec }) };
    }

    public static RunKey ForPrompt(RunKey run, string prompt) =>
        run with { Shared = Hash(new PromptContent(run.Shared, prompt)) };

    private static string Hash<T>(T content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)));

    private static List<KeyFile> ListTicketContent(RepositoryFiles files, Ticket ticket, string[] inputs)
    {
        using TemporaryFolder workFolder = TemporaryFolder.Create("key");
        Workspace workspace = Workspace.Create(files, ticket, workFolder);
        IEnumerable<string> buildRules = files.BuildRules.Select(rule => Path.GetFileName(rule));
        IEnumerable<string> project = workspace.ListModelFiles().Except(buildRules, StringComparer.Ordinal);
        return
        [
            .. project.SelectMany(file => ReadFiles(workspace.Root, file)),
            .. inputs.SelectMany(path => ReadFiles(ticket.Folder, path)),
        ];
    }

    private static SharedContent ListSharedContent(RunInputs inputs)
    {
        bool hasReviewer = inputs.IsReviewed;
        bool usesSkills = inputs.Setup.UsesSkills;
        string writerPrompt = NameWriterPrompt(inputs);
        string[] prompts = hasReviewer ? [writerPrompt, "review.md"] : [writerPrompt];
        IEnumerable<string> skillInputs = usesSkills ? SkillCopy.Paths : [];
        IEnumerable<string> rootInputs =
            inputs.Files.BuildRules.Select(rule => Path.GetFileName(rule)).Concat(skillInputs);
        return new SharedContent(
            Writer: inputs.Setup.Writer.ToString(),
            Reviewer: inputs.Setup.Reviewer.FolderPart,
            Models: inputs.Models,
            Limits: inputs.Limits,
            Place: inputs.Place,
            ContextTokens: inputs.ContextTokens,
            RuleSources: [.. inputs.RuleSources.Where(source => source.CountsFor(inputs))],
            Files:
            [
                .. rootInputs.SelectMany(path => ReadRootFiles(inputs.Files.Root, path)),
                .. prompts.SelectMany(path => ReadFiles(inputs.Files.BenchFolder, path)),
            ])
        {
            Method = inputs.Setup.Method,
        };
    }

    private static string NameWriterPrompt(RunInputs inputs) =>
        (inputs.IsSpecTest, inputs.Setup.UsesSkills) switch
        {
            (true, _) => WriterBrief.SpecFileName,
            (_, true) => WriterBrief.FileName,
            _ => "writer.md",
        };

    private static IEnumerable<KeyFile> ReadRootFiles(string root, string path)
    {
        if (path != WorkerInstructions.FileName)
        {
            return ReadFiles(root, path);
        }

        string text = WorkerInstructions.ReadFrom(Path.Combine(root, path));
        return [new KeyFile(Path: path, Content: Convert.ToBase64String(Encoding.UTF8.GetBytes(text)))];
    }

    private static IEnumerable<KeyFile> ReadFiles(string root, string path)
    {
        string full = Path.Combine(root, path);
        IEnumerable<string> files = Directory.Exists(full)
            ? Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            : new[] { full }.Where(File.Exists);
        return files.Select(file => new KeyFile(
            Path: System.IO.Path.GetRelativePath(root, file).Replace('\\', '/'),
            Content: Encode(file)));
    }

    // CR LF counts as LF, as in the copy a model works in, so the checkout's line endings are no part of a key.
    // Latin-1 gives every byte back as it was.
    private static string Encode(string file)
    {
        string bytes = Encoding.Latin1.GetString(File.ReadAllBytes(file));
        return Convert.ToBase64String(Encoding.Latin1.GetBytes(bytes.Replace("\r\n", "\n", StringComparison.Ordinal)));
    }

    private sealed record KeyFile(string Path, string Content);

    private sealed record CaseContent(string Ticket, IReadOnlyList<string> Diffs)
    {
        // Left out for a spec case, so the keys of spec reviews stay as they were stored.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FinalSpec { get; init; }
    }

    private sealed record PromptContent(string Shared, string Prompt);

    private sealed record SandboxContent(SharedContent Shared, SandboxRules Sandbox);

    private sealed record SharedContent(
        string Writer,
        string Reviewer,
        ModelIds Models,
        Limits Limits,
        BuildPlace Place,
        int ContextTokens,
        IReadOnlyList<RuleSource> RuleSources,
        IReadOnlyList<KeyFile> Files)
    {
        // Left out without skills, so the keys of those results stay as they were stored.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public ReviewMethod Method { get; init; }
    }
}

public sealed record RunInputs(
    RepositoryFiles Files,
    Ticket Ticket,
    Setup Setup,
    ModelIds Models,
    Limits Limits,
    BuildPlace Place,
    int ContextTokens,
    IReadOnlyList<RuleSource> RuleSources)
{
    public const int ModelsOwnContext = 0;

    public SandboxRules Sandbox { get; init; } = SandboxRules.NotUsed;

    public ReviewerChoice ReviewerAfterSkills { get; init; } = new NoReviewer();

    public bool IsSpecTest { get; init; }

    public bool IsReviewed => Setup.Reviewer is WithReviewer || ReviewerAfterSkills is WithReviewer;
}

public sealed record SandboxRules(string TemplateBuildId, string NetworkRules)
{
    public static readonly SandboxRules NotUsed = new SandboxRules(TemplateBuildId: "", NetworkRules: "");

    public static SandboxRules Of(IBuildHost host) => host is SandboxBuildHost sandboxed ? sandboxed.Rules : NotUsed;
}

public sealed record ModelIds(string Writer, string Reviewer);

public sealed record RuleSource(string Name, string Text)
{
    public bool CountsFor(RunInputs inputs) =>
        IsForThePlace(inputs.Place)
        && IsForTheReviewer(inputs)
        && IsForTheModels(inputs.Setup)
        && IsForTheSkills(inputs.Setup);

    public static IReadOnlyList<RuleSource> ReadEmbedded()
    {
        Assembly assembly = typeof(RuleSource).Assembly;
        IEnumerable<string> names = assembly.GetManifestResourceNames().Order(StringComparer.Ordinal);
        return [.. names.Select(name => Read(assembly, name))];
    }

    private bool IsForThePlace(BuildPlace place) => place == BuildPlace.Bubblewrap || !IsPartOf(".Bubblewrap.");

    private bool IsForTheReviewer(RunInputs inputs) =>
        inputs.IsReviewed
        || inputs.Setup.Method == ReviewMethod.Handoff
        || !IsPartOf(".Running.Review");

    private bool IsForTheSkills(Setup setup) =>
        IsForTheHomeSkills(setup)
        && (setup.Method switch
        {
            ReviewMethod.Handoff => !IsOfTheSubagents,
            ReviewMethod.Continuous => !IsOfTheHandoff,
            _ => !(IsOfTheHandoff || IsOfTheSkills || IsOfTheSubagents),
        });

    private bool IsForTheHomeSkills(Setup setup) =>
        !IsPartOf(".Wrappers.Skills.HomeSkills.")
        || (setup.UsesSkills && setup.LocalWrapper is Wrapper.Codex or Wrapper.Pi or Wrapper.Qwen);

    private bool IsOfTheHandoff => IsPartOf(".Running.Handoff") || IsPartOf(".Sessions.ReplyLine.");

    private bool IsOfTheSkills =>
        IsPartOf(".Wrappers.Skills.") || IsPartOf(".Running.SkillCopy.") || IsPartOf(".Running.WriterBrief.");

    private bool IsOfTheSubagents => IsPartOf(".Wrappers.Subagents.");

    private bool IsForTheModels(Setup setup)
    {
        if (IsPartOf(".Sessions.PassedVariables."))
        {
            return setup.HasClaudeRole;
        }

        if (IsPartOf(".Sessions.ClaudeCommand.") && setup.HasClaudeRole)
        {
            return true;
        }

        bool isOfLocalRoles =
            IsPartOf(".Local.") || IsPartOf(".Sessions.Wrappers.") || IsStartOf(Wrapper.ClaudeCode);
        return !isOfLocalRoles || (setup.HasLocalRole && !IsStartOfAnother(setup.LocalWrapper));
    }

    private bool IsStartOfAnother(Wrapper used) =>
        Array.Exists(Enum.GetValues<Wrapper>(), wrapper => wrapper != used && IsStartOf(wrapper));

    private bool IsStartOf(Wrapper wrapper) =>
        IsPartOf($".Sessions.Wrappers.{wrapper}Launch.")
        || IsPartOf($".Sessions.Wrappers.Skills.{wrapper}SkillsLaunch.")
        || (wrapper == Wrapper.ClaudeCode && IsPartOf(".Sessions.ClaudeCommand."));

    private bool IsPartOf(string part) => Name.Contains(part, StringComparison.Ordinal);

    private static RuleSource Read(Assembly assembly, string name)
    {
        using Stream stream = assembly.GetManifestResourceStream(name) ?? throw new UnreachableException();
        using StreamReader reader = new StreamReader(stream);
        return new RuleSource(Name: name, Text: reader.ReadToEnd());
    }
}
