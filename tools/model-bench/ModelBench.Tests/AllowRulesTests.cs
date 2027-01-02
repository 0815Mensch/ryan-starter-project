using ModelBench.Sandbox;

namespace ModelBench.Tests;

public sealed class AllowRulesTests
{
    private const string PrintedBySbx = """
        {"rules":[{"id":"18f0e816-b18c-4cee-aa88-5a6ae3a69d24",
        "name":"18f0e816-b18c-4cee-aa88-5a6ae3a69d24",
        "policy_id":"local-policy","scope":"global","applies_to":"all","resource_type":"network",
        "decision":"allow","resources":["localhost:11500"],"origin":"local","layer":"local",
        "status":"active","editable":true,"provenance":{"created_via":"added"},
        "actions":["net:connect:tcp"]}]}
        """;

    [Fact]
    public void Assert_the_rules_as_sbx_prints_them_are_understood()
    {
        KnownRules rules = Assert.IsType<KnownRules>(AllowRules.Read(PrintedBySbx));

        Assert.Equal(["localhost:11500"], rules.Resources);
    }

    [Theory]
    [InlineData(""" "targets": "**" """)]
    [InlineData(""" "scope": ["**"] """)]
    [InlineData(""" "scope": { "host": "**" } """)]
    [InlineData(""" "resource_type": ["**"] """)]
    [InlineData(""" "layer": { "host": "**" } """)]
    [InlineData(""" "editable": ["**"] """)]
    [InlineData(""" "provenance": "**" """)]
    [InlineData(""" "provenance": [{ "created_via": "added" }] """)]
    [InlineData(""" "provenance": { "target": "**" } """)]
    [InlineData(""" "provenance": { "created_via": "added", "resources": ["**"] } """)]
    [InlineData(""" "provenance": { "created_via": ["**"] } """)]
    [InlineData(""" "provenance": { "created_via": { "host": "**" } } """)]
    public void Assert_a_field_that_could_name_a_target_is_not_understood(string field) =>
        Assert.IsType<UnknownRules>(
            AllowRules.Read($$"""{ "rules": [{ "resources": ["localhost:11500"], {{field}} }] }"""));
}
