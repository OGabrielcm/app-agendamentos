"""Verify actual EF schemas and corrupt snapshots using disposable PostgreSQL."""
from pathlib import Path
import json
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

CURRENT_V2_SEED_SQL = r"""
DO $$
DECLARE
    owner_id uuid := gen_random_uuid();
    customer_id uuid := gen_random_uuid();
    service_id uuid := gen_random_uuid();
    booking_id uuid := gen_random_uuid();
    duplicate_id uuid := gen_random_uuid();
    different_id uuid := gen_random_uuid();
BEGIN
    INSERT INTO "AspNetUsers" ("Id", "Nome", "EmailConfirmed", "PhoneNumberConfirmed",
        "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "AccessEnabled")
    VALUES (owner_id, 'Pessoa sintética de restauração', false, false, false, false, 0, false);
    INSERT INTO "ClientesContextuais" ("Id", "PersonalOwnerId", "RegisteredById", "Name", "Email", "Mobile")
    VALUES (customer_id, owner_id, owner_id, 'Cliente sintético', 'restore@example.invalid', '00000000000');
    INSERT INTO "ClientesContextuais" ("Id", "PersonalOwnerId", "RegisteredById", "Name", "Email", "Mobile")
    VALUES (duplicate_id, owner_id, owner_id, 'Contato pendente sintético', 'restore@example.invalid', '00000000001'),
        (different_id, owner_id, owner_id, 'Pessoa diferente sintética', 'restore@example.invalid', '00000000002');
    INSERT INTO "RevisoesClientesSemelhantes" ("Id", "PersonalOwnerId", "FirstCustomerId", "SecondCustomerId",
        "EmailMatches", "MobileMatches", "Status", "CreatedAtUtc", "InitialDetectedById", "DecidedAtUtc", "DecidedById")
    VALUES (gen_random_uuid(), owner_id, LEAST(customer_id, duplicate_id), GREATEST(customer_id, duplicate_id),
        true, false, 'Pending', '2030-01-01 00:00+00', owner_id, NULL, NULL),
        (gen_random_uuid(), owner_id, LEAST(customer_id, different_id), GREATEST(customer_id, different_id),
        true, false, 'Different', '2030-01-01 00:00+00', owner_id, '2030-01-01 01:00+00', owner_id);
    INSERT INTO "ServicosContextuais" ("Id", "PersonalOwnerId", "Name", "DurationMinutes", "Price")
    VALUES (service_id, owner_id, 'Serviço sintético', 30, 42.50);
    INSERT INTO "AgendamentosContextuais" ("Id", "PersonalOwnerId", "ProfessionalId", "CustomerId", "ServiceId",
        "ServiceName", "DurationMinutes", "Price", "Date", "StartTime", "EndTime", "StartsAtUtc", "EndsAtUtc",
        "Status", "CreatedAtUtc")
    VALUES (booking_id, owner_id, owner_id, customer_id, service_id, 'Serviço sintético', 30, 42.50,
        '2030-01-02', '10:00', '10:30', '2030-01-02 10:00+00', '2030-01-02 10:30+00', 'Agendado', '2030-01-01 00:00+00');
    INSERT INTO "BookingFinancialSnapshots" ("BookingId", "State", "OriginalServiceDate", "PriceCents",
        "PersonalOwnerId", "OriginalProfessionalId", "CapturedById", "CapturedAtUtc")
    VALUES (booking_id, 'Personal', '2030-01-02', 4250, owner_id, owner_id, owner_id, '2030-01-01 00:00+00');
    INSERT INTO "AuditEvents" ("Id", "ActorId", "Action", "ResourceId", "OccurredAt", "Reason")
    VALUES (gen_random_uuid(), owner_id, 'Particular.AtendimentoCriado', booking_id,
        '2030-01-01 00:00+00', 'Massa sintética do ensaio de restauração');
END $$;
"""


class BackupRestoreTests(unittest.TestCase):
    def test_legacy_coexistence_retirement_and_missing_protection(self):
        docker = shutil.which('docker')
        self.assertIsNotNone(docker, 'Docker is required for backup regression tests')
        name = 'agendamentos-ui-qa-backup-test-' + secrets.token_hex(5)
        config = {'mode': 'qa', 'docker': docker, 'container': name}

        def run(args, **kwargs):
            result = subprocess.run(args, capture_output=True, text=True, encoding='utf-8', timeout=180, **kwargs)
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
                migrations = {path.stem for path in
                              (ROOT / 'backend/Agendamentos.Api/Data/Migrations').glob('[0-9]*.cs')
                              if not path.stem.endswith('.Designer')}
                self.assertTrue(migrations, 'The current migration must come from the project')
                previous = '0'
                for phase, target, expected in [
                    ('legacy', '20260909023653_AddOperationsState', 2),
                    ('coexistence', '20260924224030_TrackBookingScheduleConcurrency', 5),
                    ('retired', '20260928152848_RetireLegacyPrototype', 3),
                    ('pilot', '20260928185229_AddCompanyPilotAccess', 3),
                    ('current-v2', max(migrations), 5),
                ]:
                    with self.subTest(phase=phase):
                        script = folder / (phase + '.sql')
                        run(['dotnet', 'ef', 'migrations', 'script', previous, target,
                             '--project', 'backend/Agendamentos.Api', '--configuration', 'Release',
                             '--no-build', '--output', str(script)], cwd=ROOT, env=env)
                        sql(script.read_text(encoding='utf-8-sig'))
                        previous = target
                        if phase == 'current-v2':
                            applied = json.loads(sql('SELECT json_agg("MigrationId") FROM "__EFMigrationsHistory";'))
                            self.assertEqual(migrations, set(applied))
                            sql(CURRENT_V2_SEED_SQL)
                        package = folder / (phase + '.tar')
                        record = export_snapshot(config, package)
                        verified = verify_restore(config, package, record['sha256'])
                        self.assertTrue(verified['verified'])
                        self.assertEqual(expected, verified['constraints'])
                        self.assertEqual(record['inventory'], verified['inventory'])
                        if phase == 'current-v2':
                            # Compare restored fingerprints of actual records, not just an empty schema.
                            record_counts = {
                                table: int(verified['inventory'][table].split(':', 1)[0])
                                for table in ('AspNetUsers', 'ClientesContextuais', 'ServicosContextuais',
                                              'AgendamentosContextuais', 'AuditEvents', 'RevisoesClientesSemelhantes',
                                              'BookingFinancialSnapshots')
                            }
                            for table, count in record_counts.items():
                                with self.subTest(table=table):
                                    self.assertEqual({'ClientesContextuais': 3, 'RevisoesClientesSemelhantes': 2}.get(table, 1), count, table)
                            for table in ('NotificationJobs', 'LocalInboxEntries', 'PropostasMudancaAtendimento',
                                          'ConvitesEmpresa', 'SolicitacoesSaidaVinculo'):
                                self.assertIn(table, verified['inventory'])
                            print(f"current-v2: migrations={len(applied)}; tables={verified['tables']}; "
                                  f"constraints={verified['constraints']}; syntheticRecords={sum(record_counts.values())}; "
                                  'restoredInventory=identical', flush=True)
                            with self.assertRaisesRegex(ValueError, 'Checksum do pacote diverge'):
                                verify_restore(config, package, '0' * 64)
                monetary_definition = sql('SELECT pg_get_constraintdef(oid) FROM pg_constraint '
                                          "WHERE conname = 'CK_BookingFinancialSnapshot_Money';").strip()
                sql('ALTER TABLE "BookingFinancialSnapshots" DROP CONSTRAINT "CK_BookingFinancialSnapshot_Money";')
                sql('ALTER TABLE "BookingFinancialSnapshots" ADD CONSTRAINT "CK_BookingFinancialSnapshot_Money" '
                    'UNIQUE ("BookingId");')
                package = folder / 'malformed-snapshot-protection.tar'
                record = export_snapshot(config, package)
                with self.assertRaisesRegex(ValueError, 'Constraints de termos monetários ou capturas financeiras ausentes'):
                    verify_restore(config, package, record['sha256'])
                sql('ALTER TABLE "BookingFinancialSnapshots" DROP CONSTRAINT "CK_BookingFinancialSnapshot_Money";')
                sql('ALTER TABLE "BookingFinancialSnapshots" ADD CONSTRAINT "CK_BookingFinancialSnapshot_Money" '
                    + monetary_definition + ';')
                sql('ALTER TABLE "SubscriptionPaidCycles" DROP CONSTRAINT excl_paid_cycle_company;')
                sql('ALTER TABLE "SubscriptionPaidCycles" ADD CONSTRAINT excl_paid_cycle_company '
                    'CHECK ("StartsAtUtc" < "EndsAtUtc");')
                package = folder / 'malformed-financial-protection.tar'
                record = export_snapshot(config, package)
                with self.assertRaisesRegex(ValueError, 'Constraints de ciclos financeiros ausentes'):
                    verify_restore(config, package, record['sha256'])
                sql('ALTER TABLE "SubscriptionPaidCycles" DROP CONSTRAINT excl_paid_cycle_company;')
                sql('ALTER TABLE "SubscriptionPaidCycles" ADD CONSTRAINT excl_paid_cycle_company '
                    'EXCLUDE USING gist ("CompanyId" WITH =, '
                    'tstzrange("StartsAtUtc", "EndsAtUtc", \'[)\') WITH &&) '
                    'WHERE ("CompanyId" IS NOT NULL);')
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
