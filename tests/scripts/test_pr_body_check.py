from __future__ import annotations

import importlib.util
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("pr_body_check", ROOT / "scripts" / "pr_body_check.py")
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)

FILLED = """## Owner search

- Existing semantic owner, callers and typed contract: Sha256Digest in Application/Hashing, 3 callers
- searched: grep -rn "SHA256.HashData" src -> 86 hits, reuse Sha256Digest
- Disposition: `extend-owner`
- Affected authority and paths: src/Infrastructure

## Duplication

- New copies added: none
- Copies removed: 2 inline hashers, 1 remains
"""


class CheckBodyTests(unittest.TestCase):
    def test_filled_body_passes(self) -> None:
        self.assertEqual(MODULE.check_body(FILLED), [])

    def test_unicode_arrow_passes(self) -> None:
        self.assertEqual(MODULE.check_body(FILLED.replace("->", "→")), [])

    def test_empty_body_reports_every_field(self) -> None:
        self.assertEqual(len(MODULE.check_body("")), 5)

    def test_template_placeholders_fail(self) -> None:
        template = (ROOT / ".github" / "pull_request_template.md").read_text(encoding="utf-8")
        problems = MODULE.check_body(template)
        self.assertTrue(any("searched" in problem for problem in problems))
        self.assertTrue(any("Disposition" in problem for problem in problems))
        self.assertTrue(any("New copies added" in problem for problem in problems))

    def test_two_dispositions_fail(self) -> None:
        body = FILLED.replace("`extend-owner`", "`reuse` / `extend-owner`")
        self.assertTrue(any("Disposition" in problem for problem in MODULE.check_body(body)))

    def test_searched_line_needs_arrow_and_result(self) -> None:
        for line in ("- searched: grep foo", "- searched: grep foo ->", "- searched: <query> -> <result>"):
            with self.subTest(line=line):
                body = FILLED.replace(
                    '- searched: grep -rn "SHA256.HashData" src -> 86 hits, reuse Sha256Digest', line
                )
                self.assertTrue(any("searched" in problem for problem in MODULE.check_body(body)))

    def test_html_comment_does_not_count_as_a_field(self) -> None:
        body = FILLED.replace("- Copies removed: 2 inline hashers, 1 remains", "<!-- - Copies removed: none -->")
        self.assertTrue(any("Copies removed" in problem for problem in MODULE.check_body(body)))


class FormatTests(unittest.TestCase):
    def test_crlf_body_keeps_placeholder_detection(self) -> None:
        body = FILLED.replace("\n", "\r\n")
        self.assertEqual(MODULE.check_body(body), [])
        junk = body.replace("86 hits, reuse Sha256Digest", "<result>")
        self.assertTrue(any("searched" in problem for problem in MODULE.check_body(junk)))

    def test_one_sided_placeholder_fails(self) -> None:
        for line in ("- searched: <query> -> 86 hits", "- searched: grep foo -> <result>"):
            with self.subTest(line=line):
                body = FILLED.replace('- searched: grep -rn "SHA256.HashData" src -> 86 hits, reuse Sha256Digest', line)
                self.assertTrue(any("searched" in problem for problem in MODULE.check_body(body)))

    def test_bold_and_plain_field_names_pass(self) -> None:
        body = FILLED.replace("- Disposition:", "- **Disposition**:").replace("- New copies added:", "New copies added:")
        self.assertEqual(MODULE.check_body(body), [])

    def test_backticked_placeholder_fails(self) -> None:
        body = FILLED.replace("- New copies added: none", "- New copies added: `<none>`")
        self.assertTrue(any("New copies added" in problem for problem in MODULE.check_body(body)))

    def test_punctuation_only_values_fail(self) -> None:
        body = FILLED.replace("- New copies added: none", "- New copies added: -")
        self.assertTrue(any("New copies added" in problem for problem in MODULE.check_body(body)))


class PathTests(unittest.TestCase):
    def test_only_src_csharp_counts(self) -> None:
        self.assertTrue(MODULE.is_src_csharp("src/NvtFwCombiner.Domain/A.cs"))
        self.assertTrue(MODULE.is_src_csharp("src\\NvtFwCombiner.Domain\\A.CS"))
        self.assertFalse(MODULE.is_src_csharp("tests/NvtFwCombiner.Domain.Tests/A.cs"))
        self.assertFalse(MODULE.is_src_csharp("src/NvtFwCombiner.Desktop/App.axaml"))
        self.assertFalse(MODULE.is_src_csharp("docs/a.cs.md"))


class MainTests(unittest.TestCase):
    def run_main(self, *, event_name: str | None, body: str | None, paths: list[str]) -> int:
        with tempfile.TemporaryDirectory() as directory:
            event_path = Path(directory) / "event.json"
            event_path.write_text(
                json.dumps({"pull_request": {"body": body, "base": {"sha": "b"}, "head": {"sha": "h"}}}),
                encoding="utf-8",
            )
            environment = {"GITHUB_EVENT_PATH": str(event_path)}
            if event_name:
                environment["GITHUB_EVENT_NAME"] = event_name
            with patch.dict(os.environ, environment, clear=False), patch.object(
                MODULE, "changed_paths", return_value=paths
            ):
                if event_name is None:
                    os.environ.pop("GITHUB_EVENT_NAME", None)
                return MODULE.main()

    def test_non_pull_request_event_is_skipped(self) -> None:
        self.assertEqual(self.run_main(event_name="push", body="", paths=["src/A.cs"]), 0)
        self.assertEqual(self.run_main(event_name=None, body="", paths=["src/A.cs"]), 0)

    def test_docs_only_pull_request_is_skipped(self) -> None:
        self.assertEqual(self.run_main(event_name="pull_request", body="", paths=["docs/a.md", "tests/x.cs"]), 0)

    def test_src_change_with_empty_body_fails(self) -> None:
        self.assertEqual(self.run_main(event_name="pull_request", body="", paths=["src/A.cs"]), 1)

    def test_src_change_with_filled_body_passes(self) -> None:
        self.assertEqual(self.run_main(event_name="pull_request", body=FILLED, paths=["src/A.cs"]), 0)

    def test_unreadable_event_fails_with_a_message(self) -> None:
        with patch.dict(os.environ, {"GITHUB_EVENT_NAME": "pull_request", "GITHUB_EVENT_PATH": "no-such-event.json"}):
            self.assertEqual(MODULE.main(), 1)

    def test_changed_paths_reads_real_git_output(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", "-C", str(repo), "-c", "user.name=t", "-c", "user.email=t@example.invalid",
                     "-c", "commit.gpgsign=false", *args],
                    check=True, capture_output=True, text=True,
                ).stdout.strip()

            git("init", "-q")
            (repo / "a.txt").write_text("a", encoding="utf-8")
            git("add", "-A")
            git("commit", "-q", "-m", "base")
            base = git("rev-parse", "HEAD")
            (repo / "src dir").mkdir()
            (repo / "src dir" / "B.cs").write_text("b", encoding="utf-8")
            git("add", "-A")
            git("commit", "-q", "-m", "head")
            head = git("rev-parse", "HEAD")
            with patch.object(MODULE, "ROOT", repo):
                self.assertEqual(MODULE.changed_paths(base, head), ["src dir/B.cs"])

    def test_null_body_fails_instead_of_crashing(self) -> None:
        self.assertEqual(self.run_main(event_name="pull_request", body=None, paths=["src/A.cs"]), 1)


if __name__ == "__main__":
    unittest.main()
