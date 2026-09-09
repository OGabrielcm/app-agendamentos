"""Install this project's explicitly authorized macOS LaunchAgent, without an AI scheduler."""
from pathlib import Path
import argparse,json,os,plistlib,shutil,subprocess,sys
from ops_runner import atomic_json
ROOT=Path(__file__).resolve().parents[1]
LABEL='com.gabrielcartaxomerces.agenda.operations'
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--report-to-api',action='store_true')
args=parser.parse_args()
state=Path.home()/'Library/Application Support/AgendaOperations'
state.mkdir(parents=True,exist_ok=True,mode=0o700);state.chmod(0o700)
config={'sourceRoot':str(ROOT),'mode':'railway-ssh','stateDir':str(state),'sshConfig':str(ROOT/'work/deploy/ssh-config'),'docker':shutil.which('docker'),
 'frontendUrl':'https://app-agendamentos-alpha.vercel.app','healthUrl':'https://api-production-ef992.up.railway.app/health/ready',
 'retentionDays':7,'notify':True,'reportToApi':args.report_to_api}
if not config['docker'] or not Path(config['sshConfig']).is_file():raise SystemExit('Docker e configuração SSH do projeto são necessários')
config_path=state/'config.json'
if config_path.exists() and json.loads(config_path.read_text()).get('sourceRoot') != str(ROOT):raise SystemExit('Configuração pertence a outra origem; nada foi substituído')
plist=Path.home()/'Library/LaunchAgents'/f'{LABEL}.plist';plist.parent.mkdir(exist_ok=True)
if plist.exists():
 old=plistlib.loads(plist.read_bytes())
 if str(ROOT/'scripts/ops_runner.py') not in old.get('ProgramArguments',[]):raise SystemExit('Já existe outra configuração com este nome; nada foi substituído')
atomic_json(config_path,config)
content={'Label':LABEL,'ProgramArguments':[sys.executable,str(ROOT/'scripts/ops_runner.py'),'--config',str(config_path)],
 'StartInterval':900,'RunAtLoad':True,'WorkingDirectory':str(ROOT),'EnvironmentVariables':{'PATH':'/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin'},
 'StandardOutPath':str(state/'agent.log'),'StandardErrorPath':str(state/'agent-error.log')}
plist.write_bytes(plistlib.dumps(content));plist.chmod(0o600)
domain=f'gui/{os.getuid()}'
subprocess.run(['/bin/launchctl','bootout',domain+'/'+LABEL],capture_output=True)
subprocess.run(['/bin/launchctl','bootstrap',domain,str(plist)],check=True)
print(json.dumps({'label':LABEL,'intervalSeconds':900,'stateDir':str(state),'config':str(config_path),'newPaidServices':False}))
