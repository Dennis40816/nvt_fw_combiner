"""Self test for dup_ratchet.py on a throwaway git repository."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[2] / 'scripts' / 'dup_ratchet.py'
BODY = ''.join(f'        total += values[{i}] * weights[{i}] + offset;\n' for i in range(8))


def source(name, body=BODY):
    return f'using System;\nnamespace Demo;\n\nclass {name}\n{{\n    int {name}Sum(int[] values, int[] weights, int offset)\n    {{\n        var total = 0;\n{body}        return total;\n    }}\n}}\n'


class Ratchet(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name) / 'repo'
        self.baseline = Path(folder.name) / 'baselines.json'
        subprocess.run(['git', 'init', '-q', str(self.root)], check=True)
        self.write('src/First.cs', source('First'))
        self.write('src/Second.cs', source('Second'))
        self.commit()

    def write(self, path, text):
        target = self.root / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(text, encoding='utf-8')

    def commit(self):
        for args in (['add', '-A'], ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', '-c', 'commit.gpgsign=false', 'commit', '-q', '-m', 'x']):
            subprocess.run(['git', '-C', str(self.root), *args], check=True, capture_output=True)

    def run_tool(self, *extra):
        return subprocess.run([sys.executable, '-I', '-B', '-X', 'utf8', str(TOOL), '--repo', 'demo', '--root', str(self.root),
                               '--baseline', str(self.baseline), *extra], capture_output=True, text=True, encoding='utf-8')

    def tokens(self):
        return json.loads(self.baseline.read_text(encoding='utf-8'))['repos']['demo']['tokens']

    def test_a_new_copy_fails_and_is_named(self):
        self.assertEqual(0, self.run_tool('--update').returncode)
        before = self.tokens()
        self.assertGreater(before, 0)
        self.assertEqual(0, self.run_tool().returncode)
        self.write('src/Third.cs', source('Third'))  # untracked, not ignored: counted before commit
        result = self.run_tool()
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn('src/Third.cs', result.stdout)

    def test_update_never_raises_the_baseline(self):
        self.run_tool('--update')
        before = self.tokens()
        self.write('src/Third.cs', source('Third'))
        self.assertEqual(1, self.run_tool('--update').returncode)
        self.assertEqual(before, self.tokens())

    def test_update_lowers_the_baseline(self):
        self.run_tool('--update')
        (self.root / 'src/Second.cs').unlink()
        self.assertEqual(0, self.run_tool('--update').returncode)
        self.assertEqual(0, self.tokens())

    def test_generated_build_output_and_other_folders_are_not_counted(self):
        self.run_tool('--update')
        for path in ('src/obj/Copy.cs', 'src/bin/Copy.cs', 'src/Copy.g.cs', 'src/Copy.Designer.cs', 'tests/Copy.cs'):
            self.write(path, source('Third'))
        self.assertEqual(0, self.run_tool().returncode)

    def test_a_ref_ignores_the_working_tree(self):
        self.run_tool('--update')
        self.write('src/Third.cs', source('Third'))
        self.assertEqual(0, self.run_tool('--ref', 'HEAD').returncode)
        self.commit()
        self.assertEqual(1, self.run_tool('--ref', 'HEAD').returncode)

    def test_every_pasted_copy_in_one_file_is_counted(self):
        (self.root / 'src/Second.cs').unlink()
        totals = []
        for copies in (3, 4):
            self.write('src/First.cs', source('First', BODY * copies))
            self.baseline.unlink(missing_ok=True)
            self.assertEqual(0, self.run_tool('--update').returncode)
            totals.append(self.tokens())
        self.assertGreater(totals[1], totals[0], totals)

    def test_a_baseline_that_is_not_a_count_is_not_a_pass(self):
        self.run_tool('--update')
        good = self.baseline.read_text(encoding='utf-8')
        for bad in (float('nan'), float('inf'), -1, '5', None):
            data = json.loads(good)
            data['repos']['demo']['tokens'] = bad
            self.baseline.write_text(json.dumps(data), encoding='utf-8')
            self.assertEqual(2, self.run_tool().returncode, repr(bad))

    def test_cannot_compare_is_not_a_pass(self):
        self.assertEqual(2, self.run_tool().returncode)  # no baseline
        self.run_tool('--update')
        data = json.loads(self.baseline.read_text(encoding='utf-8'))
        data['config']['minimum_tokens'] = 500
        self.baseline.write_text(json.dumps(data), encoding='utf-8')
        self.assertEqual(2, self.run_tool().returncode)
        self.assertEqual(2, self.run_tool('--ref', 'no-such-ref').returncode)


if __name__ == '__main__':
    unittest.main()
