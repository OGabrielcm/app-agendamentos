from pathlib import Path
import os
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import ui_qa_process


class UiQaProcessTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.dotnet = self.root / 'dotnet'
        self.dotnet.touch()
        self.dll = self.root / 'backend/Agendamentos.Api.dll'
        self.process = self.root / 'proc/123'
        self.process.mkdir(parents=True)
        self.proc_patch = patch.object(ui_qa_process, 'PROC', self.process.parent)
        self.which_patch = patch.object(ui_qa_process.shutil, 'which', return_value=str(self.dotnet))
        self.proc_patch.start()
        self.which_patch.start()
        self.addCleanup(self.proc_patch.stop)
        self.addCleanup(self.which_patch.stop)
        self.addCleanup(self.temporary.cleanup)

    def process_data(self, executable, arguments):
        (self.process / 'exe').symlink_to(executable)
        (self.process / 'cmdline').write_bytes(b'\0'.join(os.fsencode(value) for value in arguments) + b'\0')

    def test_exact_owned_dotnet_process_is_accepted(self):
        self.process_data(self.dotnet, ['dotnet', str(self.dll)])
        ui_qa_process.validate_api_process(123, self.dll)

    def test_python_with_dll_label_is_rejected(self):
        self.process_data(Path(sys.executable), ['python', '/tmp/unrelated.py', '--label', str(self.dll)])
        with self.assertRaises(ValueError):
            ui_qa_process.validate_api_process(123, self.dll)

    def test_dotnet_with_extra_arguments_is_rejected(self):
        self.process_data(self.dotnet, ['dotnet', str(self.dll), 'migrate'])
        with self.assertRaises(ValueError):
            ui_qa_process.validate_api_process(123, self.dll)
        (self.process / 'cmdline').write_bytes(b'dotnet\0' + os.fsencode(self.dll) + b'\0\0')
        with self.assertRaises(ValueError):
            ui_qa_process.validate_api_process(123, self.dll)

    def test_fake_executable_with_dotnet_argv_is_rejected(self):
        self.process_data(Path(sys.executable), ['dotnet', str(self.dll)])
        with self.assertRaises(ValueError):
            ui_qa_process.validate_api_process(123, self.dll)

    def test_other_checkout_and_invalid_pid_are_rejected(self):
        self.process_data(self.dotnet, ['dotnet', str(self.root / 'other/Agendamentos.Api.dll')])
        for pid in (123, 0, True):
            with self.subTest(pid=pid), self.assertRaises(ValueError):
                ui_qa_process.validate_api_process(pid, self.dll)

    def test_portable_guard_requires_executable_and_exact_tokens(self):
        accepted = [subprocess.CompletedProcess([], 0, str(self.dotnet) + '\n'), subprocess.CompletedProcess([], 0, 'dotnet ' + str(self.dll) + '\n')]
        with patch.object(ui_qa_process, 'PROC', self.root / 'missing-proc'), patch.object(ui_qa_process.subprocess, 'run', side_effect=accepted):
            ui_qa_process.validate_api_process(123, self.dll)
        rejected = [subprocess.CompletedProcess([], 0, str(Path(sys.executable)) + '\n'), subprocess.CompletedProcess([], 0, 'python /tmp/unrelated.py --label ' + str(self.dll) + '\n')]
        with patch.object(ui_qa_process, 'PROC', self.root / 'missing-proc'), patch.object(ui_qa_process.subprocess, 'run', side_effect=rejected), self.assertRaises(ValueError):
            ui_qa_process.validate_api_process(123, self.dll)


if __name__ == '__main__':
    unittest.main()
