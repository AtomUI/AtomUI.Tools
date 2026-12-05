"""Local entry points shared by the Agent Docs build and publish actions."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shlex
import shutil
import subprocess
import tempfile
from urllib.parse import urlsplit

PRODUCT = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]*\Z")
HASH = re.compile(r"(?:[a-f0-9]{40}|[a-f0-9]{64})\Z")


class PipelineError(RuntimeError):
    pass


def process(argv, cwd=None, *, stdin=None, check=True):
    result = subprocess.run([str(a) for a in argv], cwd=cwd, input=stdin, text=True,
                            stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                            encoding="utf-8", errors="strict")
    if check and result.returncode:
        raise PipelineError(f"{argv[0]} failed ({result.returncode})\n{result.stdout}{result.stderr}".strip())
    return result


def git(root, *args, stdin=None, check=True):
    return process(["git", "-C", root, *args], stdin=stdin, check=check)


def read_json(path):
    return json.loads(path.read_bytes())


def digest(path):
    hasher = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            hasher.update(chunk)
    return hasher.hexdigest()


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def relative(value):
    if not isinstance(value, str) or not value or any(ord(c) < 32 or ord(c) == 127 for c in value):
        raise PipelineError(f"Invalid relative path {value!r}.")
    if value.startswith("/") or "\\" in value or ":" in value or any(p in ("", ".", "..", ".git") for p in value.split("/")):
        raise PipelineError(f"Unsafe relative path {value!r}.")
    return value


def product_id(name):
    if not isinstance(name, str) or not PRODUCT.fullmatch(name):
        raise PipelineError(f"Invalid product {name!r}.")
    return name


def require_sha(value, label, length=None):
    if not isinstance(value, str) or not HASH.fullmatch(value) or length and len(value) != length:
        raise PipelineError(f"Invalid {label}: {value!r}.")
    return value


def actual_head(source):
    if git(source, "status", "--porcelain").stdout:
        raise PipelineError(f"Dirty source checkout '{source}'.")
    return require_sha(git(source, "rev-parse", "HEAD").stdout.strip(), "source HEAD")


def configuration_arguments(command):
    tokens = shlex.split(command, posix=True)
    if tokens[:2] != ["dotnet", "build"]:
        raise PipelineError("build-command must be dotnet build with explicit argv; prepare extra steps in the calling job.")
    options = {"-c": "--configuration", "--configuration": "--configuration",
               "-f": "--target-framework", "--framework": "--target-framework"}
    found = {}
    restore_target = None
    remaining = iter(tokens[2:])
    for token in remaining:
        name, equals, value = token.partition("=")
        option = options.get(name)
        if option:
            if option in found:
                raise PipelineError(f"Repeated build selection '{name}'.")
            if not equals:
                value = next(remaining, "")
            if not PRODUCT.fullmatch(value):
                raise PipelineError(f"Invalid build selection '{name} {value}'.")
            found[option] = value
        elif not token.startswith("-") and token.lower().endswith((".sln", ".slnx", ".csproj")) and restore_target is None:
            restore_target = token
    found.setdefault("--configuration", "Debug")  # dotnet build default, when the caller explicitly supplies no -c.
    selection = [s for key, value in found.items() for s in (key, value)]
    return tokens, selection, restore_target


def selected_products(source, requested):
    config = read_json(source / "docs/agent/agent.config.json")
    declared = {}
    for entry in config["products"]:
        name = product_id(entry["id"])
        if name.casefold() in declared:
            raise PipelineError(f"Duplicate product '{name}'.")
        declared[name.casefold()] = entry
    names = [product_id(p.strip()).casefold() for p in requested.split(",")] if requested else list(declared)
    if len(set(names)) != len(names) or set(names) - set(declared):
        raise PipelineError(f"Unknown or repeated products in '{requested}'.")
    chosen = [declared[name] for name in names]
    if any(entry.get("visibility") != "public" for entry in chosen):
        raise PipelineError("Only public products can enter Agent Docs publication.")
    return config, sorted(chosen, key=lambda e: e["id"])


def product_options(products, version=None):
    options = [item for entry in products for item in ("--product", entry["id"])]
    return [*options, "--product-version", version] if version else options


def payload(work, products):
    names = [f"knowledge/{p.name}" for p in sorted((work / "knowledge").glob("*.knowledge.json"))]
    names.append("knowledge/extract-receipt.json")
    build = work / "token-build.json"
    if build.is_file():
        names.append("token-build.json")
    for product in products:
        for entry in ("token-values.json", "receipt.json"):
            relative_file = f"tokens/{product['id']}/{entry}"
            if (work / relative_file).is_file():
                names.append(relative_file)
    return sorted(names)


def assembly_versions(work, products):
    manifests = {m["assembly"]["name"].casefold(): m["assembly"]["version"]
                 for p in (work / "knowledge").glob("*.knowledge.json") for m in [read_json(p)]}
    versions = {}
    for p in products:
        try:
            values = {manifests[a.casefold()] for a in p["assemblies"]}
        except KeyError as exc:
            raise PipelineError(f"Missing extracted assembly for '{p['id']}': {exc}") from exc
        if len(values) != 1:
            raise PipelineError(f"'{p['id']}' has inconsistent assembly versions.")
        versions[p["id"]] = next(iter(values))
    return versions


def tool_run(tool, args, cwd=None):
    result = process([tool, *args], cwd)
    print(result.stderr, end="")
    return result.stdout


def prepare(source, work, out, tool, tool_version, tool_sha, workflow_sha, products="", version=None,
            build_command="dotnet build -c Release", restore=True):
    if out.exists():
        raise PipelineError(f"Artifact output '{out}' must be new.")
    source_head = actual_head(source)
    require_sha(tool_sha, "tool SHA-256", 64)
    require_sha(workflow_sha, "workflow SHA")
    config, chosen = selected_products(source, products)
    build, selection, target = configuration_arguments(build_command)
    work.mkdir(parents=True, exist_ok=True)
    if restore:
        tool_run(build[0], ["restore", *([target] if target else [])], source)
    tool_run(tool, ["extract", source, "--work-dir", work, *selection], source)
    extracted = read_json(work / "knowledge/extract-receipt.json")
    if extracted["sourceCommit"] != source_head or extracted["repository"] != config["repository"]:
        raise PipelineError("Extraction receipt does not describe this source.")
    versions = assembly_versions(work, chosen)
    if version and any(v != version for v in versions.values()):
        raise PipelineError(f"Expected product version '{version}', extracted {versions}.")
    selected_names = {a.casefold() for p in chosen for a in p["assemblies"]}
    stamps = [s for s in extracted["assemblies"] if s["name"].casefold() in selected_names]
    manifests = [read_json(work / "knowledge" / s["manifest"]) for s in stamps]
    needs = any(s["snapshotDeclared"] for s in stamps) or any(m.get("globalTokens") or m.get("standaloneControlTokens") or
            any(c.get("controlTokens") for c in m.get("components", [])) for m in manifests)
    if needs:
        args = ["--work-dir", work, "--source-commit", source_head, *product_options(chosen), *selection]
        tool_run(tool, ["tokens", "capture", source, *args, "--", *build], source)
        tool_run(tool, ["tokens", source, *args], source)
    else:
        tool_run(build[0], build[1:], source)
    if actual_head(source) != source_head:
        raise PipelineError("Product checkout changed during preparation.")

    report = {"schema": 1, "source": config["repository"], "sourceHead": source_head, "toolVersion": tool_version,
              "toolSha256": tool_sha, "workflowSha": workflow_sha, "versions": versions,
              "files": {name: digest(work / relative(name)) for name in payload(work, chosen)}}
    out.mkdir(parents=True)
    for name, sha in report["files"].items():
        dest = out / "work" / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(work / name, dest)
        if digest(dest) != sha:
            raise PipelineError(f"Prepared file changed during sealing: {name}")
    write_json(out / "handoff.json", report)
    return report


def handoff(source, directory, expected_version, expected_sha, expected_workflow):
    report = read_json(directory / "handoff.json")
    config, selected = selected_products(source, ",".join(report.get("versions", {})))
    if (report.get("schema") != 1 or report.get("sourceHead") != actual_head(source) or
            report.get("source") != config["repository"] or not report.get("versions") or
            report.get("toolVersion") != expected_version or report.get("toolSha256") != expected_sha or
            report.get("workflowSha") != expected_workflow):
        raise PipelineError("Source HEAD, repository, tool package or workflow identity differs from the handoff.")
    work = directory / "work"
    paths = set()
    for path in work.rglob("*"):
        if path.is_symlink():
            raise PipelineError(f"Symbolic link in prepared work: {path}")
        if path.is_file():
            paths.add(path.relative_to(work).as_posix())
    if paths != set(report["files"]) or paths != set(payload(work, selected)):
        raise PipelineError("Prepared file list differs from the handoff.")
    for name, sha in report["files"].items():
        if digest(work / relative(name)) != require_sha(sha, name, 64):
            raise PipelineError(f"Prepared file digest mismatch: '{name}'.")
    if assembly_versions(work, selected) != report["versions"]:
        raise PipelineError("Prepared assembly versions differ from the handoff.")
    build_path = work / "token-build.json"
    for entry in selected:
        stamp = work / "tokens" / entry["id"] / "receipt.json"
        if stamp.is_file():
            proof = read_json(stamp)
            if (proof.get("sourceCommit") != report["sourceHead"] or proof.get("product") != entry["id"] or
                not build_path.is_file() or proof.get("buildSha256") != digest(build_path)):
                raise PipelineError(f"Snapshot build evidence differs for '{entry['id']}'.")
    return report, selected, work


def patterns(paths):
    # In non-cone mode the Git ignore grammar treats these characters as patterns.
    return "".join("/" + re.sub(r"([!\[\]*? ])", r"\\\1", relative(p.rstrip("/"))) +
                   ("/" if p.endswith("/") else "") + "\n" for p in sorted(set(paths)))


def remote_url(value):
    remote = urlsplit(value)
    if remote.scheme in ("https", "file") and remote.username is None and not remote.query and not remote.fragment:
        return value
    if re.fullmatch(r"git@github\.com:[\w.-]+/[\w.-]+(?:\.git)?", value):
        return value
    raise PipelineError("Library remote must be an https, file or scoped GitHub SSH URL without credentials.")


def init_checkout(root, remote, ref, *, sparse):
    root.mkdir()
    git(root, "init", "-q")
    git(root, "remote", "add", "origin", remote_url(remote))
    if sparse:
        git(root, "config", "remote.origin.promisor", "true")
        git(root, "config", "remote.origin.partialclonefilter", "blob:none")
    filters = ["--filter=blob:none"] if sparse else []
    git(root, "fetch", "--no-tags", *filters, "origin", ref)
    return require_sha(git(root, "rev-parse", "FETCH_HEAD").stdout.strip(), "library base")


def git_paths(root, revision):
    return set(git(root, "ls-tree", "-r", "--name-only", "-z", revision).stdout.rstrip("\0").split("\0"))


def phase_one(root, base, products):
    tracked = git_paths(root, base)
    try:
        catalog = json.loads(git(root, "show", f"{base}:manifest.json").stdout)
        required = {"manifest.json"} | {f"{product_id(p['id'])}/manifest.json" for p in catalog["products"]}
    except (KeyError, ValueError, TypeError) as exc:
        raise PipelineError("Invalid library catalog at the pinned base.") from exc
    paths = required | ({"llms.txt"} & tracked)
    for path in tracked:
        pieces = path.split("/")
        if len(pieces) == 3 and pieces[0] in products and pieces[2] == "manifest.json":
            paths.add(relative(path))
    if paths - tracked:
        raise PipelineError(f"Missing library catalog paths: {sorted(paths - tracked)}.")
    git(root, "sparse-checkout", "set", "--no-cone", "--stdin", stdin=patterns(paths))
    return paths, tracked


def is_generated(path, targets, products):
    if path in ("llms.txt", "manifest.json"):
        return True
    head, _, tail = path.partition("/")
    if head in products and re.fullmatch(r"manifest\.json|llms(?:-[a-z]+)?\.txt", tail):
        return True
    for target in targets:
        if not path.startswith(target):
            continue
        suffix = path[len(target):]
        if suffix in ("manifest.json", "bundle.json") or suffix.startswith(("controls/", "services/", "guides/")):
            return True
        return bool(re.fullmatch(r"(?:llms[^/]*\.(?:txt|md)|(?:api|tokens)-[^/]+\.md)", suffix))
    return False


def changes(root):
    modified = git(root, "diff", "--name-only", "-z", "HEAD").stdout
    unknown = git(root, "ls-files", "--others", "--exclude-standard", "-z").stdout
    return set((modified + unknown).split("\0")) - {""}


def render(root, base, source, tool, work, report, selected, report_path, *, sparse, force):
    initial = set()
    if sparse:
        initial, tracked = phase_one(root, base, report["versions"])
    git(root, "checkout", "--detach", "-q", base)
    arguments = ["--work-dir", work, *product_options(selected)]
    plan = json.loads(process([tool, "plan", source, root, "--publish", *arguments]).stdout)
    targets = sorted(relative(p.rstrip("/")) + "/" for p in plan["writeDirectories"])
    expected = sorted(f"{p}/{v}/" for p, v in report["versions"].items())
    if targets != expected:
        raise PipelineError(f"Plan output directories differ from the handoff: {targets}.")
    if sparse:
        required = {relative(p) for key in ("readPaths", "publishReadPaths") for p in plan[key]}
        if required - tracked:
            raise PipelineError(f"Planned paths absent from {base}: {sorted(required - tracked)}.")
        entries = {"manifest.json", "llms.txt"}
        for product in selected:
            id = product["id"]
            entries.update(f"{id}/{file}" for file in ("manifest.json", "llms.txt"))
            entries.update(f"{id}/llms-{lang}.txt" for lang in product["languages"])
            entries.update(p for p in tracked if p.startswith(id + "/") and re.fullmatch(r"llms(?:-[a-z]+)?\.txt", p[len(id) + 1:]))
        git(root, "sparse-checkout", "set", "--no-cone", "--stdin", stdin=patterns(initial | required | entries | set(targets)))
        if any(not (root / p).is_file() or (root / p).is_symlink() for p in required):
            raise PipelineError("Sparse checkout did not materialize all planned inputs.")
    require_sha(plan["manifestFingerprint"], "library manifest fingerprint", 64)
    write_json(report_path, plan)
    if git(root, "rev-parse", "HEAD").stdout.strip() != base:
        raise PipelineError("Library HEAD moved while preparing the two checkout phases.")
    common = ["--source-commit", report["sourceHead"], *arguments, *(["--sparse"] if sparse else [])]
    tool_run(tool, ["generate", source, root, "--plan", report_path, *common,
             *(["--force", "--reuse-prepared"] if force else [])])
    tool_run(tool, ["verify", source, root, *common])
    changed = changes(root)
    outside = [p for p in changed if not is_generated(relative(p), targets, report["versions"])]
    if outside:
        raise PipelineError(f"Changes outside the publication scope: {sorted(outside)}.")
    output = {}
    for path in sorted(changed | {"manifest.json", "llms.txt"}):
        file = root / path
        output[path] = digest(file) if file.is_file() else None
    for product in report["versions"]:
        for file in (root / product).iterdir():
            name = file.relative_to(root).as_posix()
            if file.is_file() and is_generated(name, targets, report["versions"]):
                output[name] = digest(file)
    for target in targets:
        for file in (root / target).rglob("*"):
            name = file.relative_to(root).as_posix()
            if file.is_file() and is_generated(name, targets, report["versions"]):
                output[name] = digest(file)
    return plan, changed, dict(sorted(output.items()))


def branch_tip(root, ref):
    result = git(root, "ls-remote", "--refs", "origin", ref).stdout.strip().split("\t")
    if len(result) != 2 or result[1] != ref:
        raise PipelineError(f"Unable to look up remote '{ref}'.")
    return require_sha(result[0], "remote tip")


def retryable_push(result, ref):
    for line in result.stdout.splitlines():
        columns = line.split("\t")
        if len(columns) == 3 and columns[0] == "!" and columns[1].endswith(":" + ref):
            return columns[2].endswith("(non-fast-forward)") or columns[2].endswith("(fetch first)")
    return False


def publish(source, prepared, remote, output, tool, tool_version, tool_sha, workflow_sha, *,
            push=False, force=False, compare_full=False, before_push=None):
    report, selected, work = handoff(source, prepared, tool_version, tool_sha, workflow_sha)
    ref = "refs/heads/main"
    output.mkdir(parents=True, exist_ok=True)
    ledger = {"sourceHead": report["sourceHead"], "workSha256": digest(prepared / "handoff.json"),
              "toolSha256": tool_sha, "workflowSha": workflow_sha, "attempts": []}
    ledger_path = output / "publication.json"

    def record():
        write_json(ledger_path, ledger)

    with tempfile.TemporaryDirectory(prefix="atomui-m7-publish-") as name:
        scratch = Path(name)
        previous_base = None
        for attempt in range(4):
            handoff(source, prepared, tool_version, tool_sha, workflow_sha)
            if digest(prepared / "handoff.json") != ledger["workSha256"]:
                raise PipelineError("Prepared handoff changed between attempts.")
            root = scratch / f"sparse-{attempt}"
            base = init_checkout(root, remote, ref, sparse=True)
            if previous_base == base:
                raise PipelineError("Remote base did not advance after a non-fast-forward rejection.")
            entry = {"base": base, "attempt": attempt + 1}
            ledger["attempts"].append(entry)
            record()
            try:
                plan, changed, files = render(root, base, source, tool, work, report, selected,
                    output / f"plan-{attempt + 1}.json", sparse=True, force=force)
                entry.update({"fingerprint": plan["manifestFingerprint"], "files": files, "paths": sorted(changed)})
                if compare_full:
                    full = scratch / f"full-{attempt}"
                    if init_checkout(full, remote, base, sparse=False) != base:
                        raise PipelineError("Full checkout did not match the sparse checkout base.")
                    _, full_changed, full_files = render(full, base, source, tool, work, report, selected,
                        output / f"full-plan-{attempt + 1}.json", sparse=False, force=force)
                    if full_changed != changed or full_files != files or any(
                            sha is not None and (root / path).read_bytes() != (full / path).read_bytes()
                            for path, sha in files.items()):
                        raise PipelineError(f"Full and sparse publication differ at base {base}.")
                    entry["fullEqualsSparse"] = True
                if not push or not changed:
                    entry["outcome"] = "dry-run" if not push else "unchanged"
                    record()
                    return ledger
                git(root, "--literal-pathspecs", "add", "--pathspec-from-file=-", "--pathspec-file-nul",
                    stdin="\0".join(sorted(changed)) + "\0")
                staged = set(git(root, "diff", "--cached", "--name-only", "-z").stdout.split("\0")) - {""}
                if staged != changed:
                    raise PipelineError("Staged files differ from the verified publication.")
                versions = [f"{p} {v}" for p, v in report["versions"].items()]
                subject = versions[0] if len(versions) == 1 else f"{report['source']} {report['sourceHead'][:12]}"
                git(root, "-c", "user.name=Agent Docs Publisher", "-c", "user.email=agent-docs@users.noreply.github.com",
                    "commit", "-qm", subject + (" (rebuilt)" if force else ""), "-m", "\n".join(versions))
                commit = require_sha(git(root, "rev-parse", "HEAD").stdout.strip(), "candidate commit")
                if git(root, "rev-parse", "HEAD^").stdout.strip() != base:
                    raise PipelineError("Publication commit does not have the pinned base as its parent.")
                entry["commit"] = commit
                if before_push:
                    before_push(attempt, root, base)
                result = git(root, "push", "--porcelain", "origin", f"HEAD:{ref}", check=False)
                if result.returncode == 0 or branch_tip(root, ref) == commit:
                    entry["outcome"] = "published"
                    ledger["publishedCommit"] = commit
                    record()
                    return ledger
                if not retryable_push(result, ref) or branch_tip(root, ref) == base:
                    raise PipelineError(f"Library push failed: {result.stdout}{result.stderr}")
                entry["outcome"] = "non-fast-forward"
                previous_base = base
                record()
            except Exception as error:
                entry["outcome"] = "failed"
                entry["error"] = str(error)
                record()
                raise
    raise PipelineError("Library base changed too often: all three retries were used.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="mode", required=True)
    for name in ("prepare", "publish"):
        sub = commands.add_parser(name)
        sub.add_argument("--source", required=True, type=Path)
        sub.add_argument("--tool", required=True, type=Path)
        sub.add_argument("--tool-version", required=True)
        sub.add_argument("--tool-sha256", required=True)
        sub.add_argument("--workflow-sha", required=True)
        sub.add_argument("--out", required=True, type=Path)
        if name == "prepare":
            sub.add_argument("--work", required=True, type=Path)
            sub.add_argument("--products", default="")
            sub.add_argument("--version")
            sub.add_argument("--build-command", default="dotnet build -c Release")
            sub.add_argument("--skip-restore", action="store_true")
        else:
            sub.add_argument("--prepared", required=True, type=Path)
            sub.add_argument("--library-remote", required=True)
            sub.add_argument("--push", action="store_true")
            sub.add_argument("--force", action="store_true")
            sub.add_argument("--compare-full", action="store_true")
    args = parser.parse_args()
    source, tool, out = (path.resolve() for path in (args.source, args.tool, args.out))
    try:
        if args.mode == "prepare":
            result = prepare(source, args.work.resolve(), out, tool, args.tool_version, args.tool_sha256,
                             args.workflow_sha, args.products, args.version, args.build_command, not args.skip_restore)
        else:
            result = publish(source, args.prepared.resolve(), args.library_remote, out, tool, args.tool_version,
                             args.tool_sha256, args.workflow_sha, push=args.push, force=args.force,
                             compare_full=args.compare_full)
        print(json.dumps(result, ensure_ascii=False, sort_keys=True))
    except (PipelineError, ValueError, KeyError, OSError) as e:
        parser.exit(1, f"{e}\n")


if __name__ == "__main__":
    main()
