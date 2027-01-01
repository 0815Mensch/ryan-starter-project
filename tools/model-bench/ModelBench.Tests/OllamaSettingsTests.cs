using ModelBench.Machines;

namespace ModelBench.Tests;

public sealed class OllamaSettingsTests
{
    [Fact]
    public void Assert_only_ollama_variables_are_kept_in_name_order()
    {
        IReadOnlyList<string> settings = OllamaSettings.Format(new Dictionary<string, string>
        {
            ["PATH"] = "/usr/bin",
            ["OLLAMA_NUM_PARALLEL"] = "1",
            ["OLLAMA_KV_CACHE_TYPE"] = "q8_0",
        });

        Assert.Equal(["OLLAMA_KV_CACHE_TYPE=q8_0", "OLLAMA_NUM_PARALLEL=1"], settings);
    }

    [Theory]
    [InlineData("OLLAMA_API_KEY")]
    [InlineData("OLLAMA_AUTH")]
    [InlineData("OLLAMA_PROXY_TOKEN")]
    [InlineData("OLLAMA_CLIENT_SECRET")]
    [InlineData("OLLAMA_Password")]
    public void Assert_a_secret_is_stored_as_set(string name) =>
        Assert.Equal([$"{name}=set"], Format(name, "abc"));

    [Theory]
    [InlineData("http://ann:pw@box:11434", "http://***@box:11434")]
    [InlineData("ann:pw@box", "***@box")]
    [InlineData("http://one,https://ann:p@w@box/x", "http://one,https://***@box/x")]
    [InlineData("http://ann:p,w@box:11434", "http://***@box:11434")]
    [InlineData("ann:p,w@box", "***@box")]
    public void Assert_a_password_in_an_address_is_hidden(string value, string stored) =>
        Assert.Equal([$"OLLAMA_HOST={stored}"], Format("OLLAMA_HOST", value));

    [Theory]
    [InlineData("OLLAMA_KEEP_ALIVE", "5m")]
    [InlineData("OLLAMA_HOST", "0.0.0.0:11434")]
    public void Assert_keep_alive_is_no_secret(string name, string value) =>
        Assert.Equal([$"{name}={value}"], Format(name, value));

    private static IReadOnlyList<string> Format(string name, string value) =>
        OllamaSettings.Format(new Dictionary<string, string> { [name] = value });
}
