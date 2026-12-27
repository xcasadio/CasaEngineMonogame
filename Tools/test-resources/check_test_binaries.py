"""Refuses to test binaries that are missing or older than their sources. Builds nothing.

usage: python -I check_test_binaries.py <test project .csproj> <configuration>

Each assembly of the test output folder is compared with the files of its own project: the Compile items MSBuild gives
(linked and removed files taken into account), the project file and the Directory.*.props/targets above it. The projects
are the test project and those it references, as its project.assets.json lists them. A deleted source file is not seen.
"""
import json
import os
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor


class Refusal(Exception):
    pass


def evaluate(project, configuration, properties=(), framework=None):
    command = ["dotnet", "msbuild", project, "-nologo", f"-p:Configuration={configuration}", "-getItem:Compile"]
    if framework:
        command.append(f"-p:TargetFramework={framework}")
    command.append("-getProperty:" + ",".join(("TargetFramework", "TargetFrameworks") + properties))
    result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode != 0:
        raise Refusal(f"MSBuild cannot read {project}:\n{result.stdout}{result.stderr}")
    return json.loads(result.stdout)


def inputs(project, evaluation):
    yield project
    yield from (item["FullPath"] for item in evaluation["Items"].get("Compile", []))
    folder = os.path.dirname(project)
    while True:
        for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"):
            yield os.path.join(folder, name)
        parent = os.path.dirname(folder)
        if parent == folder:
            return
        folder = parent


def check(assembly, project, evaluation):
    if not os.path.isfile(assembly):
        raise Refusal(f"missing binary: {assembly}")
    built = os.path.getmtime(assembly)
    for path in inputs(project, evaluation):
        if os.path.isfile(path) and os.path.getmtime(path) > built:
            raise Refusal(f"stale binary: {assembly}\n  older than: {path}")


def references(assets_file, test_project):
    """The referenced projects whose assembly goes to the test output folder, with the name of that assembly."""
    if not os.path.isfile(assets_file):
        raise Refusal(f"missing binaries: the project was never restored ({assets_file})")
    with open(assets_file, encoding="utf-8-sig") as stream:
        assets = json.load(stream)
    folder = os.path.dirname(test_project)
    found = {}
    for key, library in assets["libraries"].items():
        if library.get("type") != "project":
            continue
        for target in assets["targets"].values():
            entry = target.get(key, {})
            for path in entry.get("runtime", {}):
                if path.endswith(".dll"):
                    project = os.path.normpath(os.path.join(folder, library["msbuildProject"]))
                    found[project] = os.path.basename(path)
    return found


def main(test_project, configuration):
    test_project = os.path.abspath(test_project)
    properties = ("TargetPath", "ProjectAssetsFile")
    first = evaluate(test_project, configuration, properties)
    frameworks = [name for name in first["Properties"]["TargetFrameworks"].split(";") if name]
    evaluations = [evaluate(test_project, configuration, properties, name) for name in frameworks] or [first]
    for evaluation in evaluations:
        target = evaluation["Properties"]["TargetPath"]
        check(target, test_project, evaluation)
        referenced = references(evaluation["Properties"]["ProjectAssetsFile"], test_project)
        with ThreadPoolExecutor(max_workers=8) as pool:
            results = pool.map(lambda project: (project, evaluate(project, configuration)), referenced)
            for project, result in results:
                check(os.path.join(os.path.dirname(target), referenced[project]), project, result)


if __name__ == "__main__":
    try:
        main(sys.argv[1], sys.argv[2])
    except Refusal as refusal:
        print(refusal, file=sys.stderr)
        print(f'Nothing was run. Build first: dotnet build "{sys.argv[1]}" -c {sys.argv[2]}', file=sys.stderr)
        sys.exit(1)
