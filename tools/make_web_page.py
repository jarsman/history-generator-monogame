#!/usr/bin/env python3
"""Builds the browser version and puts the files of its page in one folder.

    dotnet workload install wasm-tools        (once)
    python3 tools/make_web_page.py OUT [--aot] [--viewer]
    python3 -m http.server --directory OUT    (then open http://localhost:8000)

--aot compiles the C# code ahead of time. The game then runs about three times
as fast, but the page is about twice as large and takes minutes to build.
--viewer opens the world viewer with its legends first, and not the idle game.
"""

import argparse
import hashlib
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FOLDERS = {"_monogame": "monogame", "_framework": "framework"}  # some hosts reserve names with a leading underscore

parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
parser.add_argument("out", type=Path, help="a folder that does not exist yet, or an empty one")
parser.add_argument("--aot", action="store_true")
parser.add_argument("--viewer", action="store_true")
args = parser.parse_args()
if args.out.exists() and any(args.out.iterdir()):
    parser.error(f"{args.out} is not empty")

# A build with --aot leaves libraries without their code behind, on which the next build without it would crash.
shutil.rmtree(ROOT / "src/App.Web/obj", ignore_errors=True)
with tempfile.TemporaryDirectory() as build:
    options = ["-p:WasmFingerprintAssets=false"]  # the same file names in every build, so an update replaces them
    if args.aot:
        options.append("-p:RunAOTCompilation=true")
    subprocess.run(["dotnet", "publish", ROOT / "src/App.Web", "-c", "Release", "-o", build, *options], check=True)
    site = Path(build, "wwwroot")
    shutil.copytree(site, args.out, dirs_exist_ok=True, ignore=shutil.ignore_patterns("*.br", "*.gz", "*.map"))

page = args.out / "index.html"
html = page.read_text(encoding="utf-8")
for old, new in FOLDERS.items():
    (args.out / old).rename(args.out / new)
    html = html.replace(f'"./{old}/"', f'"./{new}/"')
# dotnet.js lists the checksums of all other files, so its own checksum names the whole build.
checksum = hashlib.sha256((args.out / "framework/dotnet.js").read_bytes()).hexdigest()[:16]
no_build = '"./framework/", ""]'
assert no_build in html
html = html.replace(no_build, f'"./framework/", "{checksum}"]')
assert "const SIZE = 0;" in html
html = html.replace("const SIZE = 0;", f"const SIZE = {sum(f.stat().st_size for f in args.out.glob('framework/*.wasm'))};")
if args.viewer:
    for old, new in {
        '<html lang="en">': '<html lang="en" data-opens="viewer">',
        "<title>History Generator</title>": "<title>Legends Viewer</title>",
        'aria-label="History Generator"': 'aria-label="Legends Viewer"',
        "<strong>History Generator</strong>": "<strong>Legends Viewer</strong>",
        'content="An idle game in a fantasy world, for a phone or a computer. The world runs by itself on a pixel map, with wars, plagues and gods, and the player chooses which ending to push it toward. A world viewer shows the map and the history of any seed.':
            'content="Reads the whole history of a generated fantasy world: a page for every person, realm, town, war, relic and god, all linked to one another, with a timeline, family trees, search and a map.',
    }.items():
        assert old in html, old
        html = html.replace(old, new)
page.write_text(html, encoding="utf-8")
print(sum(f.stat().st_size for f in args.out.rglob("*") if f.is_file()) // 1024, "KB in", args.out)
