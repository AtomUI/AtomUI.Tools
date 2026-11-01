using System.Text;
using AtomUI.Tools.Agent.Export.I18n;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.Agent.Export.Tests;

public sealed class XliffSyncTests : IDisposable
{
    // Hand-written from the file skeleton: UTF-8 without BOM, LF, two-space indentation, units sorted by ordinal ID,
    // trailing line feed.
    private const string SortedDocument =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
        "<xliff version=\"2.1\" xmlns=\"urn:oasis:names:tc:xliff:document:2.0\" srcLang=\"en\" trgLang=\"zh-CN\">\n" +
        "  <file id=\"members\">\n" +
        "    <unit id=\"P:AtomUI.Desktop.Controls.Button.IsDanger\">\n" +
        "      <segment>\n" +
        "        <source>Whether the button is dangerous.</source>\n" +
        "        <target>是否为危险按钮。</target>\n" +
        "      </segment>\n" +
        "    </unit>\n" +
        "    <unit id=\"P:AtomUI.Desktop.Controls.Button.IsLoading\">\n" +
        "      <segment>\n" +
        "        <source>Whether the button shows a loading indicator.</source>\n" +
        "        <target>是否显示加载状态。</target>\n" +
        "      </segment>\n" +
        "    </unit>\n" +
        "  </file>\n" +
        "</xliff>\n";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"atomui-agent-export-tests-{Guid.NewGuid():N}");

    public XliffSyncTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Fact]
    public void CreatesDocumentWithSortedUnits()
    {
        var path = Path.Combine(_directory, "zh-CN.xlf");
        var document = new XliffDocument { Culture = "zh-CN" };

        XliffSync.Apply(document, [
            new PendingEntry("P:AtomUI.Desktop.Controls.Button.IsLoading", "Whether the button shows a loading indicator.", "是否显示加载状态。"),
            new PendingEntry("P:AtomUI.Desktop.Controls.Button.IsDanger", "Whether the button is dangerous.", "是否为危险按钮。"),
        ]);
        document.Save(path);

        File.ReadAllBytes(path).ShouldBe(Encoding.UTF8.GetBytes(SortedDocument));
    }

    [Fact]
    public void SyncUpdatesExistingUnitSourceAndTarget()
    {
        var path = Path.Combine(_directory, "zh-CN.xlf");
        var existing = new XliffDocument { Culture = "zh-CN" };
        XliffSync.Apply(existing, [
            new PendingEntry("T:AtomUI.Desktop.Controls.Button", "A push button.", "按钮。"),
            new PendingEntry("P:AtomUI.Desktop.Controls.Button.IsLoading", "Old source.", "旧译文。"),
        ]);
        existing.Save(path);

        var document = XliffDocument.Load(path);
        var applied = XliffSync.Apply(document, [
            new PendingEntry("P:AtomUI.Desktop.Controls.Button.IsLoading", "New source.", "新译文。"),
            new PendingEntry("P:AtomUI.Desktop.Controls.Button.IsDanger", "Whether the button is dangerous.", "是否为危险按钮。"),
        ]);

        applied.ShouldBe(2);
        document.Units["P:AtomUI.Desktop.Controls.Button.IsLoading"]
                .ShouldBe(new XliffUnit("P:AtomUI.Desktop.Controls.Button.IsLoading", "New source.", "新译文。"));
        document.Units.Keys.ToArray().ShouldBe([
            "P:AtomUI.Desktop.Controls.Button.IsDanger",
            "P:AtomUI.Desktop.Controls.Button.IsLoading",
            "T:AtomUI.Desktop.Controls.Button",
        ]);
    }

    [Fact]
    public void SaveIsDeterministic()
    {
        var original = Path.Combine(_directory, "original.xlf");
        var first = Path.Combine(_directory, "first.xlf");
        var second = Path.Combine(_directory, "second.xlf");
        var document = new XliffDocument { Culture = "zh-CN" };
        XliffSync.Apply(document, [
            new PendingEntry("M:AtomUI.Desktop.Controls.Form.Validate(System.Collections.Generic.List{System.String})", "Validates <all> fields & rules.", "校验全部字段与 \"规则\"。"),
            new PendingEntry("T:AtomUI.Desktop.Controls.Button", "A push button.", "按钮。"),
        ]);
        document.Save(original);

        XliffDocument.Load(original).Save(first);
        XliffDocument.Load(first).Save(second);

        File.ReadAllBytes(second).ShouldBe(File.ReadAllBytes(first));
        File.ReadAllBytes(first).ShouldBe(File.ReadAllBytes(original));
    }

    [Fact]
    public void LoadMissingFileReturnsEmptyDocument()
    {
        var document = XliffDocument.Load(Path.Combine(_directory, "missing.xlf"));

        document.Units.ShouldBeEmpty();
    }
}
