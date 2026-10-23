"""Local operations agent: health every 15 min; daily snapshot/restore; no LLM calls."""
from pathlib import Path
import argparse
import datetime as dt
import fcntl
import json
import os
import ssl
import subprocess
import urllib.request
from ops_backup import export_snapshot, verify_restore

UTC = dt.timezone.utc

def atomic_json(path, value):
    path = Path(path)
    temporary = path.with_suffix('.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2))
    temporary.chmod(0o600)
    temporary.replace(path)

def notify(test=False, recovered=False):
    title = 'Agenda — teste de alerta' if test else 'Agenda — recuperado' if recovered else 'Agenda — atenção'
    message = 'Notificação de teste do monitor local.' if test else 'As verificações voltaram ao normal.' if recovered else 'Uma verificação falhou. Consulte o estado do monitor local.'
    result = subprocess.run(['/usr/bin/osascript', '-e', f'display notification "{message}" with title "{title}"'], capture_output=True, timeout=10)
    return result.returncode == 0

def probe(url):
    context = ssl.create_default_context(cafile='/etc/ssl/cert.pem') if Path('/etc/ssl/cert.pem').exists() else ssl.create_default_context()
    try:
        with urllib.request.urlopen(url, context=context, timeout=15) as response:
            return {'ok': response.status == 200, 'status': response.status}
    except Exception as error:
        return {'ok': False, 'error': type(error).__name__}

def report(config, kind, success, detail, *, bytes_count=None, tables=None, reference=None):
    if not config.get('reportToApi'):
        return
    payload = {'tipo': kind, 'sucesso': success, 'detalhe': detail, 'bytes': bytes_count, 'tabelas': tables, 'referenciaEm': reference}
    args = ['/usr/bin/ssh', '-F', config['sshConfig'], '-T', '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=15', 'agendamentos-api', 'dotnet /app/Agendamentos.Api.dll record-operation']
    result = subprocess.run(args, input=json.dumps(payload).encode(), capture_output=True, timeout=45)
    if result.returncode:
        raise RuntimeError('Registro remoto indisponível')

def prune(backups, directory, now, days):
    verified = [x for x in backups if x.get('verified')]
    newest = max(verified, key=lambda x: x['createdAt'])['file'] if verified else None
    retained = []
    for record in backups:
        path = directory / record['file']
        owned = path.name == record['file'] and path.resolve().parent == directory.resolve() and not path.is_symlink()
        old = now - dt.datetime.fromisoformat(record['createdAt']) > dt.timedelta(days=days)
        if owned and old and record.get('verified') and record['file'] != newest:
            path.unlink(missing_ok=True)
        else:
            retained.append(record)
    return retained

def execute(config, *, force_backup=False):
    now = dt.datetime.now(UTC)
    directory = Path(config['stateDir'])
    directory.mkdir(parents=True, exist_ok=True, mode=0o700)
    directory.chmod(0o700)
    state_path = directory / 'state.json'
    with (directory / 'runner.lock').open('a') as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            return {'status': 'already-running'}
        state = json.loads(state_path.read_text()) if state_path.exists() else {'backups': [], 'issues': []}
        previous = state.get('issues', [])
        issues = []
        checks = {name: probe(config[name]) for name in ['frontendUrl', 'healthUrl'] if config.get(name)}
        for name, result in checks.items():
            if not result['ok']:
                issues.append(name + ': indisponível')
        backup_directory = directory / 'backups'
        backup_directory.mkdir(exist_ok=True, mode=0o700)
        records = state.get('backups', [])
        latest = max(records, key=lambda x: x['createdAt']) if records else None
        due = latest is None or now - dt.datetime.fromisoformat(latest['createdAt']) >= dt.timedelta(hours=24)
        if force_backup or due:
            try:
                import secrets
                filename = now.strftime('agenda-%Y%m%dT%H%M%SZ-') + secrets.token_hex(4) + '.tar'
                latest = export_snapshot(config, backup_directory / filename)
                records.append(latest)
                state['backups'] = records
                atomic_json(state_path, state)
            except Exception as error:
                issues.append('backup: ' + type(error).__name__)
        if latest and not latest.get('verified'):
            try:
                latest.update(verify_restore(config, backup_directory / latest['file'], latest['sha256']))
                records = prune(records, backup_directory, now, config.get('retentionDays', 7))
            except Exception as error:
                issues.append('restauração: ' + type(error).__name__)
        if latest and latest.get('verified') and config.get('reportToApi') and not latest.get('reported'):
            try:
                report(config, 'backup', True, 'Snapshot restaurado e inventário conferido.', bytes_count=latest['bytes'], tables=latest['tables'], reference=latest['createdAt'])
                latest['reported'] = True
            except Exception:
                issues.append('registro do backup remoto: indisponível')
        valid = [x for x in records if x.get('verified')]
        last_verified = max(valid, key=lambda x: x['createdAt']) if valid else None
        if last_verified is None or now - dt.datetime.fromisoformat(last_verified['createdAt']) > dt.timedelta(hours=25):
            issues.append('backup: sem cópia recente verificada')
        try:
            report(config, 'monitor', not issues, 'Verificações concluídas.' if not issues else '; '.join(issues))
        except Exception:
            issues.append('registro remoto: indisponível')
        state.update(lastRunAt=now.isoformat(), checks=checks, issues=sorted(set(issues)), backups=records, lastVerifiedBackup=last_verified['file'] if last_verified else None,
                     scheduler='Mac, intervalo de 15 minutos; depende de computador ligado e conectado', paidAiCalls=0)
        if config.get('notify', True) and state['issues'] != previous and (state['issues'] or previous):
            try:
                state['notificationRequested'] = notify(recovered=not state['issues'])
            except Exception:
                state['notificationRequested'] = False
        atomic_json(state_path, state)
        return {'status': 'ok' if not issues else 'attention', 'lastRunAt': state['lastRunAt'], 'issues': state['issues'], 'lastVerifiedBackup': state['lastVerifiedBackup']}

if __name__ == '__main__':
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--config', required=True, type=Path)
    parser.add_argument('--force-backup', action='store_true')
    parser.add_argument('--test-alert', action='store_true')
    args = parser.parse_args()
    if args.test_alert:
        print(json.dumps({'notificationRequested': notify(test=True), 'userReceiptNotVerified': True}))
    else:
        result = execute(json.loads(args.config.read_text()), force_backup=args.force_backup)
        print(json.dumps(result, ensure_ascii=False))
        raise SystemExit(0 if result['status'] in ['ok', 'already-running'] else 1)
