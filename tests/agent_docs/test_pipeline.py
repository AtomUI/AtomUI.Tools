import subprocess
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts/agent_docs"))
from pipeline import PipelineError, configuration_arguments, is_generated, patterns, relative, retryable_push


class PublicationRulesTests(unittest.TestCase):
    def test_keeps_ordinary_build_argv(self):
        build, selection, restore = configuration_arguments(
            'dotnet build "My Products.slnx" --configuration=Release -f net10.0 --verbosity minimal'
        )
        self.assertEqual(build, ["dotnet", "build", "My Products.slnx", "--configuration=Release",
                                 "-f", "net10.0", "--verbosity", "minimal"])
        self.assertEqual(selection, ["--configuration", "Release", "--target-framework", "net10.0"])
        self.assertEqual(restore, "My Products.slnx")

    def test_rejects_shell_wrapper_and_duplicate_configuration(self):
        for line in ("sh -c 'dotnet build'", "dotnet build -c Release --configuration Debug"):
            with self.subTest(line=line), self.assertRaises(PipelineError):
                configuration_arguments(line)

    def test_invalid_paths_are_not_accepted(self):
        for path in ("", "/manifest.json", "x/../manifest.json", "x/.git/config", "x\\file", "a\nb"):
            with self.subTest(path=path), self.assertRaises(PipelineError):
                relative(path)

    def test_sparse_rules_anchor_and_escape_paths(self):
        self.assertEqual(patterns({"Core/6.1.5/", "Core/a[b].md", "manifest.json"}),
                         "/Core/6.1.5/\n/Core/a\\[b\\].md\n/manifest.json\n")

    def test_only_scoped_generated_files_are_staged(self):
        targets = ["Core/6.1.5/"]
        self.assertTrue(is_generated("Core/6.1.5/controls/card/index-en.md", targets, {"Core"}))
        self.assertTrue(is_generated("Core/llms-en.txt", targets, {"Core"}))
        for path in ("Core/6.1.4/bundle.json", "Core/6.1.5/README.md", "Other/manifest.json", ".github/workflows/mirror.yml"):
            with self.subTest(path=path):
                self.assertFalse(is_generated(path, targets, {"Core"}))

    def test_retries_only_expected_non_fast_forward_failure(self):
        ref = "refs/heads/main"
        options = {"(fetch first)": True, "(non-fast-forward)": True,
                   "(pre-receive hook declined)": False, "(protected branch hook declined)": False}
        for reason, retry in options.items():
            with self.subTest(reason=reason):
                failure = subprocess.CompletedProcess([], 1, f"!\tHEAD:{ref}\t[rejected] {reason}\n")
                self.assertEqual(retryable_push(failure, ref), retry)


if __name__ == "__main__":
    unittest.main()
