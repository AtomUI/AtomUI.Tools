"""Check or publish the exact workflow tag for an approved preview."""
import argparse
import json
from pathlib import Path
import re
from xml.etree import ElementTree

from pipeline import PipelineError, git, require_sha

PREVIEW = re.compile(r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)-preview\.[1-9][0-9]*\Z")


def release_tag(repo, approved_commit, workflow_commit, version, *, publish=False):
    require_sha(approved_commit, "approved commit")
    require_sha(workflow_commit, "workflow commit")
    actual = git(repo, "rev-parse", "HEAD").stdout.strip()
    if actual != approved_commit or workflow_commit != approved_commit:
        raise PipelineError("Approved commit does not match the workflow commit and checkout.")

    if not PREVIEW.fullmatch(version):
        raise PipelineError("The workflow tag requires an exact preview version, such as 1.0.0-preview.1.")
    configured = ElementTree.parse(repo / "build/Versions.props").findtext(".//AgentKnowledgeVersion")
    if version != configured:
        raise PipelineError(f"Workflow version '{version}' differs from AgentKnowledgeVersion '{configured}'.")

    tag = f"refs/tags/agent-docs/v{version}"
    peeled = tag + "^{}"
    values = {}
    for line in git(repo, "ls-remote", "origin", tag, peeled).stdout.splitlines():
        sha, ref = line.split("\t")
        values[ref] = require_sha(sha, "remote ref")
    existing = values.get(peeled, values.get(tag))
    if existing is not None and existing != approved_commit:
        raise PipelineError(f"Preview tag '{tag}' already points to {existing}.")

    state = "already-published" if existing else "dry-run"
    if publish and existing is None:
        git(repo, "push", "--porcelain", "origin", f"{approved_commit}:{tag}")
        state = "published"
    return {"commit": approved_commit, "tag": tag, "version": version, "outcome": state}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, default=Path.cwd())
    parser.add_argument("--approved-commit", required=True)
    parser.add_argument("--workflow-commit", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--publish", action="store_true")
    args = parser.parse_args()
    try:
        print(json.dumps(release_tag(args.repo.resolve(), args.approved_commit,
                                     args.workflow_commit, args.version, publish=args.publish), sort_keys=True))
    except (PipelineError, ValueError, OSError, ElementTree.ParseError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
