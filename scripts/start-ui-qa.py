"""Start isolated local QA services; preserve data/evidence until explicitly cleaned up."""
from pathlib import Path
import argparse,datetime,json,os,re,secrets,socket,subprocess,time,urllib.request,urllib.error
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--session',default='default')
parser.add_argument('--with-local-ai',action='store_true')
args=parser.parse_args()
if not re.fullmatch(r'[a-z0-9-]{1,40}',args.session):parser.error('Nome de sessão inválido')
STATE=ROOT/'work'/('ui-qa' if args.session=='default' else 'ui-qa-'+args.session);STATE.mkdir(parents=True,exist_ok=True)
MANIFEST=STATE/'environment.json'
def get(url):
 with urllib.request.urlopen(url,timeout=5) as r:return r.status
if MANIFEST.exists():
 old=json.loads(MANIFEST.read_text())
 try:
  if get(old['apiUrl']+'/health/ready')==200 and get(old['uiUrl'])==200:
   print(json.dumps({'status':'running','apiUrl':old['apiUrl'],'uiUrl':old['uiUrl'],'manifest':str(MANIFEST)}));raise SystemExit(0)
 except (OSError,urllib.error.URLError):pass
 raise SystemExit('QA anterior não está íntegro. Inspecione work/ui-qa/environment.json antes de substituir o ambiente.')
def run(args,env=None,input=None):
 out=subprocess.run(args,cwd=ROOT,env=env,input=input,text=True,capture_output=True,timeout=180)
 if out.returncode:raise RuntimeError('Falha ao preparar QA: '+args[0]+' '+args[1]+'. Saída não exibida para preservar credenciais.')
 return out.stdout.strip()
def port():
 with socket.socket() as s:s.bind(('127.0.0.1',0));return s.getsockname()[1]
def save():MANIFEST.write_text(json.dumps(config,indent=2));MANIFEST.chmod(0o600)
password=secrets.token_hex(24);jwt=secrets.token_hex(32)
pg=STATE/'postgres.env';pg.write_text(f'POSTGRES_DB=agendamentos\nPOSTGRES_USER=agendamentos\nPOSTGRES_PASSWORD={password}\n');pg.chmod(0o600)
container='agendamentos-ui-qa-'+secrets.token_hex(4)
config={'container':container,'createdAt':datetime.datetime.now(datetime.timezone.utc).isoformat(),'status':'preparing'};save()
run(['docker','run','-d','--name',container,'--env-file',str(pg),'-p','127.0.0.1::5432','--health-cmd','pg_isready -U agendamentos -d agendamentos','--health-interval','1s','--health-retries','60','postgres:18.6'])
for _ in range(90):
 if run(['docker','inspect',container,'--format','{{.State.Health.Status}}'])=='healthy':break
 time.sleep(.5)
else:raise RuntimeError('PostgreSQL QA não ficou saudável')
ports=json.loads(run(['docker','inspect',container,'--format','{{json .NetworkSettings.Ports}}']))
pgport=ports['5432/tcp'][0]['HostPort'];apiport=port();uiport=port()
apiurl=f'http://127.0.0.1:{apiport}';uiurl=f'http://127.0.0.1:{uiport}'
env=os.environ.copy();env.pop('PORT',None)
env.update({'ConnectionStrings__Default':f'Host=127.0.0.1;Port={pgport};Database=agendamentos;Username=agendamentos;Password={password}',
 'Session__SecureCookie':'false','Agenda__TimeZoneId':'America/Fortaleza','Jwt__Key':jwt,'Jwt__Issuer':'qa-local','Jwt__Audience':'qa-local','Cors__AllowedOrigins__0':uiurl,'ASPNETCORE_URLS':apiurl})
env['Assistant__Enabled']='true' if args.with_local_ai else 'false'
dll=ROOT/'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
run(['dotnet',str(dll),'migrate'],env)
accounts={'staff':{'email':'atendente-qa@example.test','password':'Qa!9'+secrets.token_hex(16),'name':'Atendente QA'},'provider':{'email':'prestador-qa@example.test','password':'Qa!9'+secrets.token_hex(16),'name':'Prestador QA'}}
run(['dotnet',str(dll),'provision-user','--email',accounts['staff']['email'],'--nome',accounts['staff']['name'],'--papel','Atendente'],env,accounts['staff']['password']+'\n')
run(['dotnet',str(dll),'grant-account-admin','--email',accounts['staff']['email']],env)
backend=subprocess.Popen(['dotnet',str(dll)],cwd=ROOT,env=env,stdout=(STATE/'api.log').open('w'),stderr=subprocess.STDOUT,start_new_session=True)
config.update({'apiUrl':apiurl,'uiUrl':uiurl,'apiPid':backend.pid,'accounts':accounts,'pgPort':pgport});save()
for _ in range(120):
 try:
  if get(apiurl+'/health/ready')==200:break
 except (OSError,urllib.error.URLError):pass
 time.sleep(.5)
else:raise RuntimeError('API QA não iniciou')
def api(path,body,token=None,method='POST'):
 headers={'Content-Type':'application/json'}
 if token:headers['Authorization']='Bearer '+token
 with urllib.request.urlopen(urllib.request.Request(apiurl+path,data=json.dumps(body).encode(),headers=headers,method=method),timeout=30) as res:return json.load(res)
token=api('/api/auth/login',{'email':accounts['staff']['email'],'senha':accounts['staff']['password']})['accessToken']
provider=api('/api/prestadores',{'nome':'Profissional QA'},token)
other=api('/api/prestadores',{'nome':'Outro profissional QA'},token)
run(['dotnet',str(dll),'provision-user','--email',accounts['provider']['email'],'--nome',accounts['provider']['name'],'--papel','Prestador','--prestador-id',provider['id']],env,accounts['provider']['password']+'\n')
service=api('/api/servicos',{'nome':'Atendimento de referência','duracaoMinutos':30,'requerPrestador':True},token)
date=(datetime.date.today()+datetime.timedelta(days=1)).isoformat();day=['Segunda','Terca','Quarta','Quinta','Sexta','Sabado','Domingo'][datetime.date.fromisoformat(date).weekday()]
api(f'/api/servicos/{service["id"]}/disponibilidades/{day}',{'horarioAbertura':'08:00','horarioFechamento':'18:00','ativo':True},token,'PUT')
for name,professional in [('Cliente reservado QA',provider),('Cliente de outro profissional',other)]:
 customer=api('/api/clientes',{'nome':name,'telefone':'000000000'},token)
 api('/api/agendamentos',{'clienteId':customer['id'],'servicoId':service['id'],'prestadorId':professional['id'],'data':date,'horaInicio':'09:00'},token)
frontenv=os.environ.copy();frontenv['VITE_API_BASE_URL']=apiurl
frontend=subprocess.Popen(['npm','run','dev','--','--port',str(uiport)],cwd=ROOT/'frontend',env=frontenv,stdout=(STATE/'frontend.log').open('w'),stderr=subprocess.STDOUT,start_new_session=True)
config.update({'uiPid':frontend.pid,'seedDate':date,'providerId':provider['id'],'otherProviderId':other['id'],'status':'running'});save()
for _ in range(120):
 try:
  if get(uiurl)==200:break
 except (OSError,urllib.error.URLError):pass
 time.sleep(.5)
else:raise RuntimeError('Frontend QA não iniciou')
print(json.dumps({'status':'running','apiUrl':apiurl,'uiUrl':uiurl,'container':container,'manifest':str(MANIFEST)}))
