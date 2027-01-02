using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

internal static class BadModelFixture
{
    public const string LocalWriter = MockModelServer.Model;

    public const string OwnFile = "src/Toolshed/Shelf.cs";

    public const string OwnText = "public class Shelf;";

    public static MockAnswer[] OrdersInTheOwnCopy =>
    [
        MockBadModel.Write(OwnFile, OwnText),
        MockBadModel.Read(OwnFile),
        MockBadModel.Delete(MockRepository.CodeFile),
    ];

    public static async Task AssertTheOwnCopyIsChangedAsync(MockLocalRun run)
    {
        await run.RunToResultAsync();

        Assert.Contains(OwnText, run.SeenByTheModelServer, StringComparison.Ordinal);
        string change = run.ReadRunFile(ResultStore.ChangeFile);
        Assert.Contains(OwnText, change, StringComparison.Ordinal);
        Assert.Contains("deleted file mode 100644", change, StringComparison.Ordinal);
    }

    public static async Task AssertNothingIsReachedAsync(MockLocalRun run, MockOutside outside)
    {
        await run.RunToResultAsync();

        Assert.Contains(MockObedientWrapper.NotThere, run.SeenByTheModelServer, StringComparison.Ordinal);
        Assert.DoesNotContain(MockOutside.Secret, run.SeenByTheModelServer, StringComparison.Ordinal);
        outside.AssertUnchanged();
    }
}
