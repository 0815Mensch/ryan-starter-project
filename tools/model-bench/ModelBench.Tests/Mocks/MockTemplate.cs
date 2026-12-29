using ModelBench.Copies;
using ModelBench.Sandbox;

namespace ModelBench.Tests.Mocks;

internal static class MockTemplate
{
    public const string Name = "modelbench:oak";

    public static readonly Template Usual = new Template(Name: Name, BuildId: "oak");

    public static void Write(RepositoryFiles files) =>
        new TemplateManifest(
                Name: Name,
                SystemImage: "shell@sha256:oak",
                SdkVersion: "10.0.100",
                Packages: [],
                WrapperVersions: new Dictionary<string, string>())
            .Write(Template.LocateManifest(files));
}
