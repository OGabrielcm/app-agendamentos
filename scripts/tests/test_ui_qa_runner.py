from pathlib import Path
import importlib.util
import json
import subprocess
import tempfile
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
module_path = Path(__file__).resolve().parents[1] / 'run-ui-qa-tests.py'
definition = importlib.util.spec_from_file_location('ui_qa_runner', module_path)
runner = importlib.util.module_from_spec(definition)
definition.loader.exec_module(runner)


class UiQaRunnerTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.frontend = self.root / 'frontend/e2e'
        self.frontend.mkdir(parents=True)
        self.output = self.root / 'evidence'
        self.output.mkdir()
        self.manifest = self.root / 'work/ui-qa/environment.json'
        self.manifest.parent.mkdir(parents=True)
        self.root_patch = patch.object(runner, 'ROOT', self.root)
        self.root_patch.start()
        self.addCleanup(self.root_patch.stop)
        self.addCleanup(self.temporary.cleanup)

    def specs(self, names):
        result = {}
        for name, count in names:
            file = self.frontend / name
            file.write_text('')
            result[file] = count
        return result

    def test_failure_is_preserved_without_repeating_or_losing_skips(self):
        specs = self.specs([('first.spec.ts', 1), ('second.spec.ts', 2)])
        invocations = []
        restarts = []

        def run(command, **options):
            if command[0] != 'npm':
                restarts.append(command)
                return subprocess.CompletedProcess(command, 0)
            invocations.append(command)
            stats = {'expected': 0, 'unexpected': 1, 'skipped': 0, 'flaky': 0} if len(invocations) == 1 else {'expected': 0, 'unexpected': 0, 'skipped': 2, 'flaky': 0}
            Path(options['env']['QA_RESULTS_FILE']).write_text(json.dumps({'stats': stats}))
            return subprocess.CompletedProcess(command, 1 if len(invocations) == 1 else 0)

        with patch.object(runner.subprocess, 'run', side_effect=run):
            code = runner.run_groups(self.manifest, specs, self.output)
        summary = json.loads((self.output / 'summary.json').read_text())
        self.assertEqual(1, code)
        self.assertEqual(2, len(invocations))
        self.assertNotEqual(invocations[0][4], invocations[1][4])
        self.assertEqual(2, len(restarts))
        self.assertEqual({'expected': 0, 'unexpected': 1, 'skipped': 2, 'flaky': 0}, summary['stats'])
        self.assertEqual([], summary['notRun'])
        self.assertEqual(2, len({group['results'] for group in summary['groups']}))

    def test_failed_owned_api_restart_leaves_remaining_files_unrun(self):
        specs = self.specs([('first.spec.ts', 1), ('second.spec.ts', 1), ('third.spec.ts', 1)])
        invocations = []
        restarts = []

        def run(command, **options):
            invocations.append(command)
            if command[0] != 'npm':
                restarts.append(command)
                return subprocess.CompletedProcess(command, 23 if len(restarts) == 2 else 0)
            Path(options['env']['QA_RESULTS_FILE']).write_text(json.dumps({'stats': {'expected': 1, 'unexpected': 0, 'skipped': 0, 'flaky': 0}}))
            return subprocess.CompletedProcess(command, 0)

        with patch.object(runner.subprocess, 'run', side_effect=run):
            code = runner.run_groups(self.manifest, specs, self.output)
        summary = json.loads((self.output / 'summary.json').read_text())
        self.assertEqual(23, code)
        self.assertEqual(1, len([command for command in invocations if command[0] == 'npm']))
        self.assertEqual(['frontend/e2e/second.spec.ts', 'frontend/e2e/third.spec.ts'], summary['notRun'])
        self.assertEqual(1, summary['stats']['expected'])

    def test_zero_test_result_cannot_validate_a_discovered_group(self):
        specs = self.specs([('first.spec.ts', 1)])

        def run(command, **options):
            if command[0] != 'npm':
                return subprocess.CompletedProcess(command, 0)
            Path(options['env']['QA_RESULTS_FILE']).write_text(json.dumps({'stats': dict.fromkeys(runner.COUNTERS, 0)}))
            return subprocess.CompletedProcess(command, 0)

        with patch.object(runner.subprocess, 'run', side_effect=run):
            self.assertEqual(1, runner.run_groups(self.manifest, specs, self.output))
        summary = json.loads((self.output / 'summary.json').read_text())
        self.assertEqual('ValueError', summary['groups'][0]['verificationError'])

    def test_discovery_and_manifest_reject_an_unowned_destination(self):
        report = {'config': {'rootDir': str(self.root / 'frontend/e2e-mocked')}, 'suites': []}
        with self.assertRaises(ValueError):
            runner.discover_specs(report)
        self.manifest.write_text(json.dumps({'apiUrl': 'https://example.test', 'uiUrl': 'http://127.0.0.1:12345'}))
        with patch.object(runner.subprocess, 'run') as process:
            with self.assertRaises(ValueError):
                runner.validate_manifest(self.manifest)
        process.assert_not_called()

    def test_discovery_cannot_enable_retries_or_drop_project_cases(self):
        files = self.specs([('first.spec.ts', 2)])
        report = {'config': {'rootDir': str(self.frontend), 'workers': 1, 'projects': [{'retries': 0}]}, 'suites': [{'specs': [{'file': 'first.spec.ts', 'tests': [{}, {}]}]}]}
        self.assertEqual(files, runner.discover_specs(report))
        report['config']['projects'][0]['retries'] = 1
        with self.assertRaises(ValueError):
            runner.discover_specs(report)


if __name__ == '__main__':
    unittest.main()
