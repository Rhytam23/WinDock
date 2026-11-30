"""Checks the repository's documents and website for broken references. Run from anywhere:

    python tools/check_repo.py

It checks that:
  - every relative link in the Markdown files points to a file that exists,
  - every #anchor in a link points to a heading that exists in the target document,
  - every local file used by the website (site/index.html) exists,
  - the version in src/Program.cs has a heading in CHANGELOG.md.

Exit code 0 means no problems were found. Links to other web addresses are not checked.
"""
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SKIP_DIRS = {".git", "bin", "obj", "dist", "node_modules"}

LINK = re.compile(r"\]\(([^)\s]+)\)")
HTML_REF = re.compile(r"""(?:href|src)\s*=\s*["']([^"']+)["']""", re.IGNORECASE)
HEADING = re.compile(r"^#{1,6}\s+(.*?)\s*#*\s*$")
ASSEMBLY_VERSION = re.compile(r'AssemblyVersion\("(\d+)\.(\d+)\.(\d+)\.\d+"\)')

problems = []


def problem(where, what):
    problems.append("%s: %s" % (where, what))


def rel(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def is_external(target):
    return target.startswith(("http://", "https://", "mailto:", "data:", "tel:", "//"))


def slugify(heading):
    # GitHub's rule: lower case, drop punctuation (keep letters, digits, _ and -), spaces become hyphens.
    text = heading.replace("`", "").strip().lower()
    text = re.sub(r"[^\w\- ]", "", text)
    return text.replace(" ", "-")


_anchor_cache = {}


def anchors_of(path):
    if path not in _anchor_cache:
        found = set()
        in_code = False
        with open(path, encoding="utf-8") as f:
            for line in f:
                if line.lstrip().startswith("```"):
                    in_code = not in_code
                    continue
                if in_code:
                    continue
                m = HEADING.match(line.rstrip("\n"))
                if m:
                    found.add(slugify(m.group(1)))
        _anchor_cache[path] = found
    return _anchor_cache[path]


def markdown_files():
    for dirpath, dirnames, filenames in os.walk(ROOT):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for name in filenames:
            if name.endswith(".md"):
                yield os.path.join(dirpath, name)


def check_link(source, target):
    if is_external(target):
        return
    # GitHub's own pages (issues, releases) are written relative to the repository's web address.
    if target.startswith("../../"):
        return
    path_part, _, fragment = target.partition("#")
    path_part = path_part.split("?")[0]
    if path_part == "":
        dest = source
    else:
        dest = os.path.normpath(os.path.join(os.path.dirname(source), path_part))
        if not os.path.exists(dest):
            problem(rel(source), "link to missing file: " + target)
            return
    if fragment and dest.endswith(".md") and os.path.isfile(dest):
        if fragment.lower() not in anchors_of(dest):
            problem(rel(source), "link to missing heading: " + target)


def check_markdown():
    for path in markdown_files():
        in_code = False
        with open(path, encoding="utf-8") as f:
            for line in f:
                if line.lstrip().startswith("```"):
                    in_code = not in_code
                    continue
                if in_code:
                    continue
                for m in LINK.finditer(line):
                    check_link(path, m.group(1))


def check_website():
    index = os.path.join(ROOT, "site", "index.html")
    if not os.path.exists(index):
        problem("site/index.html", "missing")
        return
    with open(index, encoding="utf-8") as f:
        html = f.read()
    for ref in HTML_REF.findall(html):
        if is_external(ref) or ref.startswith("#"):
            continue
        local = ref.split("?")[0].split("#")[0]
        if local == "":
            continue
        if not os.path.exists(os.path.normpath(os.path.join(ROOT, "site", local))):
            problem("site/index.html", "missing local file: " + ref)


def check_version():
    program = os.path.join(ROOT, "src", "Program.cs")
    changelog = os.path.join(ROOT, "CHANGELOG.md")
    with open(program, encoding="utf-8") as f:
        m = ASSEMBLY_VERSION.search(f.read())
    if not m:
        problem("src/Program.cs", "AssemblyVersion not found")
        return
    version = "%s.%s.%s" % m.groups()
    with open(changelog, encoding="utf-8") as f:
        text = f.read()
    if not re.search(r"^## " + re.escape(version) + r"\b", text, re.MULTILINE):
        problem("CHANGELOG.md", "no heading for version " + version + " (from src/Program.cs)")


def main():
    check_markdown()
    check_website()
    check_version()
    if problems:
        for p in problems:
            print("PROBLEM " + p)
        print("%d problem(s) found." % len(problems))
        return 1
    print("No broken links, headings, website files or version headings found.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
