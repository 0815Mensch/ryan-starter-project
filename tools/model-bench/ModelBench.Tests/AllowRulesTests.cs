using ModelBench.Sandbox;

namespace ModelBench.Tests;

public sealed class AllowRulesTests
{
    private const string GlobalRulePrintedBySbx = """
        {"rules":[{"id":"18f0e816-b18c-4cee-aa88-5a6ae3a69d24",
        "name":"18f0e816-b18c-4cee-aa88-5a6ae3a69d24",
        "policy_id":"local-policy","scope":"global","applies_to":"all","resource_type":"network",
        "decision":"allow","resources":["localhost:11500"],"origin":"local","layer":"local",
        "status":"active","editable":true,"provenance":{"created_via":"added"},
        "actions":["net:connect:tcp"]}]}
        """;

    private const string SandboxRulePrintedBySbx = """
        {
          "rules": [
            {
              "id": "78bbbec5-726a-4aa9-9a1b-0c65650db4f3",
              "name": "78bbbec5-726a-4aa9-9a1b-0c65650db4f3",
              "policy_id": "9352d653-6234-4d1a-9a81-f42147fc146e",
              "scope": "sandbox:modelbench-ef63fd961e9042538c5b19aa8aad81b2",
              "applies_to": "sandbox:modelbench-ef63fd961e9042538c5b19aa8aad81b2",
              "resource_type": "network",
              "decision": "allow",
              "resources": ["localhost:11500"],
              "origin": "scoped",
              "layer": "local",
              "status": "active",
              "editable": true,
              "sandbox_id": "modelbench-ef63fd961e9042538c5b19aa8aad81b2",
              "provenance": { "created_via": "added" },
              "actions": ["net:connect:tcp"]
            }
          ]
        }
        """;

    [Theory]
    [InlineData(GlobalRulePrintedBySbx)]
    [InlineData(SandboxRulePrintedBySbx)]
    public void Assert_the_rules_as_sbx_prints_them_are_understood(string printed)
    {
        KnownRules rules = Assert.IsType<KnownRules>(AllowRules.Read(printed));

        Assert.Equal(["localhost:11500"], rules.Resources);
    }

    [Theory]
    [InlineData(""" "targets": "**" """)]
    [InlineData(""" "scope": ["**"] """)]
    [InlineData(""" "scope": { "host": "**" } """)]
    [InlineData(""" "resource_type": ["**"] """)]
    [InlineData(""" "layer": { "host": "**" } """)]
    [InlineData(""" "editable": ["**"] """)]
    [InlineData(""" "sandbox_id": ["**"] """)]
    [InlineData(""" "sandbox_id": { "host": "**" } """)]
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
