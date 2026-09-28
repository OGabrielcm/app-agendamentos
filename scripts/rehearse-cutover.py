"""Rehearse the v1 retirement on a verified backup in disposable PostgreSQL."""
from pathlib import Path
import json
import os
import secrets
import subprocess
import sys
import tarfile
import tempfile
import time

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / 'scripts'))
from ops_backup import INVENTORY_SQL, sha256  # noqa: E402

state_path = Path.home() / 'Library/Application Support/AgendaOperations/state.json'
state = json.loads(state_path.read_text())
name = state['lastVerifiedBackup']
record = next(x for x in state['backups'] if x['file'] == name and x['verified'])
package = state_path.parent / 'backups' / name
assert package.is_file() and sha256(package) == record['sha256']
container = 'agenda-cutover-rehearsal-' + secrets.token_hex(4)
created = False

def run(args, *, input=None, env=None, timeout=180):
    result = subprocess.run(args, input=input, env=env, capture_output=True, timeout=timeout)
    if result.returncode:
        raise RuntimeError(f'{Path(args[0]).name} failed with exit {result.returncode}')
    return result.stdout

with tempfile.TemporaryDirectory(prefix='agenda-cutover-rehearsal-') as temporary:
    folder = Path(temporary)
    with tarfile.open(package) as archive:
        members = archive.getmembers()
        assert {x.name for x in members} == {'backup.dump', 'inventory.json'}
        assert all(x.isfile() and x.size <= 1_073_741_824 for x in members)
        expected = json.load(archive.extractfile('inventory.json'))
        with (folder / 'backup.dump').open('wb') as target:
            import shutil
            shutil.copyfileobj(archive.extractfile('backup.dump'), target)
    assert (folder / 'backup.dump').read_bytes()[:5] == b'PGDMP'
    password = secrets.token_hex(32)
    env_file = folder / 'postgres.env'
    env_file.write_text('POSTGRES_DB=agendamentos\nPOSTGRES_USER=agendamentos\nPOSTGRES_PASSWORD=' + password + '\n')
    env_file.chmod(0o600)
    try:
        # TCP exclui o servidor temporário de inicialização, que atende só por socket.
        run(['docker', 'run', '-d', '--name', container, '--label', 'agenda.cutover.rehearsal=true',
             '--env-file', str(env_file), '-p', '127.0.0.1::5432',
             '--health-cmd', 'pg_isready -h 127.0.0.1 -U agendamentos -d agendamentos',
             '--health-interval', '1s', 'postgres:18.6'])
        created = True
        for _ in range(60):
            if run(['docker', 'inspect', container, '--format', '{{.State.Health.Status}}']).decode().strip() == 'healthy':
                break
            time.sleep(.5)
        else:
            raise RuntimeError('Disposable database not healthy')
        with (folder / 'backup.dump').open('rb') as source:
            run(['docker', 'exec', '-i', container, 'pg_restore', '--exit-on-error', '--no-owner',
                 '--no-privileges', '-U', 'agendamentos', '-d', 'agendamentos'], input=source.read())
        def sql(statement):
            return run(['docker', 'exec', '-i', container, 'psql', '-X', '-qAt',
                        '-v', 'ON_ERROR_STOP=1', '-U', 'agendamentos', '-d', 'agendamentos'],
                       input=statement.encode()).decode().strip()
        def inventory():
            return json.loads(sql("SET TIME ZONE 'UTC';\n" + INVENTORY_SQL))
        before = inventory()
        assert before == expected
        retired_tables = {'Agendamentos', 'Clientes', 'Prestadores', 'Servicos', 'ServicoDisponibilidades'}
        preserved_tables = set(before) - retired_tables - {'__EFMigrationsHistory'}
        def quote_identifier(value):
            return '"' + value.replace('"', '""') + '"'
        def original_columns(table):
            literal = "'" + table.replace("'", "''") + "'"
            skip = "AND column_name NOT IN ('Papel','PrestadorId') " if table == 'AspNetUsers' else ''
            return sql("SELECT string_agg(quote_ident(column_name), ', ' ORDER BY ordinal_position) "
                       "FROM information_schema.columns WHERE table_schema='public' "
                       f"AND table_name={literal} {skip};")
        original_fields = {table: original_columns(table) for table in preserved_tables}
        def original_fingerprint(table):
            statement = ("SELECT count(*)::text || ':' || "
                         "COALESCE(md5(string_agg(row_to_json(t)::text, '' ORDER BY row_to_json(t)::text)), 'empty') "
                         f"FROM (SELECT {original_fields[table]} FROM public.{quote_identifier(table)}) t;")
            return sql(statement)
        original_values = {table: original_fingerprint(table) for table in preserved_tables}
        before_migrations = int(sql('SELECT count(*) FROM "__EFMigrationsHistory";'))
        port = json.loads(run(['docker', 'inspect', container, '--format', '{{json .NetworkSettings.Ports}}']))['5432/tcp'][0]['HostPort']
        app_env = os.environ.copy()
        app_env.pop('PORT', None)
        app_env.update({'ConnectionStrings__Default': f'Host=127.0.0.1;Port={port};Database=agendamentos;Username=agendamentos;Password={password}',
                        'Agenda__TimeZoneId': 'America/Fortaleza', 'Jwt__Key': secrets.token_hex(64),
                        'Jwt__Issuer': 'rehearsal-local', 'Jwt__Audience': 'rehearsal-local'})
        dll = root / 'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
        run(['dotnet', str(dll), 'migrate'], env=app_env)
        after = inventory()
        after_migrations = int(sql('SELECT count(*) FROM "__EFMigrationsHistory";'))
        changed = sorted(table for table in preserved_tables if original_fingerprint(table) != original_values[table])
        if changed:
            raise RuntimeError('Shared columns changed in tables: ' + ', '.join(changed))
        assert after_migrations > before_migrations
        run(['dotnet', str(dll), 'migrate'], env=app_env)
        assert after == inventory()
        assert after_migrations == int(sql('SELECT count(*) FROM "__EFMigrationsHistory";'))
        assert not retired_tables.intersection(after)
        result = {'status': 'passed', 'sourceBackupSha256': record['sha256'],
                  'sharedTablesPreserved': len(preserved_tables),
                  'retiredPrototypeTables': sorted(retired_tables),
                  'tablesBefore': len(before), 'tablesAfter': len(after),
                  'migrationsBefore': before_migrations,
                  'migrationsAfter': after_migrations,
                  'secondMigrationRunIdempotent': True,
                  'productionModified': False}
        out = root / 'work/cutover/migration-rehearsal.json'
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps(result, indent=2))
        print(json.dumps(result))
    finally:
        if created:
            run(['docker', 'rm', '-f', '-v', container], timeout=30)
