"""Install exactly the reviewed Agent Docs tool package."""
import argparse
from pathlib import Path
import re
import tempfile
from urllib.request import urlretrieve
from urllib.parse import urlsplit

from pipeline import PipelineError, digest, process, require_sha

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--version", required=True)
parser.add_argument("--sha256", required=True)
parser.add_argument("--package-url", default="")
parser.add_argument("--tool-path", required=True, type=Path)
args = parser.parse_args()
if not re.fullmatch(r"[A-Za-z0-9.-]+", args.version):
    parser.error("Invalid NuGet version.")
require_sha(args.sha256, "tool package SHA-256", 64)
package = f"atomui.tools.agent.docs.{args.version.lower()}.nupkg"
url = args.package_url or f"https://api.nuget.org/v3-flatcontainer/atomui.tools.agent.docs/{args.version.lower()}/{package}"
destination = urlsplit(url)
if destination.scheme != "https" or destination.username or not destination.hostname:
    parser.error("The tool package URL must be HTTPS without embedded credentials.")
with tempfile.TemporaryDirectory(prefix="atomui-agent-tool-") as scratch:
    folder = Path(scratch)
    urlretrieve(url, folder / package)
    if digest(folder / package) != args.sha256:
        raise PipelineError("Agent Docs tool package digest mismatch.")
    config = folder / "NuGet.Config"
    config.write_text(f'<configuration><packageSources><clear/><add key="candidate" value="{folder}"/></packageSources></configuration>\n')
    result = process(["dotnet", "tool", "install", "AtomUI.Tools.Agent.Docs", "--version", args.version,
                      "--tool-path", args.tool_path, "--configfile", config])
    print(result.stdout, end="")
