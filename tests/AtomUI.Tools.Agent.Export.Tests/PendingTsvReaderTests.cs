using AtomUI.Tools.Agent.Export.I18n;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Export.Tests;

public sealed class PendingTsvReaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"atomui-agent-export-tests-{Guid.NewGuid():N}");

    public PendingTsvReaderTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    private string WriteTsv(string fileName, string content)
    {
        var path = Path.Combine(_directory, fileName);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void ReadsHeaderAndRows()
    {
        var path = WriteTsv("button.tsv",
            "id\ten\tzh\n" +
            "T:AtomUI.Desktop.Controls.Button\tA push button that triggers an operation.\t触发即时操作的按钮。\n" +
            "P:AtomUI.Desktop.Controls.Button.IsLoading\tWhether the button shows a loading indicator.\t是否显示加载状态。\n");

        var entries = PendingTsvReader.Read(path);

        entries.Count.ShouldBe(2);
        entries[0].Id.ShouldBe("T:AtomUI.Desktop.Controls.Button");
        entries[0].Source.ShouldBe("A push button that triggers an operation.");
        entries[0].Target.ShouldBe("触发即时操作的按钮。");
        entries[1].Id.ShouldBe("P:AtomUI.Desktop.Controls.Button.IsLoading");
        entries[1].Source.ShouldBe("Whether the button shows a loading indicator.");
        entries[1].Target.ShouldBe("是否显示加载状态。");
    }

    [Fact]
    public void RejectsMissingHeader()
    {
        var path = WriteTsv("no-header.tsv", "T:AtomUI.Desktop.Controls.Button\tA push button.\t按钮。\n");

        var exception = Should.Throw<FormatException>(() => PendingTsvReader.Read(path));

        exception.Message.ShouldContain("no-header.tsv");
        exception.Message.ShouldContain("line 1");
    }

    [Fact]
    public void SyncRejectsMalformedTsvRow()
    {
        // A tab or line break inside the text shifts the columns; the third line here keeps only two columns.
        var path = WriteTsv("malformed.tsv",
            "id\ten\tzh\n" +
            "P:AtomUI.Desktop.Controls.Button.IsLoading\tWhether the button is loading.\t是否加载中。\n" +
            "P:AtomUI.Desktop.Controls.Button.IsDanger\tWhether the button is dangerous.\n");

        var exception = Should.Throw<FormatException>(() => PendingTsvReader.Read(path));

        exception.Message.ShouldContain("malformed.tsv");
        exception.Message.ShouldContain("line 3");
    }
}
