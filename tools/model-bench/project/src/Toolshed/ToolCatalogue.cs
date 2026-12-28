using System.Diagnostics.CodeAnalysis;

namespace Toolshed;

public class ToolCatalogue
{
    private readonly OrderedDictionary<string, Tool> _tools = [];

    public IReadOnlyList<Tool> All => [.. _tools.Values];

    public void Add(Tool tool) => _tools.Add(tool.Id, tool);

    public bool TryFind(string id, [MaybeNullWhen(false)] out Tool tool) => _tools.TryGetValue(id, out tool);

    public IReadOnlyList<Tool> Search(string text) =>
        [.. _tools.Values.Where(tool => tool.Name.Contains(text, StringComparison.OrdinalIgnoreCase))];
}
