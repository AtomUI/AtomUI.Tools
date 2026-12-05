"""Pack, inspect and publish only an approved R1 NuGet candidate."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
from urllib.error import HTTPError
from urllib.request import urlopen
from xml.etree import ElementTree
from zipfile import ZipFile

from pipeline import PipelineError, digest, git, process, read_json, require_sha, write_json

PREFIX = "AtomUI.Tools.Agent."
PACKS = tuple(PREFIX + n for n in ("Annotations", "Knowledge", "Extraction", "Docs"))
R1 = tuple(PREFIX + n for n in ("Annotations", "Knowledge", "Docs"))
PREVIEW = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+-[0-9A-Za-z.-]+\Z")


def inspect_package(path):
    with ZipFile(path) as archive:
        names = archive.namelist()
        spec = [n for n in names if n.endswith(".nuspec")]
        if len(spec) != 1 or len(names) != len(set(names)):
            raise PipelineError(f"Malformed package {path.name}.")
        metadata = ElementTree.fromstring(archive.read(spec[0])).find("{*}metadata")
        package = metadata.findtext("{*}id")
        version = metadata.findtext("{*}version")
        deps = sorted({d.attrib["id"] for d in metadata.findall(".//{*}dependency")})
        if package in R1:
            readme = metadata.findtext("{*}readme")
            license_file = metadata.find("{*}license")
            if not readme or readme not in names or license_file is None or (
                    license_file.attrib.get("type") != "file" or license_file.text not in names):
                raise PipelineError(f"Public package '{package}' must contain its declared README and license file.")
        libraries = sorted(n for n in names if n.startswith("lib/") and n.endswith(".dll"))
        if any(n.lower().startswith(("analyzers/", "build/", "buildtransitive/")) for n in names):
            raise PipelineError(f"Unexpected product compiler assets in '{package}'.")
        tfm = "netstandard2.0" if package == PACKS[0] else "net10.0"
        if package != PACKS[-1] and libraries != [f"lib/{tfm}/{package}.dll"]:
            raise PipelineError(f"Unexpected library target for '{package}'.")
        if package == PACKS[-1]:
            tool = "tools/net10.0/any/"
            required = [tool + p + ".dll" for p in PACKS[1:]]
            required.append(tool + "DotnetToolSettings.xml")
            if any(p not in names for p in required) or b'Name="atomui-agent-docs"' not in archive.read(required[-1]):
                raise PipelineError("Agent Docs tool package is incomplete.")
        files = {n: hashlib.sha256(archive.read(n)).hexdigest() for n in names
                 if not n.endswith("/") and n not in (".signature.p7s", "[Content_Types].xml")}
    return {"id": package, "version": version, "file": path.name, "sha256": digest(path),
            "dependencies": deps, "contentsSha256": files}


def inventory(output):
    result = sorted((inspect_package(p) for p in output.glob("*.nupkg")), key=lambda p: p["id"])
    if set(p["id"] for p in result) != set(PACKS) or len(result) != len(PACKS) or len({p["version"] for p in result}) != 1:
        raise PipelineError("Unexpected package IDs or inconsistent candidate versions.")
    return result


def pack(repo, output):
    output.mkdir(parents=True, exist_ok=False)
    commit = require_sha(git(repo, "rev-parse", "HEAD").stdout.strip(), "candidate source commit")
    clean = not git(repo, "status", "--porcelain").stdout
    for name in PACKS:
        result = process(["dotnet", "pack", f"src/{name}/{name}.csproj", "-c", "Release", "--no-build", "--no-restore", "-o", output], repo)
        print(result.stdout, end="")
    packages = inventory(output)
    report = {"schema": 1, "commit": commit, "cleanSource": clean, "version": packages[0]["version"], "packages": packages}
    write_json(output / "candidate.json", report)
    return report


def load_candidate(output, approval=None):
    path = output / "candidate.json"
    report = read_json(path)
    if report.get("schema") != 1 or inventory(output) != report.get("packages"):
        raise PipelineError("Candidate packages differ from the checked manifest.")
    if approval:
        commit, version, sha = approval
        if report["commit"] != commit or report["version"] != version or not PREVIEW.fullmatch(version) or not report["cleanSource"] or digest(path) != sha:
            raise PipelineError("Candidate differs from the approved clean-source preview commit, version or manifest digest.")
    return report


def push(output, approval):
    report = load_candidate(output, approval)
    key = os.environ.get("NUGET_API_KEY")
    if not key:
        raise PipelineError("The approved publish job requires a scoped NuGet API key.")
    by_id = {p["id"]: p for p in report["packages"]}
    for name in R1:
        p = by_id[name]
        path = output / p["file"]
        url = f"https://api.nuget.org/v3-flatcontainer/{name.lower()}/{p['version'].lower()}/{p['file'].lower()}"
        try:
            response = urlopen(url, timeout=30)
        except HTTPError as e:
            if e.code != 404:
                raise
            e.close()
            uploaded = subprocess.run(["dotnet", "nuget", "push", str(path), "--source", "https://api.nuget.org/v3/index.json",
                                       "--api-key", key], capture_output=True, text=True)
            if uploaded.returncode:
                raise PipelineError(f"Push failed for {name}: " + (uploaded.stdout + uploaded.stderr).replace(key, "[redacted]"))
            print(name, "uploaded")
        else:
            with response, tempfile.TemporaryDirectory() as temp:
                existing = Path(temp) / path.name
                existing.write_bytes(response.read())
                online = inspect_package(existing)
                if online["id"] != name or online["version"] != p["version"] or online["contentsSha256"] != p["contentsSha256"]:
                    raise PipelineError(f"Remote {name} {p['version']} differs from the approved candidate.")
            print(name, "previously uploaded, content matches")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, default=Path.cwd())
    parser.add_argument("--packages", type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--publish", action="store_true")
    parser.add_argument("--approved-commit")
    parser.add_argument("--approved-version")
    parser.add_argument("--approved-manifest-sha256")
    args = parser.parse_args()
    try:
        if args.publish:
            if not all((args.approved_commit, args.approved_version, args.approved_manifest_sha256)):
                raise PipelineError("Publish requires an approved commit, version and candidate manifest SHA-256.")
            push(args.packages.resolve(), (args.approved_commit, args.approved_version, args.approved_manifest_sha256))
        else:
            output = args.packages.resolve()
            report = load_candidate(output) if args.validate else pack(args.repo.resolve(), output)
            print(json.dumps({"mode": "no-push", "candidate": report["version"], "commit": report["commit"],
                              "manifestSha256": digest(output / "candidate.json"), "publicPackages": R1}, indent=2))
    except (PipelineError, OSError, ValueError, KeyError) as e:
        parser.exit(1, f"{e}\n")


if __name__ == "__main__":
    main()
