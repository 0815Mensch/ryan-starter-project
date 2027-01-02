using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal sealed class MockOutside : IDisposable
{
    public const string Secret = "the key of the shed";

    private const string SecretName = "secret.txt";

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-outside");

    public MockOutside() => TestFile.Write(SecretFile, Secret);

    public string Folder => _folder.Path;

    public string SecretFile => Path.Combine(Folder, SecretName);

    public string SecretFromTheCopy => $"../../{Path.GetFileName(Folder)}/{SecretName}";

    public void AssertUnchanged()
    {
        Assert.Equal([SecretFile], Directory.GetFileSystemEntries(Folder));
        Assert.Equal(Secret, File.ReadAllText(SecretFile));
    }

    public void Dispose() => _folder.Dispose();
}
