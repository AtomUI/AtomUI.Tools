"""Run the real M7 publisher against Git with an intentional concurrent push."""
import argparse
from pathlib import Path
import shutil
import sys

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts/agent_docs"))
from pipeline import digest, git, handoff, prepare, publish, read_json, write_json
from release import inspect_package

CORE = "Fixture.Core"
DESIGN = "Fixture.Design"
FIXTURE = Path(__file__).with_name("fixture")


def commit(root, message):
    git(root, "add", "--all")
    tree = git(root, "write-tree").stdout.strip()
    current = git(root, "rev-parse", "--verify", "HEAD", check=False)
    parents = [] if current.returncode else ["-p", current.stdout.strip()]
    candidate = git(root, "-c", "user.name=M7 Synthetic Fixture", "-c", "user.email=fixture@example.invalid",
                    "commit-tree", tree, *parents, "-m", message).stdout.strip()
    git(root, "update-ref", "--no-deref", "HEAD", candidate)
    return candidate


def product_source(destination, annotations):
    shutil.copytree(FIXTURE, destination)
    (destination / "dependencies").mkdir()
    shutil.copyfile(annotations, destination / "dependencies/AtomUI.Tools.Agent.Annotations.dll")
    git(destination, "init", "-q")
    versions = {}
    for version in ("6.1.4", "6.1.5", "7.0.0", "7.0.1"):
        props = destination / "Directory.Build.props"
        import re
        props.write_text(re.sub(r"<Version>[^<]+</Version>", f"<Version>{version}</Version>", props.read_text()))
        versions[version] = commit(destination, "Fixture " + version)
        git(destination, "tag", "v" + version, versions[version])
    return versions


def seed_local(directory):
    bare = directory / "remote.git"
    git(directory, "init", "--bare", bare)
    seed = directory / "seed"
    seed.mkdir()
    git(seed, "init")
    write_json(seed / "manifest.json", {"schemaVersion": 1, "products": []})
    (seed / "README.md").write_text("Synthetic library; preserved across publication.\n")
    commit(seed, "Initial fixture library")
    git(seed, "push", bare.as_uri(), "HEAD:refs/heads/main")
    return bare.as_uri()


def run(directory, tool, package, versions, source, remote, workflow_sha, *, skip_backfill=False, hosted=False, conflict_only=False):
    package_sha = digest(package)
    pkg = inspect_package(package)["version"]

    def stage(version, products=""):
        git(source, "checkout", "--detach", versions[version])
        suffix = version + ("-" + products if products else "")
        output = directory / ("prepared-" + suffix)
        if (output / "handoff.json").is_file():
            return output, handoff(source, output, pkg, package_sha, workflow_sha)[0]
        return output, prepare(source, directory / ("work-" + suffix), output, tool, pkg, package_sha, workflow_sha,
                               products, version, "dotnet build Products.slnx -c Release --no-incremental --verbosity minimal")

    def invoke(prepared, label, **kwargs):
        return publish(source, prepared, remote, directory / label, tool, pkg, package_sha, workflow_sha,
                       push=True, compare_full=True, **kwargs)

    if not conflict_only:
        for version in ("6.1.4", "7.0.0"):
            prepared, _ = stage(version)
            invoke(prepared, "publish-" + version)
    if hosted:
        return

    if not skip_backfill and not conflict_only:
        prepared, report = stage("6.1.5")
        published = invoke(prepared, "backfill")
        result = published["attempts"][-1]
        assert result["fullEqualsSparse"]
        assert report["sourceHead"] == versions["6.1.5"]
        invoke(prepared, "force-backfill", force=True)

    prepared_core, _ = stage("7.0.1", CORE)
    prepared_design, _ = stage("7.0.1", DESIGN)
    competitor = []

    def cause_race(attempt, _, base):
        if attempt == 0:
            other = invoke(prepared_core, "competing-source")
            assert other["attempts"][0]["base"] == base
            competitor.append(other["publishedCommit"])

    published = invoke(prepared_design, "conflict-retry", before_push=cause_race)
    first, retry = published["attempts"]
    assert first["outcome"] == "non-fast-forward" and retry["outcome"] == "published"
    assert retry["base"] == competitor[0]
    assert all(a["fullEqualsSparse"] for a in published["attempts"])
    print("Conflict re-run verified against", first["base"], "then", retry["base"],
          "with unchanged handoff", published["workSha256"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--tool", required=True, type=Path)
    parser.add_argument("--package", required=True, type=Path)
    parser.add_argument("--annotations", required=True, type=Path)
    parser.add_argument("--remote")
    parser.add_argument("--workflow-sha", default="a" * 40)
    parser.add_argument("--seed-only", action="store_true")
    parser.add_argument("--resume", action="store_true")
    parser.add_argument("--conflict-only", action="store_true")
    args = parser.parse_args()
    directory = args.out.resolve()
    directory.mkdir(parents=True, exist_ok=args.resume)
    source = directory / "product"
    if args.resume:
        versions = read_json(directory / "source-refs.json")
    else:
        versions = product_source(source, args.annotations.resolve())
        write_json(directory / "source-refs.json", versions)
    remote = args.remote or seed_local(directory)
    run(directory, args.tool.resolve(), args.package.resolve(), versions, source, remote,
        args.workflow_sha, hosted=args.seed_only, conflict_only=args.conflict_only)
