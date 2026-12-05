using AtomUI.Tools.Agent.Docs.Tokens;
using Xunit;

namespace AtomUI.Tools.Agent.Docs.Tests;

public sealed class TokenSnapshotOutputTests
{
    [Fact]
    public void RestoresTheWholeBatchAndRetiresOnlyTheSelectedSkippedProduct()
    {
        using var fixture = new PublicationTests.Fixture();
        var work = fixture.Path("token-work");
        TokenSnapshotOutput.Commit(work, [Snapshot("A", "old A"), Snapshot("B", "old B"), Snapshot("Other", "keep")]);
        var previous = fixture.Tree(work);
        var generated = new[] { Snapshot("A", "new A"), Snapshot("B", null) };
        var invoked = new List<string>();
        Assert.Throws<IOException>(() => TokenSnapshotOutput.Commit(work, generated, path =>
        {
            invoked.Add(path);
            if (invoked.Count == 4)
                throw new IOException("Fixture publication failure.");
        }));
        Assert.Equal(4, invoked.Count);
        Assert.Equal(previous, fixture.Tree(work));
        TokenSnapshotOutput.Commit(work, generated);
        Assert.Equal("new A", File.ReadAllText(TokenEvidence.SnapshotPath(work, "A")));
        Assert.False(File.Exists(TokenEvidence.SnapshotPath(work, "B")));
        Assert.Null(TokenEvidence.Read<SnapshotReceipt>(TokenEvidence.ReceiptPath(work, "B")).Provider);
        Assert.Equal("keep", File.ReadAllText(TokenEvidence.SnapshotPath(work, "Other")));
    }

    private static SnapshotResult Snapshot(string product, string? content)
    {
        var receipt = new SnapshotReceipt(1, product, "1.0.0", new string('a', 40), new string('b', 64),
            new string('c', 64), content is null ? null : "Fixture::Export",
            content is null ? null : TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(content)));
        return new SnapshotResult(product, content, receipt);
    }
}
