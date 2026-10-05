from pathlib import Path
import argparse
import datetime
import json
import os
import re
import subprocess
import sys
import uuid
from urllib.parse import urlparse
from ui_qa_process import validate_api_process

ROOT = Path(__file__).resolve().parents[1]
COUNTERS = ('expected', 'unexpected', 'skipped', 'flaky')


def validate_manifest(manifest):
    manifest = manifest.resolve()
    if manifest.parent.parent != ROOT / 'work' or not manifest.parent.name.startswith('ui-qa'):
        raise ValueError('Use somente um manifesto QA local criado pelo projeto.')
    config = json.loads(manifest.read_text())
    for key in ('apiUrl', 'uiUrl'):
        address = urlparse(config[key])
        if address.scheme != 'http' or address.hostname != '127.0.0.1' or not address.port or address.username or address.password:
            raise ValueError('A execução aceita somente API e UI loopback de QA.')
    if not config['container'].startswith('agendamentos-ui-qa-') or config.get('agendaAiEnabled') is not False or config.get('status') != 'running':
        raise ValueError('Use somente o banco descartável de QA saudável com IA desligada.')
    validate_api_process(config['apiPid'], ROOT / 'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll')
    return manifest


def discover_specs(report):
    directory = Path(report['config']['rootDir']).resolve()
    if directory != ROOT / 'frontend/e2e':
        raise ValueError('A configuração deve selecionar somente frontend/e2e.')
    if report['config']['workers'] != 1 or any(project['retries'] != 0 for project in report['config']['projects']):
        raise ValueError('Use a configuração real com um worker e zero retries.')
    specs = {}

    def visit(suites):
        for suite in suites:
            for spec in suite.get('specs', []):
                file = (directory / spec['file']).resolve()
                if not file.is_relative_to(directory) or not file.is_file():
                    raise ValueError('A descoberta contém um arquivo fora da suíte real.')
                specs[file] = specs.get(file, 0) + len(spec['tests'])
            visit(suite.get('suites', []))

    visit(report['suites'])
    if not specs or not all(specs.values()):
        raise ValueError('Nenhum teste real foi descoberto.')
    return dict(sorted(specs.items()))


def run_groups(manifest, specs, output, config=None):
    environment = os.environ.copy()
    environment['QA_ENV_FILE'] = str(manifest)
    summary = {'manifest': str(manifest), 'groups': [], 'notRun': [], 'stats': dict.fromkeys(COUNTERS, 0)}
    first_failure = 0
    for index, (file, planned) in enumerate(specs.items()):
        name = file.relative_to(ROOT / 'frontend/e2e').as_posix()
        folder = output / f'{index + 1:02d}-{re.sub(r"[^a-zA-Z0-9_-]", "-", name)}'
        folder.mkdir()
        with (folder / 'restart.log').open('w') as log:
            restarted = subprocess.run([sys.executable, str(ROOT / 'scripts/restart-ui-qa.py'), str(manifest)], cwd=ROOT, env=environment, stdout=log, stderr=subprocess.STDOUT)
        if restarted.returncode:
            first_failure = first_failure or restarted.returncode
            summary['notRun'] = [str(path.relative_to(ROOT)) for path in list(specs)[index:]]
            summary['restartFailure'] = {'returnCode': restarted.returncode, 'log': str(folder / 'restart.log')}
            break
        print(f'Executando uma vez: {name} ({planned} testes)', flush=True)
        results = folder / 'playwright-results.json'
        group_environment = environment.copy()
        group_environment['QA_RESULTS_FILE'] = str(results)
        command = ['npm', 'run', 'test:e2e', '--', re.escape(file.as_posix()) + '$', '--output', str(folder / 'test-results')]
        if config:
            command += ['--config', str(config)]
        with (folder / 'playwright.log').open('w') as log:
            completed = subprocess.run(command, cwd=ROOT / 'frontend', env=group_environment, stdout=log, stderr=subprocess.STDOUT)
        group = {'file': str(file.relative_to(ROOT)), 'planned': planned, 'returnCode': completed.returncode, 'results': str(results), 'log': str(folder / 'playwright.log')}
        try:
            report = json.loads(results.read_text())
            stats = {key: report['stats'][key] for key in COUNTERS}
            if any(not isinstance(value, int) or value < 0 for value in stats.values()) or sum(stats.values()) != planned:
                raise ValueError('A contagem executada diverge da descoberta.')
            group['stats'] = stats
            for key in COUNTERS:
                summary['stats'][key] += stats[key]
            if stats['unexpected'] or stats['flaky'] or report.get('errors'):
                first_failure = first_failure or completed.returncode or 1
        except (OSError, KeyError, TypeError, ValueError) as error:
            group['verificationError'] = type(error).__name__
            first_failure = first_failure or completed.returncode or 1
        first_failure = first_failure or completed.returncode
        summary['groups'].append(group)
        print(f'Resultado: {name}, exit={completed.returncode}, contagens={group.get("stats", "não verificadas")}', flush=True)
    summary['exitCode'] = first_failure if first_failure >= 0 else 128 - first_failure
    (output / 'summary.json').write_text(json.dumps(summary, indent=2) + '\n')
    print(json.dumps({'exitCode': summary['exitCode'], 'stats': summary['stats'], 'notRun': summary['notRun'], 'summary': str(output / 'summary.json')}, ensure_ascii=False), flush=True)
    return summary['exitCode']


def main():
    parser = argparse.ArgumentParser(description='Execute cada arquivo E2E real uma vez, reiniciando somente a API QA entre arquivos.')
    parser.add_argument('--manifest', type=Path, default=Path(os.environ.get('QA_ENV_FILE', ROOT / 'work/ui-qa/environment.json')))
    parser.add_argument('--config', type=Path)
    parser.add_argument('specs', nargs='*')
    arguments = parser.parse_args()
    manifest = validate_manifest(arguments.manifest)
    config = arguments.config.resolve() if arguments.config else None
    output = ROOT / 'work/qa/ui-real-isolated' / (datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%SZ') + '-' + uuid.uuid4().hex[:8])
    output.mkdir(parents=True)
    environment = os.environ.copy()
    environment['QA_ENV_FILE'] = str(manifest)
    command = ['node', str(ROOT / 'frontend/node_modules/@playwright/test/cli.js'), 'test', '--list', '--reporter=json']
    if config:
        command += ['--config', str(config)]
    discovery = subprocess.run(command, cwd=ROOT / 'frontend', env=environment, capture_output=True, text=True)
    (output / 'discovery.log').write_text(discovery.stderr)
    (output / 'discovery.json').write_text(discovery.stdout)
    if discovery.returncode:
        print(f'A descoberta falhou; consulte {output / "discovery.log"}', file=sys.stderr)
        return discovery.returncode
    specs = discover_specs(json.loads(discovery.stdout))
    if arguments.specs:
        selected = {file: count for file, count in specs.items() if file.name in arguments.specs or file.relative_to(ROOT / 'frontend/e2e').as_posix() in arguments.specs}
        matched = {argument for argument in arguments.specs if any(file.name == argument or file.relative_to(ROOT / 'frontend/e2e').as_posix() == argument for file in selected)}
        if matched != set(arguments.specs):
            raise ValueError('Um arquivo solicitado não consta da descoberta real.')
        specs = selected
    return run_groups(manifest, specs, output, config)


if __name__ == '__main__':
    try:
        raise SystemExit(main())
    except (OSError, KeyError, TypeError, ValueError) as error:
        print(f'A execução QA não pôde continuar: {type(error).__name__}.', file=sys.stderr)
        raise SystemExit(1)
