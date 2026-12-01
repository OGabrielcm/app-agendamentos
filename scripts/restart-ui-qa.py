"""Restart only an owned local QA API after rebuilding; retain its PostgreSQL data."""
from pathlib import Path
import argparse,hashlib,json,os,secrets,signal,subprocess,time,urllib.request
from ui_qa_process import validate_api_process
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('manifest',type=Path)
parser.add_argument('--migrate',action='store_true')
parser.add_argument('--grant-manager',action='store_true')
args=parser.parse_args()
manifest=args.manifest.resolve()
if manifest.parent.parent!=ROOT/'work' or not manifest.parent.name.startswith('ui-qa'):
 parser.error('Use somente um manifesto QA local criado pelo projeto')
config=json.loads(manifest.read_text());url=config['apiUrl']
if not url.startswith('http://127.0.0.1:') or not config['container'].startswith('agendamentos-ui-qa-'):
 raise SystemExit('Manifesto não corresponde a QA isolado')
dll=ROOT/'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
pid=config['apiPid']
try:validate_api_process(pid,dll)
except ValueError:raise SystemExit('Processo não corresponde à API de QA; nenhuma alteração realizada')
password=dict(line.split('=',1) for line in (manifest.parent/'postgres.env').read_text().splitlines() if '=' in line)['POSTGRES_PASSWORD']
env=os.environ.copy();env.pop('PORT',None)
env.update({'ConnectionStrings__Default':f'Host=127.0.0.1;Port={config["pgPort"]};Database=agendamentos;Username=agendamentos;Password={password}',
 'Session__SecureCookie':'false','AgendaAi__Enabled':'false','AgendaAssistant__Enabled':'false','Companies__Enabled':'true','Agenda__TimeZoneId':'America/Fortaleza','Jwt__Key':secrets.token_hex(32),'Jwt__Issuer':'qa-local','Jwt__Audience':'qa-local',
 'Cors__AllowedOrigins__0':config['uiUrl'],'ASPNETCORE_URLS':url})
if args.migrate:
 result=subprocess.run(['dotnet',str(dll),'migrate'],cwd=ROOT,env=env,capture_output=True,text=True)
 if result.returncode:raise SystemExit('Migration QA falhou; API anterior preservada. Inspecione as migrations antes de repetir.')
if args.grant_manager:
 result=subprocess.run(['dotnet',str(dll),'grant-account-admin','--email',config['accounts']['staff']['email']],cwd=ROOT,env=env,capture_output=True,text=True)
 if result.returncode:raise SystemExit('Permissão de gestor QA não foi concedida; API anterior preservada.')
try:validate_api_process(pid,dll)
except ValueError:raise SystemExit('Processo não corresponde à API de QA; nenhuma alteração realizada')
os.kill(pid,signal.SIGTERM)
for _ in range(50):
 state=subprocess.run(['ps','-p',str(pid),'-o','stat='],capture_output=True,text=True).stdout.strip()
 if not state or state.startswith('Z'):break
 time.sleep(.1)
else:raise SystemExit('API anterior não encerrou; não foi forçado término')
with (manifest.parent/'api.log').open('a') as log:
 proc=subprocess.Popen(['dotnet',str(dll)],cwd=ROOT,env=env,stdout=log,stderr=subprocess.STDOUT,start_new_session=True)
config.update(apiPid=proc.pid,assemblySha256=hashlib.sha256(dll.read_bytes()).hexdigest())
manifest.write_text(json.dumps(config,indent=2));manifest.chmod(0o600)
for _ in range(100):
 try:
  with urllib.request.urlopen(url+'/health/ready',timeout=2) as response:
   if response.status==200:break
 except OSError:pass
 time.sleep(.2)
else:raise SystemExit('API não ficou saudável; consulte o log local')
print(json.dumps({'status':'running','apiUrl':url,'assemblySha256':config['assemblySha256']}))
