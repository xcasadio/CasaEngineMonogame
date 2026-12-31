"""Tests of check_test_binaries.py, on real MSBuild evaluations of small projects.

usage: python -I -B -m unittest discover -s Tools/test-resources -p "test_*.py"
"""
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_test_binaries as guard  # noqa: E402

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
</Project>
"""
IMPORTS_THE_ROOT = """<Project>
  <Import Project="..\\Directory.Build.props" />
</Project>
"""
EMPTY = "<Project />\n"
BUILT = 1_000_000_000


class CommonFilesTests(unittest.TestCase):
    """A project in sub/, with its own Directory.*.props under those of the root; Directory.Build.props imports the root's."""

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = os.path.realpath(folder.name)
        self.project = self.write("sub/Lib.csproj", PROJECT)
        self.write("sub/Code.cs", "class Code { }\n")
        self.write("Directory.Build.props", EMPTY)
        self.write("Directory.Build.targets", EMPTY)
        self.write("Directory.Packages.props", EMPTY)
        self.write("sub/Directory.Build.props", IMPORTS_THE_ROOT)
        self.write("sub/Directory.Build.targets", EMPTY)
        self.write("sub/Directory.Packages.props", EMPTY)
        self.assembly = self.write("Lib.dll", "")
        os.utime(self.assembly, (BUILT, BUILT))

    def write(self, relative, content):
        path = os.path.join(self.root, *relative.split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as stream:
            stream.write(content)
        os.utime(path, (BUILT - 100, BUILT - 100))
        return path

    def check_after_changing(self, relative):
        if relative:
            os.utime(os.path.join(self.root, *relative.split("/")), (BUILT + 100, BUILT + 100))
        guard.check(self.assembly, self.project, guard.evaluate(self.project, "Debug"))

    def test_an_assembly_newer_than_everything_is_accepted(self):
        self.check_after_changing(None)

    def test_common_files_msbuild_does_not_import_are_ignored(self):
        for relative in ("Directory.Packages.props", "Directory.Build.targets"):
            with self.subTest(relative):
                self.setUp()
                self.check_after_changing(relative)

    def test_sources_and_imported_common_files_are_refused(self):
        for relative in ("sub/Code.cs", "sub/Lib.csproj", "sub/Directory.Packages.props", "sub/Directory.Build.props",
                         "sub/Directory.Build.targets", "Directory.Build.props"):
            with self.subTest(relative):
                self.setUp()
                with self.assertRaisesRegex(guard.Refusal, "stale binary"):
                    self.check_after_changing(relative)

    def test_an_imported_file_under_a_folder_with_two_dashes_is_refused(self):
        project = self.write("a--b/Lib.csproj", PROJECT)
        self.write("a--b/Directory.Build.props", EMPTY)
        os.utime(os.path.join(self.root, "a--b", "Directory.Build.props"), (BUILT + 100, BUILT + 100))
        with self.assertRaisesRegex(guard.Refusal, "stale binary"):
            guard.check(self.assembly, project, guard.evaluate(project, "Debug"))


if __name__ == "__main__":
    unittest.main()
