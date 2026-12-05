import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts/agent_docs"))
from pipeline import PipelineError
from release_tag import release_tag

SHA = "a" * 40
VERSION = "1.0.0-preview.1"
TAG = f"refs/tags/agent-docs/v{VERSION}"


class PreviewTagTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.repo = Path(folder.name)
        props = self.repo / "build" / "Versions.props"
        props.parent.mkdir()
        props.write_text(f"<Project><PropertyGroup><AgentKnowledgeVersion>{VERSION}</AgentKnowledgeVersion></PropertyGroup></Project>")

    def git_responses(self, remote="", publish=False):
        values = [subprocess.CompletedProcess([], 0, SHA + "\n"), subprocess.CompletedProcess([], 0, remote)]
        if publish:
            values.append(subprocess.CompletedProcess([], 0, ""))
        return patch("release_tag.git", side_effect=values)

    def test_dry_run_checks_only_exact_preview_ref(self):
        with self.git_responses() as git:
            self.assertEqual(release_tag(self.repo, SHA, SHA, VERSION),
                             {"commit": SHA, "version": VERSION, "tag": TAG, "outcome": "dry-run"})
            self.assertEqual(git.call_count, 2)
            git.assert_called_with(self.repo, "ls-remote", "origin", TAG, TAG + "^{}")

    def test_publish_sends_only_the_exact_ref(self):
        with self.git_responses(publish=True) as git:
            self.assertEqual(release_tag(self.repo, SHA, SHA, VERSION, publish=True)["outcome"], "published")
            git.assert_called_with(self.repo, "push", "--porcelain", "origin", f"{SHA}:{TAG}")

    def test_existing_same_commit_is_idempotent_even_if_annotated(self):
        for remote in (f"{SHA}\t{TAG}\n", f"{'b' * 40}\t{TAG}\n{SHA}\t{TAG}^{{}}\n"):
            with self.subTest(remote=remote), self.git_responses(remote) as git:
                self.assertEqual(release_tag(self.repo, SHA, SHA, VERSION, publish=True)["outcome"], "already-published")
                self.assertEqual(git.call_count, 2)

    def test_existing_conflicting_ref_stops_before_push(self):
        with self.git_responses(f"{'b' * 40}\t{TAG}\n") as git:
            with self.assertRaisesRegex(PipelineError, "already points to"):
                release_tag(self.repo, SHA, SHA, VERSION, publish=True)
            self.assertEqual(git.call_count, 2)

    def test_rejects_stable_version_mismatched_package_and_workflow_commit(self):
        for version, workflow, message in (
            ("1.0.0", SHA, "exact preview"),
            ("1.0.0-preview.2", SHA, "AgentKnowledgeVersion"),
            (VERSION, "b" * 40, "does not match"),
        ):
            with self.subTest(message=message), self.git_responses() as git:
                with self.assertRaisesRegex(PipelineError, message):
                    release_tag(self.repo, SHA, workflow, version, publish=True)
                self.assertEqual(git.call_count, 1)


if __name__ == "__main__":
    unittest.main()
