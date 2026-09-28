"""Verify actual EF schemas and corrupt snapshots using disposable PostgreSQL."""
from pathlib import Path
import os
import secrets
import shutil
import subprocess
import sys
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'scripts'))
from ops_backup import export_snapshot, verify_restore  # noqa: E402


class BackupRestoreTests(unittest.TestCase):
    def test_legacy_coexistence_retirement_and_missing_protection(self):
        docker = shutil.which('docker')
        self.assertIsNotNone(docker, 'Docker is required for backup regression tests')
        name = 'agendamentos-ui-qa-backup-test-' + secrets.token_hex(5)
        config = {'mode': 'qa', 'docker': docker, 'container': name}

        def run(args, **kwargs):
            result = subprocess.run(args, capture_output=True, text=True, timeout=180, **kwargs)
            self.assertEqual(0, result.returncode, result.stderr)
            return result.stdout

        def sql(statement):
            return run([docker, 'exec', '-i', name, 'psql', '-X', '-qAt', '-v', 'ON_ERROR_STOP=1',
                        '-U', 'agendamentos', '-d', 'agendamentos'], input=statement)

        with tempfile.TemporaryDirectory(prefix='agenda-backup-test-') as temporary:
            folder = Path(temporary)
            env_file = folder / 'postgres.env'
            env_file.write_text('POSTGRES_USER=agendamentos\nPOSTGRES_DB=agendamentos\nPOSTGRES_PASSWORD=' + secrets.token_hex(32) + '\n')
            env_file.chmod(0o600)
            run([docker, 'run', '-d', '--name', name, '--env-file', str(env_file), 'postgres:18.6'])
            try:
                for _ in range(60):
                    ready = subprocess.run([docker, 'exec', name, 'pg_isready', '-h', '127.0.0.1', '-U', 'agendamentos', '-d', 'agendamentos'], capture_output=True)
                    if ready.returncode == 0:
                        break
                    time.sleep(.5)
                else:
                    self.fail('Disposable database did not start')
                env = os.environ.copy()
                env['ConnectionStrings__Default'] = 'Host=localhost;Database=design;Username=design'
                previous = '0'
                for phase, target, expected in [
                    ('legacy', '20260909023653_AddOperationsState', 2),
                    ('coexistence', '20260924224030_TrackBookingScheduleConcurrency', 5),
                    ('retired', '20260928152848_RetireLegacyPrototype', 3),
                    ('pilot', '20260928185229_AddCompanyPilotAccess', 3),
                ]:
                    with self.subTest(phase=phase):
                        script = folder / (phase + '.sql')
                        run(['dotnet', 'ef', 'migrations', 'script', previous, target,
                             '--project', 'backend/Agendamentos.Api', '--configuration', 'Release',
                             '--no-build', '--output', str(script)], cwd=ROOT, env=env)
                        sql(script.read_text())
                        previous = target
                        package = folder / (phase + '.tar')
                        record = export_snapshot(config, package)
                        verified = verify_restore(config, package, record['sha256'])
                        self.assertTrue(verified['verified'])
                        self.assertEqual(expected, verified['constraints'])
                        self.assertEqual(record['inventory'], verified['inventory'])
                # Even a byte-perfect snapshot must fail when a required protection is absent.
                sql('ALTER TABLE "AgendamentosContextuais" DROP CONSTRAINT excl_v2_profissional;')
                package = folder / 'missing-protection.tar'
                record = export_snapshot(config, package)
                with self.assertRaisesRegex(ValueError, 'Constraints de agendamento ausentes'):
                    verify_restore(config, package, record['sha256'])
            finally:
                run([docker, 'rm', '-f', '-v', name])


if __name__ == '__main__':
    unittest.main()
