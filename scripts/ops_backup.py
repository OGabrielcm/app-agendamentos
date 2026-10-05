"""Consistent PostgreSQL snapshot, private archive and isolated restoration proof."""
from pathlib import Path
import datetime as dt
import hashlib
import json
import os
import secrets
import subprocess
import tarfile
import tempfile
import time

INVENTORY_SQL = r"""
SELECT jsonb_object_agg(table_name, (xpath('/table/row/fingerprint/text()',
 query_to_xml(format($q$SELECT count(*)::text || ':' || COALESCE(md5(string_agg(row_to_json(t)::text, '' ORDER BY row_to_json(t)::text)), 'empty') AS fingerprint FROM %I.%I t$q$,
 table_schema, table_name), true, false, '')))[1]::text)
FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE';
"""
EXPORT_SCRIPT = r"""set -eu
umask 077
AGENDA_BACKUP_SCRATCH=$(mktemp -d)
export AGENDA_BACKUP_SCRATCH
trap 'rm -rf "$AGENDA_BACKUP_SCRATCH"' EXIT HUP INT TERM
psql -X -qAt -v ON_ERROR_STOP=1 -U agendamentos -d agendamentos <<'AGENDA_SQL'
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET TIME ZONE 'UTC';
\o |cat > "$AGENDA_BACKUP_SCRATCH/snapshot"
SELECT pg_export_snapshot();
\o |cat > "$AGENDA_BACKUP_SCRATCH/inventory.json"
__INVENTORY__
\o
\! pg_dump -w -U agendamentos -d agendamentos -Fc --snapshot="$(cat "$AGENDA_BACKUP_SCRATCH/snapshot")" -f "$AGENDA_BACKUP_SCRATCH/backup.dump" || touch "$AGENDA_BACKUP_SCRATCH/failed"
COMMIT;
AGENDA_SQL
test ! -f "$AGENDA_BACKUP_SCRATCH/failed"
test -s "$AGENDA_BACKUP_SCRATCH/backup.dump"
tar -C "$AGENDA_BACKUP_SCRATCH" -cf - backup.dump inventory.json
""".replace('__INVENTORY__', INVENTORY_SQL)

def run(args, *, input=None, timeout=120):
    result = subprocess.run(args, input=input, capture_output=True, timeout=timeout)
    if result.returncode:
        # Diagnostic detail is kept local by the caller; never print database contents or environment.
        raise RuntimeError(f'{Path(args[0]).name}: operação falhou ({result.returncode})')
    return result.stdout

def transport(config):
    if config.get('mode') == 'qa':
        container = config['container']
        if not container.startswith('agendamentos-ui-qa-'):
            raise ValueError('Container não pertence ao QA')
        return [config['docker'], 'exec', '-i', container, 'sh', '-s']
    if config.get('mode') != 'railway-ssh':
        raise ValueError('Modo de backup inválido')
    return ['/usr/bin/ssh', '-F', config['sshConfig'], '-T', '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=15', 'agendamentos-db', 'sh', '-s']

def export_snapshot(config, destination):
    destination = Path(destination)
    destination.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    partial = destination.with_suffix('.part')
    fd = os.open(partial, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    try:
        with os.fdopen(fd, 'wb') as output:
            result = subprocess.run(transport(config), input=EXPORT_SCRIPT.encode(), stdout=output, stderr=subprocess.PIPE, timeout=180)
        if result.returncode:
            raise RuntimeError('Exportação consistente falhou')
        with tarfile.open(partial) as archive:
            if {x.name for x in archive.getmembers()} != {'backup.dump', 'inventory.json'}:
                raise ValueError('Pacote inesperado')
            for member in archive.getmembers():
                if not member.isfile() or member.size > 1_073_741_824:
                    raise ValueError('Entrada de backup inválida')
            if archive.extractfile('backup.dump').read(5) != b'PGDMP':
                raise ValueError('Dump não reconhecido')
            inventory = json.load(archive.extractfile('inventory.json'))
            if not inventory or any(not isinstance(x, str) or ':' not in x for x in inventory.values()):
                raise ValueError('Inventário inválido')
        partial.replace(destination)
        return {'file': destination.name, 'createdAt': dt.datetime.now(dt.timezone.utc).isoformat(), 'sha256': sha256(destination), 'bytes': destination.stat().st_size, 'inventory': inventory, 'verified': False}
    finally:
        partial.unlink(missing_ok=True)

def sha256(path):
    digest = hashlib.sha256()
    with Path(path).open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(chunk)
    return digest.hexdigest()

def verify_booking_constraints(sql):
    migrations = set(json.loads(sql('SELECT COALESCE(json_agg("MigrationId"), \'[]\'::json) FROM "__EFMigrationsHistory";')))
    legacy = '20260908135612_PreventBookingOverlap'
    personal = '20260923224701_AddContextBookings'
    company = '20260923233804_AddCompanyBookings'
    retirement = '20260928152848_RetireLegacyPrototype'
    finance = '20261005181534_AddPlanRightsAndFinancialTermConditions'
    if legacy not in migrations or (retirement in migrations and not {personal, company}.issubset(migrations)):
        raise ValueError('Histórico de migrations de agendamento não reconhecido')
    expected = []
    if retirement not in migrations:
        expected.extend([('Agendamentos', 'excl_overlap_por_prestador'), ('Agendamentos', 'excl_overlap_global')])
    if personal in migrations:
        expected.extend([('AgendamentosContextuais', 'excl_v2_profissional'), ('AgendamentosContextuais', 'excl_v2_espaco')])
    if company in migrations:
        expected.append(('AgendamentosContextuais', 'excl_v2_cliente_empresa'))
    expected_finance = []
    if finance in migrations:
        expected_finance.extend([('SubscriptionPaidCycles', 'excl_paid_cycle_personal'),
                                 ('SubscriptionPaidCycles', 'excl_paid_cycle_company')])
    # Conferir também tabela, schema, tipo e validação evita aceitar apenas um nome coincidente.
    actual = {tuple(item) for item in json.loads(sql("""
        SELECT COALESCE(json_agg(json_build_array(t.relname, c.conname)), '[]'::json)
        FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        WHERE n.nspname = 'public' AND c.contype = 'x' AND c.convalidated;
        """))}
    if not set(expected).issubset(actual):
        raise ValueError('Constraints de agendamento ausentes para a versão do backup')
    if not set(expected_finance).issubset(actual):
        raise ValueError('Constraints de ciclos financeiros ausentes para a versão do backup')
    if '20261005220758_AddMonetaryTermsAndBookingFinancialSnapshots' in migrations:
        required_checks = {('FinancialTermsVersions', 'CK_FinancialTermsVersion_Monetary')}
        required_checks.update(('BookingFinancialSnapshots', 'CK_BookingFinancialSnapshot_' + suffix)
                               for suffix in ('Context', 'Price', 'Version', 'State', 'Money'))
        actual_checks = {tuple(item) for item in json.loads(sql("""
            SELECT COALESCE(json_agg(json_build_array(t.relname, c.conname)), '[]'::json)
            FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'public' AND c.contype = 'c' AND c.convalidated;
            """))}
        if not required_checks.issubset(actual_checks):
            raise ValueError('Constraints de termos monetários ou capturas financeiras ausentes')
    return len(expected) + len(expected_finance)

def verify_restore(config, package, expected_sha=None):
    package = Path(package)
    if expected_sha is not None and sha256(package) != expected_sha:
        raise ValueError('Checksum do pacote diverge')
    docker = config['docker']
    run([docker, 'info', '--format', '{{.ServerVersion}}'], timeout=15)
    name = 'agenda-ops-restore-' + secrets.token_hex(8)
    created = False
    start = time.monotonic()
    with tempfile.TemporaryDirectory(prefix='agenda-restore-') as temporary:
        folder = Path(temporary)
        with tarfile.open(package) as archive:
            members = archive.getmembers()
            if {x.name for x in members} != {'backup.dump', 'inventory.json'} or any(not x.isfile() or x.size > 1_073_741_824 for x in members):
                raise ValueError('Pacote inesperado')
            expected = json.load(archive.extractfile('inventory.json'))
            with (folder / 'backup.dump').open('wb') as out, archive.extractfile('backup.dump') as source:
                import shutil
                shutil.copyfileobj(source, out)
        env_file = folder / 'postgres.env'
        env_file.write_text('POSTGRES_USER=agendamentos\nPOSTGRES_DB=agendamentos\nPOSTGRES_PASSWORD=' + secrets.token_hex(32) + '\n')
        env_file.chmod(0o600)
        try:
            # TCP exclui o servidor temporário de inicialização, que atende só por socket.
            run([docker, 'run', '-d', '--name', name, '--label', 'agenda.ops.restore=true', '--env-file', str(env_file), '--health-cmd', 'pg_isready -h 127.0.0.1 -U agendamentos -d agendamentos', '--health-interval', '1s', 'postgres:18.6'])
            created = True
            for _ in range(60):
                if run([docker, 'inspect', name, '--format', '{{.State.Health.Status}}'], timeout=10).decode().strip() == 'healthy':
                    break
                time.sleep(.5)
            else:
                raise RuntimeError('Restore temporário não ficou saudável')
            with (folder / 'backup.dump').open('rb') as source:
                result = subprocess.run([docker, 'exec', '-i', name, 'pg_restore', '--exit-on-error', '--no-owner', '--no-privileges', '-U', 'agendamentos', '-d', 'agendamentos'], stdin=source, capture_output=True, timeout=180)
            if result.returncode:
                raise RuntimeError('Restauração falhou')
            inventory = json.loads(run([docker, 'exec', '-i', name, 'psql', '-X', '-qAt', '-v', 'ON_ERROR_STOP=1', '-U', 'agendamentos', '-d', 'agendamentos'], input=("SET TIME ZONE 'UTC';\n" + INVENTORY_SQL).encode()))
            if expected != inventory:
                raise ValueError('Inventário restaurado diverge do snapshot')
            def sql(statement):
                return run([docker, 'exec', '-i', name, 'psql', '-X', '-qAt', '-v', 'ON_ERROR_STOP=1', '-U', 'agendamentos', '-d', 'agendamentos'], input=statement.encode()).decode().strip()
            constraints = verify_booking_constraints(sql)
            return {'verified': True, 'verifiedAt': dt.datetime.now(dt.timezone.utc).isoformat(), 'tables': len(inventory), 'inventory': inventory, 'constraints': constraints, 'elapsedSeconds': round(time.monotonic() - start, 2), 'isolatedRestore': True}
        finally:
            if created:
                run([docker, 'rm', '-f', '-v', name], timeout=30)
