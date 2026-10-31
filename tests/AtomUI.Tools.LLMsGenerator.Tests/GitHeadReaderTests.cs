using AtomUI.Tools.LLMsGenerator.Catalog;
using Shouldly;
using Xunit;

namespace AtomUI.Tools.LLMsGenerator.Tests;

public class GitHeadReaderTests : IDisposable
{
    private const string Sha = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0";

    private readonly string _root = Directory.CreateTempSubdirectory("atomui-tools-githead-").FullName;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void ReadsDetachedHead()
    {
        var git = Directory.CreateDirectory(Path.Combine(_root, ".git")).FullName;
        File.WriteAllText(Path.Combine(git, "HEAD"), Sha + "\n");
        GitHeadReader.TryRead(_root).ShouldBe(Sha);
    }

    [Fact]
    public void ReadsBranchRef()
    {
        var git = Directory.CreateDirectory(Path.Combine(_root, ".git")).FullName;
        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/main\n");
        Directory.CreateDirectory(Path.Combine(git, "refs/heads"));
        File.WriteAllText(Path.Combine(git, "refs/heads/main"), Sha + "\n");
        GitHeadReader.TryRead(_root).ShouldBe(Sha);
    }

    [Fact]
    public void ReadsPackedRef()
    {
        var git = Directory.CreateDirectory(Path.Combine(_root, ".git")).FullName;
        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(git, "packed-refs"), $"# pack-refs\n{new string('f', 40)} refs/heads/other\n{Sha} refs/heads/main\n^{new string('e', 40)}\n");
        GitHeadReader.TryRead(_root).ShouldBe(Sha);
    }

    [Fact]
    public void FollowsWorktreeGitFile()
    {
        var real = Directory.CreateDirectory(Path.Combine(_root, "elsewhere/wt")).FullName;
        File.WriteAllText(Path.Combine(real, "HEAD"), Sha + "\n");
        var worktree = Directory.CreateDirectory(Path.Combine(_root, "work")).FullName;
        File.WriteAllText(Path.Combine(worktree, ".git"), $"gitdir: {real}\n");
        GitHeadReader.TryRead(worktree).ShouldBe(Sha);

        var relative = Directory.CreateDirectory(Path.Combine(_root, "work2")).FullName;
        File.WriteAllText(Path.Combine(relative, ".git"), "gitdir: ../elsewhere/wt\n");
        GitHeadReader.TryRead(relative).ShouldBe(Sha);
    }

    [Fact]
    public void ReturnsNullWhenUnavailable()
    {
        GitHeadReader.TryRead(_root).ShouldBeNull();

        var git = Directory.CreateDirectory(Path.Combine(_root, ".git")).FullName;
        File.WriteAllText(Path.Combine(git, "HEAD"), "not a sha\n");
        GitHeadReader.TryRead(_root).ShouldBeNull();

        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/missing\n");
        GitHeadReader.TryRead(_root).ShouldBeNull();
    }
}
