"""Export the linked deployment through SSH and verify restoration in an isolated container."""
from pathlib import Path
import subprocess,json,secrets,hashlib,time,datetime
ROOT=Path(__file__).resolve().parents[1];DIR=ROOT/'work/deploy';DIR.mkdir(parents=True,exist_ok=True)
SSH=['ssh','-F',str(DIR/'ssh-config'),'-T','-o','BatchMode=yes','agendamentos-db']
backup=DIR/('agendamentos-'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d-%H%M%S')+'.dump')
with backup.open('wb') as output:
 result=subprocess.run(SSH+['pg_dump -U agendamentos -d agendamentos -Fc'],stdout=output,stderr=subprocess.PIPE,timeout=120)
assert result.returncode==0,'pg_dump remoto falhou';backup.chmod(0o600);assert backup.read_bytes().startswith(b'PGDMP'),'Formato de backup inválido'
tables=['AspNetUsers','Empresas','EspacosEmpresa','VinculosEmpresa','ClientesContextuais','ServicosContextuais','AgendamentosContextuais','__EFMigrationsHistory']
def query(table):return f'''SELECT count(*)::text || ':' || COALESCE(md5(string_agg(row_to_json(t)::text, '' ORDER BY row_to_json(t)::text)), 'empty') FROM "{table}" t;'''
def remote_sql(sql):return subprocess.check_output(SSH+['psql -U agendamentos -d agendamentos -At'],input=sql.encode(),timeout=45).decode().strip()
before={table:remote_sql(query(table)) for table in tables}
name='agendamentos-restore-'+secrets.token_hex(4);env=DIR/'restore.env';env.write_text('POSTGRES_USER=agendamentos\nPOSTGRES_DB=agendamentos\nPOSTGRES_PASSWORD='+secrets.token_hex(32)+'\n');env.chmod(0o600)
subprocess.run(['docker','run','-d','--name',name,'--env-file',str(env),'--health-cmd','pg_isready -U agendamentos -d agendamentos','--health-interval','1s','postgres:18.6'],check=True,stdout=subprocess.DEVNULL)
for _ in range(60):
 status=subprocess.check_output(['docker','inspect',name,'--format','{{.State.Health.Status}}'],text=True).strip()
 if status=='healthy':break
 time.sleep(.5)
else:raise RuntimeError('Banco de restauração indisponível')
with backup.open('rb') as source:
 result=subprocess.run(['docker','exec','-i',name,'pg_restore','--exit-on-error','--no-owner','--no-privileges','-U','agendamentos','-d','agendamentos'],stdin=source,capture_output=True,timeout=120)
assert result.returncode==0,'pg_restore falhou'
after={table:subprocess.check_output(['docker','exec',name,'psql','-U','agendamentos','-d','agendamentos','-Atc',query(table)],text=True).strip() for table in tables}
assert before==after,'Inventário restaurado diverge do original'
constraints=subprocess.check_output(['docker','exec',name,'psql','-U','agendamentos','-d','agendamentos','-Atc',"SELECT count(*) FROM pg_constraint WHERE conname IN ('excl_v2_profissional','excl_v2_espaco','excl_v2_cliente_empresa')"],text=True).strip();assert constraints=='3'
subprocess.run(['docker','stop',name],check=True,stdout=subprocess.DEVNULL)
record={'status':'APROVADO','backup':str(backup),'sha256':hashlib.sha256(backup.read_bytes()).hexdigest(),'bytes':backup.stat().st_size,'original':before,'restored':after,'constraints':3,'restoreContainer':name,'restoreContainerStatus':'stopped','productionModified':False}
(DIR/'backup-verification.json').write_text(json.dumps(record,indent=2));print(json.dumps(record))
