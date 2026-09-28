"""Export a consistent snapshot and validate its version in disposable PostgreSQL."""
from pathlib import Path
import datetime as dt
import json
import os
import secrets
import shutil
from ops_backup import export_snapshot, verify_restore


def main():
    os.umask(0o077)
    directory = Path(__file__).resolve().parents[1] / 'work/deploy'
    directory.mkdir(parents=True, exist_ok=True)
    docker = shutil.which('docker')
    ssh_config = directory / 'ssh-config'
    if not docker or not ssh_config.is_file():
        raise SystemExit('Docker e configuração SSH do projeto são necessários')
    config = {'mode': 'railway-ssh', 'docker': docker, 'sshConfig': str(ssh_config)}
    filename = dt.datetime.now(dt.timezone.utc).strftime('agendamentos-%Y%m%dT%H%M%SZ-') + secrets.token_hex(4) + '.tar'
    package = directory / filename
    record = export_snapshot(config, package)
    record.update(verify_restore(config, package, record['sha256']))
    record.update(status='APROVADO', productionModified=False)
    report = directory / 'backup-verification.json'
    report.write_text(json.dumps(record, indent=2))
    report.chmod(0o600)
    print(json.dumps({key: record[key] for key in ['status', 'file', 'sha256', 'tables', 'constraints', 'productionModified']}))


if __name__ == '__main__':
    main()
