"""Refuses to test binaries that are missing or older than their sources. Builds nothing.

usage: python -I check_test_binaries.py <test project .csproj> <configuration>

Each assembly of the test output folder is compared with the files of its own project: the Compile items MSBuild gives
(linked and removed files taken into account), the project file and the Directory.Build.props, Directory.Build.targets
and Directory.Packages.props files MSBuild imports for it: the nearest one above it and those imported explicitly, never
one a nearer file shadows. The projects are the test project and those it references, as its project.assets.json lists
them. A deleted source file is not seen.
"""
import json
import os
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor


COMMON_FILES = ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props")


class Refusal(Exception):
    pass


def run_msbuild(project, arguments):
    command = ["dotnet", "msbuild", project, "-nologo", *arguments]
    result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode != 0:
        raise Refusal(f"MSBuild cannot read {project}:\n{result.stdout}{result.stderr}")
    return result.stdout


def common_files(project, configuration):
    """The Directory.* files MSBuild imports for this project, as its preprocessed form names them."""
    names = {name.lower() for name in COMMON_FILES}
    above = {}
    folder = os.path.dirname(project)
    while os.path.dirname(folder) != folder:
        for name in COMMON_FILES:
            path = os.path.join(folder, name)
            # The names are written inside XML comments, where MSBuild turns "--" into "__".
            above[os.path.normcase(path.replace("--", "__"))] = path
        folder = os.path.dirname(folder)
    with tempfile.TemporaryDirectory() as temporary:
        output = os.path.join(temporary, "preprocessed.xml")
        run_msbuild(project, [f"-p:Configuration={configuration}", f"-preprocess:{output}"])
        with open(output, encoding="utf-8-sig") as stream:
            lines = [line.strip() for line in stream]
    found = set()
    for line in lines:
        if os.path.basename(line).lower() in names and os.path.isabs(line):
            path = above.get(os.path.normcase(line), line)
            if not os.path.isfile(path):
                raise Refusal(f"cannot find a file MSBuild imports for {project}: {line}")
            found.add(path)
    return sorted(found)


def evaluate(project, configuration, properties=(), framework=None):
    arguments = [f"-p:Configuration={configuration}", "-getItem:Compile"]
    if framework:
        arguments.append(f"-p:TargetFramework={framework}")
    arguments.append("-getProperty:" + ",".join(("TargetFramework", "TargetFrameworks") + properties))
    evaluation = json.loads(run_msbuild(project, arguments))
    evaluation["CommonFiles"] = common_files(project, configuration)
    return evaluation


def inputs(project, evaluation):
    yield project
    yield from (item["FullPath"] for item in evaluation["Items"].get("Compile", []))
    yield from evaluation["CommonFiles"]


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
