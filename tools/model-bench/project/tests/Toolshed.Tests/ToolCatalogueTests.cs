namespace Toolshed.Tests;

public class ToolCatalogueTests
{
    private readonly ToolCatalogue _catalogue = new ToolCatalogue();

    [Fact]
    public void Assert_a_part_of_the_name_is_found()
    {
        Tool drill = new Tool(Id: "drill-1", Name: "Cordless Drill");
        _catalogue.Add(drill);
        _catalogue.Add(new Tool(Id: "ladder-1", Name: "Folding Ladder"));

        IReadOnlyList<Tool> found = _catalogue.Search("Drill");

        Assert.Equal([drill], found);
    }

    [Fact]
    public void Assert_the_same_id_is_refused()
    {
        _catalogue.Add(new Tool(Id: "drill-1", Name: "Cordless Drill"));

        Assert.Throws<ArgumentException>(() => _catalogue.Add(new Tool(Id: "drill-1", Name: "Hammer Drill")));
    }
}
