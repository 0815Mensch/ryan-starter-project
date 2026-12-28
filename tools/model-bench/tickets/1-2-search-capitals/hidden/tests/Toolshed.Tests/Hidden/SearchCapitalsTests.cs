namespace Toolshed.Tests.Hidden;

public class SearchCapitalsTests
{
    private static readonly Tool Drill = new Tool(Id: "drill-1", Name: "Cordless Drill");

    private readonly ToolCatalogue _catalogue = new ToolCatalogue();

    public SearchCapitalsTests()
    {
        _catalogue.Add(Drill);
        _catalogue.Add(new Tool(Id: "ladder-1", Name: "Folding Ladder"));
    }

    [Fact]
    public void Assert_other_capitals_are_found()
    {
        IReadOnlyList<Tool> mixed = _catalogue.Search("dRILL");
        IReadOnlyList<Tool> small = _catalogue.Search("drill");

        Assert.Equal([Drill], mixed);
        Assert.Equal([Drill], small);
    }

    [Fact]
    public void Assert_no_match_is_empty()
    {
        IReadOnlyList<Tool> found = _catalogue.Search("Saw");

        Assert.Empty(found);
    }
}
