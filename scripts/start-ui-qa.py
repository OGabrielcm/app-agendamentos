"""Start isolated local QA services; preserve data/evidence until explicitly cleaned up."""
from pathlib import Path
import argparse,datetime,json,os,re,secrets,socket,subprocess,time,urllib.request,urllib.error
from zoneinfo import ZoneInfo
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--session',default='default')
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
config={'container':container,'createdAt':datetime.datetime.now(datetime.timezone.utc).isoformat(),'status':'preparing','agendaAiEnabled':False,'agendaAssistantEnabled':False};save()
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
 'Session__SecureCookie':'false','Agenda__TimeZoneId':'America/Fortaleza','AgendaAi__Enabled':'false','AgendaAssistant__Enabled':'false','Companies__Enabled':'true','Jwt__Key':jwt,'Jwt__Issuer':'qa-local','Jwt__Audience':'qa-local','Cors__AllowedOrigins__0':uiurl,'ASPNETCORE_URLS':apiurl})
dll=ROOT/'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
run(['dotnet',str(dll),'migrate'],env)
accounts={'staff':{'email':'gestor-qa@example.test','password':'Qa!9'+secrets.token_hex(16),'name':'Gestor QA'},'provider':{'email':'profissional-qa@example.test','password':'Qa!9'+secrets.token_hex(16),'name':'Profissional QA'}}
run(['dotnet',str(dll),'provision-user','--email',accounts['staff']['email'],'--nome',accounts['staff']['name']],env,accounts['staff']['password']+'\n')
run(['dotnet',str(dll),'provision-user','--email',accounts['provider']['email'],'--nome',accounts['provider']['name']],env,accounts['provider']['password']+'\n')
run(['dotnet',str(dll),'grant-account-admin','--email',accounts['staff']['email']],env)
backend=subprocess.Popen(['dotnet',str(dll)],cwd=ROOT,env=env,stdout=(STATE/'api.log').open('w'),stderr=subprocess.STDOUT,start_new_session=True)
config.update({'apiUrl':apiurl,'uiUrl':uiurl,'apiPid':backend.pid,'accounts':accounts,'pgPort':pgport});save()
for _ in range(120):
 try:
  if get(apiurl+'/health/ready')==200:break
 except (OSError,urllib.error.URLError):pass
 time.sleep(.5)
else:raise RuntimeError('API QA não iniciou')
def api(path,body=None,token=None,method='POST'):
 headers={'Content-Type':'application/json'}
 if token:headers['Authorization']='Bearer '+token
 data=json.dumps(body).encode() if body is not None else None
 with urllib.request.urlopen(urllib.request.Request(apiurl+path,data=data,headers=headers,method=method),timeout=30) as res:return json.load(res)
token=api('/api/auth/login',{'email':accounts['staff']['email'],'senha':accounts['staff']['password']})['accessToken']
professionalLogin=api('/api/auth/login',{'email':accounts['provider']['email'],'senha':accounts['provider']['password']})
professionalToken=professionalLogin['accessToken'];professionalId=professionalLogin['usuario']['id']
date=(datetime.datetime.now(ZoneInfo('America/Fortaleza')).date()+datetime.timedelta(days=1)).isoformat()
day=(datetime.date.fromisoformat(date).weekday()+1)%7
customer=api('/api/v2/particular/clientes',{'name':'Cliente particular QA','email':'cliente-particular-qa@example.test','mobile':'00000000000'},token)
service=api('/api/v2/particular/servicos',{'name':'Consulta particular QA','durationMinutes':30,'price':50},token)
personalBooking=api('/api/v2/particular/agendamentos',{'customerId':customer['id'],'serviceId':service['id'],'date':date,'startTime':'10:00'},token)
company=api('/api/v2/empresas',{'nome':'Empresa demonstração QA'},token)
space=api(f'/api/v2/empresas/{company["id"]}/espacos',{'nome':'Sala de atendimento'},token)
# Somente o banco descartável deste QA recebe piloto administrativo, sem simular assinatura.
run(['dotnet',str(dll),'set-company-pilot','--company-id',company['id'],'--enabled','true','--reason','Ambiente isolado de QA'],env)
invitation=api(f'/api/v2/convites-empresa/empresa/{company["id"]}',{'email':accounts['provider']['email'],'role':'Profissional','periods':[{'spaceId':space['id'],'dayOfWeek':day,'startsAt':'08:00','endsAt':'18:00'}]},token)
api(f'/api/v2/convites-empresa/{invitation["id"]}/aceitar',None,professionalToken)
companyCustomer=api(f'/api/v2/empresas/{company["id"]}/clientes',{'name':'Cliente empresa QA','email':'cliente-empresa-qa@example.test','mobile':'00000000001'},token)
companyService=api(f'/api/v2/empresas/{company["id"]}/servicos',{'name':'Consulta empresa QA','durationMinutes':30,'price':60},token)
companyBooking=api(f'/api/v2/empresas/{company["id"]}/agendamentos',{'customerId':companyCustomer['id'],'serviceId':companyService['id'],'professionalId':professionalId,'spaceId':space['id'],'date':date,'startTime':'11:00'},token)
frontenv=os.environ.copy();frontenv['VITE_API_BASE_URL']=apiurl;frontenv['QA_UI_PORT']=str(uiport)
frontend=subprocess.Popen(['node',str(ROOT/'frontend/node_modules/vite/bin/vite.js'),'--config','vite.qa.config.ts','--host','127.0.0.1','--port',str(uiport)],cwd=ROOT/'frontend',env=frontenv,stdout=(STATE/'frontend.log').open('w'),stderr=subprocess.STDOUT,start_new_session=True)
config.update({'uiPid':frontend.pid,'seedDate':date,'personalBookingId':personalBooking['id'],'companyId':company['id'],'companyBookingId':companyBooking['id'],'professionalId':professionalId,'status':'running'});save()
for _ in range(120):
 try:
  if get(uiurl)==200:break
 except (OSError,urllib.error.URLError):pass
 time.sleep(.5)
else:raise RuntimeError('Frontend QA não iniciou')
print(json.dumps({'status':'running','apiUrl':apiurl,'uiUrl':uiurl,'container':container,'manifest':str(MANIFEST)}))
