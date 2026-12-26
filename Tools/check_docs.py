#!/usr/bin/env python3
"""Checks the layout of docs/ (see docs/decisions/, "documentation layout").

Usage: python -I Tools/check_docs.py [--strict] [--no-header] [--require-verification] [--root <dir>] [--only <file>...]

  --strict     exit 1 when at least one violation is found; implies --require-verification
  --no-header  skip the header block checks of the document folders (NO-HEADER and NO-VERIFICATION)
  --require-verification
               also report the documents whose header block has no "Verification" line
               (always on with --strict)
  --root       tree to check (default: the repository that holds this script)
  --only       must come last; limits the per-file checks to the listed files

Violations (one per line, sorted): KIND<TAB>file<TAB>detail
  NO-README   folder holding .md files without a README.md
  NOT-INDEXED .md file whose name is not cited by the README.md of its folder
  BROKEN-LINK relative Markdown link whose target does not exist
  MISSING-DOC docs/(engine|editor|architecture|tutorials)/*.md path cited outside docs/ that does not exist
  NO-HEADER   document without "Status:" and "Verified against:" in its first 12 lines
  NO-VERIFICATION
              document without "**Verification:**" in its first 12 lines (with --strict or --require-verification)

The document folders are docs/engine, docs/editor, docs/architecture and docs/tutorials
(ADR-0173, ADR-0389). Their README.md files carry no header block.

Broken links found in read-only files (existing audits, numbered ADRs) are printed
as INFO-LINK and never counted: those files cannot be edited. A link that leaves the
repository is printed as INFO-OUTSIDE and never counted: it cannot be checked from here.
Targets holding a placeholder (<...>) are skipped. INFO lines come out in sorted file order.

Hidden files and files ignored by git are not read, except .md files under docs/ for the
link check. git is needed only when the tree is a git work tree; .ignore, .rgignore and
.fdignore files are not applied (a warning is printed when one is seen).

Requires Python 3.12 or later (os.DirEntry.is_junction) and the standard library only.
"""
import sys

if sys.version_info < (3, 12):
    sys.exit("check_docs: Python 3.12 or later is required, found %d.%d" % sys.version_info[:2])

import os
import re
import stat
import subprocess

# Unicode White_Space, which ends a link target.
WS = "\t\n\x0b\x0c\r \x85\xa0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000"
# Surrogates stand for invalid UTF-8 bytes, which never belong to a link target.
LINK = re.compile(r"\]\(([^)" + WS + "\udc80-\udcff]+)")
DOCPATH = re.compile(r"docs/(?:engine|editor|architecture|tutorials)/[A-Za-z0-9_./-]+\.md")
SKIP_TARGET = re.compile(r"^(#|<|[?]|[a-zA-Z][a-zA-Z0-9+.-]*:)")
HIDDEN_ATTR = getattr(stat, "FILE_ATTRIBUTE_HIDDEN", 0)


def warn(message):
    print("check_docs: " + message, file=sys.stderr)


def bkey(s):
    return s.encode("utf-8", "surrogateescape")


def emit(line):
    sys.stdout.buffer.write(bkey(line) + b"\n")


def read(path):
    with open(path, "rb") as f:
        return f.read()


# --- file system, case-insensitive as on Windows ------------------------------
_listing = {}


def listing(directory):
    if directory not in _listing:
        try:
            _listing[directory] = {n.lower(): n for n in os.listdir(directory)}
        except OSError:
            _listing[directory] = {}
    return _listing[directory]


def lookup(path):
    """Real path for a root-relative path (case-insensitive, no Win32 trailing-dot trimming), or None."""
    current = "."
    for part in re.split(r"[/\\]", path):
        if part in ("", "."):
            continue
        if part == "..":
            if not os.path.isdir(current):
                return None
            current = os.path.join(current, "..")
            continue
        names = listing(current)
        name = names.get(part.lower()) or names.get(part.lower() + ".exe")
        if name is None:
            return None
        current = os.path.join(current, name)
    if path.endswith("/") and not os.path.isdir(current):
        return None
    return current


def exists(path):
    real = lookup(path)
    return real is not None and os.path.exists(real)


def isfile(path):
    real = lookup(path)
    return real is not None and os.path.isfile(real)


# --- walk, skipping hidden and ignored entries --------------------------------
def git_list(*args):
    out = subprocess.run(["git", "-c", "core.quotepath=false", "ls-files", "-z", *args],
                         capture_output=True, check=True).stdout
    return [p.decode("utf-8", "surrogateescape") for p in out.split(b"\0") if p]


def in_git_tree():
    d = os.getcwd()
    while True:
        if os.path.exists(os.path.join(d, ".git")):
            return True
        parent = os.path.dirname(d)
        if parent == d:
            return False
        d = parent


def ignore_sets():
    d = os.getcwd()
    while True:
        for name in (".ignore", ".rgignore", ".fdignore"):
            if os.path.isfile(os.path.join(d, name)):
                warn(f"{os.path.join(d, name)} is not applied")
        parent = os.path.dirname(d)
        if parent == d:
            break
        d = parent
    if not in_git_tree():
        return set(), set()
    ignored = git_list("-o", "-i", "--exclude-standard", "--directory")
    ignored += git_list("-c", "-i", "--exclude-standard")
    files = {p for p in ignored if not p.endswith("/")}
    dirs = {p[:-1] for p in ignored if p.endswith("/")}
    return files, dirs


def walk(top, ignored_files, ignored_dirs, skip_dirs=(), whitelist_md=False):
    """Yields root-relative paths of files. With whitelist_md, only .md files are yielded, even hidden
    or ignored ones; directories keep the hidden and ignore rules."""
    stack = [top]
    while stack:
        directory = stack.pop()
        prefix = "" if directory == "." else directory + "/"
        with os.scandir(directory) as entries:
            for entry in entries:
                rel = prefix + entry.name
                info = entry.stat(follow_symlinks=False)
                if entry.is_symlink() or entry.is_junction():
                    continue
                hidden = entry.name.startswith(".") or bool(getattr(info, "st_file_attributes", 0) & HIDDEN_ATTR)
                if entry.is_dir(follow_symlinks=False):
                    if hidden or rel in ignored_dirs or rel in skip_dirs:
                        if whitelist_md and rel in ignored_dirs:
                            warn(f"ignored folder under docs/ skipped: {rel}")
                        continue
                    if os.path.isfile(os.path.join(rel, ".ignore")):
                        warn(f"{rel}/.ignore is not applied")
                    stack.append(rel)
                elif whitelist_md:
                    if entry.name.endswith(".md"):
                        yield rel
                elif not hidden and rel not in ignored_files:
                    yield rel


def searchable(path, regex):
    """Matches in one file. A binary file is only searched in the 64 KiB blocks before its first NUL."""
    data = read(path)
    if data[:2] in (b"\xff\xfe", b"\xfe\xff"):
        data = data.decode("utf-16", "replace").encode("utf-8")
    elif data[:3] == b"\xef\xbb\xbf":
        data = data[3:]
    nul = data.find(b"\0")
    if nul >= 0:
        data = data[:data.rfind(b"\n", 0, nul // 65536 * 65536) + 1]
    text = data.decode("utf-8", "surrogateescape")
    found = [m.group(1) if regex.groups else m.group(0) for m in regex.finditer(text)]
    if nul >= 0 and found:
        warn(f"binary file with a match: {path}")
        found.append(f' WARNING: stopped searching binary file after match (found "\\0" byte around offset {nul})')
    return found


def is_read_only(path):
    return path.startswith("docs/audits/") or re.match(r"docs/decisions/[0-9]{4}-", path) is not None


def main(argv):
    strict = require_verification = False
    header = True
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    only = []
    args = list(argv)
    while args:
        a = args.pop(0)
        if a == "--strict":
            strict = require_verification = True
        elif a == "--no-header":
            header = False
        elif a == "--require-verification":
            require_verification = True
        elif a == "--root":
            if not args:
                print("--root needs a folder", file=sys.stderr)
                return 1
            root = args.pop(0)
        elif a == "--only":
            only, args = [o.replace("\\", "/") for o in args], []
        else:
            print(f"unknown argument: {a}", file=sys.stderr)
            return 2
    try:
        os.chdir(root)
    except OSError as error:
        print(error, file=sys.stderr)
        return 2
    if not os.path.isdir("docs"):
        print(f"no docs/ folder under {root}", file=sys.stderr)
        return 2

    def in_scope(f):
        return not only or f in only

    ignored_files, ignored_dirs = ignore_sets()
    out = []

    # every .md file (extension match is case-insensitive)
    files = sorted((f for f in walk("docs", ignored_files, ignored_dirs) if f.lower().endswith(".md")), key=bkey)

    # sizes
    emit("# sizes: folder, .md files, lines, bytes (direct children only)")
    folders = sorted({f.rsplit("/", 1)[0] for f in files}, key=bkey)
    for d in [word for folder in folders for word in folder.split()]:
        n = lines = size = 0
        if os.path.isdir(d):
            for name in os.listdir(d):
                p = d + "/" + name
                if name.startswith(".") or not name.endswith(".md") or not os.path.isfile(p):
                    continue
                data = read(p)
                n += 1
                lines += data.count(b"\n")
                size += len(data)
        emit(f"SIZE\t{d}\t{n}\t{lines}\t{size}")

    # README per folder and index coverage
    readmes = {}
    for f in files:
        d, b = f.rsplit("/", 1)
        if not isfile(d + "/README.md"):
            out.append(f"NO-README\t{d}\t")
            continue
        if b == "README.md" or not in_scope(f):
            continue
        if d not in readmes:
            readmes[d] = read(lookup(d + "/README.md"))
        if bkey(b) not in readmes[d]:
            out.append(f"NOT-INDEXED\t{f}\tnot cited by {d}/README.md")

    # relative links
    stack = {}  # never cleared between links: a link that resolves to the root keeps the previous first part
    links = []
    for f in sorted(walk("docs", ignored_files, ignored_dirs, whitelist_md=True), key=bkey):
        for target in searchable(f, LINK):
            if SKIP_TARGET.match(target) or "<" in target or ">" in target:
                continue
            raw = target
            target = re.sub(r"#.*$", "", target)
            target = re.sub(r":[0-9]+(-[0-9]+)?\Z", "", target)
            target = target.replace("%20", " ")
            if target == "":
                continue
            path = target[1:] if target.startswith("/") else f.rsplit("/", 1)[0] + "/" + target
            m = 0
            for part in path.split("/"):
                if part in ("", "."):
                    continue
                if part == "..":
                    if m > 0:
                        m -= 1
                        continue
                    m = -1
                    break
                m += 1
                stack[m] = part
            if m < 0:
                links.append((f, raw, "OUTSIDE"))
                continue
            resolved = stack.get(1, "")
            for k in range(2, m + 1):
                resolved += "/" + stack[k]
            links.append((f, raw, resolved))

    for f, raw, path in links:
        if not in_scope(f):
            continue
        if path == "OUTSIDE":
            emit(f"INFO-OUTSIDE\t{f}\t{raw}")
        elif path and exists(path):
            continue
        elif is_read_only(f):
            emit(f"INFO-LINK\t{f}\t{raw}")
        else:
            out.append(f"BROKEN-LINK\t{f}\t{raw}")

    # doc paths cited outside the documents
    if not only:
        excluded = {"CasaEngine.Tests/UI/MainMenuScreenTests.cs", "Tools/check_docs.py"}
        cited = set()
        for f in walk(".", ignored_files, ignored_dirs, skip_dirs={"docs", "MGUI", "NvgSharp"}):
            if f in excluded:
                continue
            try:
                for path in searchable(f, DOCPATH):
                    cited.add((f, path))
            except OSError as error:
                warn(str(error))
        for f, path in sorted(cited, key=lambda c: bkey(c[0] + ":" + c[1])):
            if not isfile(path):
                out.append(f"MISSING-DOC\t{f}\t{path}")

    # header block and verification line
    if header:
        kinds = ("docs/engine/", "docs/editor/", "docs/architecture/", "docs/tutorials/")
        for f in files:
            if not f.startswith(kinds) or f.rsplit("/", 1)[1] == "README.md" or not in_scope(f):
                continue
            top = b"\n".join(read(f).split(b"\n")[:12]).replace(b"\0", b"")
            status = top.find(b"Status:")
            if status < 0 or top.find(b"Verified against:", status + len(b"Status:")) < 0:
                out.append(f"NO-HEADER\t{f}\t")
            if require_verification and b"**Verification:**" not in top:
                out.append(f"NO-VERIFICATION\t{f}\t")

    violations = sorted(set(out), key=bkey)
    for line in violations:
        emit(line)
    emit(f"# violations: {len(violations)}")
    return 1 if strict and violations else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
