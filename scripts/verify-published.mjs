// Run only against the explicitly configured deployment. Credentials remain in ignored files.
import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {execFileSync} from 'node:child_process';
import {randomBytes} from 'node:crypto';
const root=path.resolve(import.meta.dirname,'..');
const require=createRequire(path.join(root,'frontend/package.json'));
const {chromium}=require('@playwright/test');
const config=JSON.parse(fs.readFileSync(process.env.PUBLISHED_CONFIG||path.join(root,'work/deploy/published-config.json'),'utf8'));
const secretsPath=path.join(root,'work/deploy/secrets.json');const secrets=JSON.parse(fs.readFileSync(secretsPath,'utf8'));
if(!secrets.provider_password){secrets.provider_password='Q!9a'+randomBytes(20).toString('hex');fs.writeFileSync(secretsPath,JSON.stringify(secrets));fs.chmodSync(secretsPath,0o600)}
const folder=path.join(root,'work/qa/ui-mvp-20260908/evidencias');fs.mkdirSync(folder,{recursive:true});
const quote=value=>"'"+String(value).replaceAll("'","'\\''")+"'";
const sqlLiteral=value=>"'"+String(value).replaceAll("'","''")+"'";
function remote(alias,args,input){return execFileSync('ssh',['-F',path.join(root,'work/deploy/ssh-config'),'-T','-o','BatchMode=yes',alias,args.map(quote).join(' ')],{input,encoding:'utf8',timeout:90000})}
function sql(query){return remote('agendamentos-db',['psql','-U','agendamentos','-d','agendamentos','-At'],query+';\n').trim()}
const browser=await chromium.launch();const staffContext=await browser.newContext({viewport:{width:1440,height:1000},locale:'pt-BR'});const page=await staffContext.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message));
const observations=[];let token;let providerContext;
async function call(route,method='GET',data,auth=token){const res=await staffContext.request.fetch(config.apiUrl+route,{method,headers:auth?{Authorization:'Bearer '+auth}:{},...(data===undefined?{}:{data})});const body=res.status()===204?null:await res.json();return {status:res.status(),body,headers:res.headers()}}
async function login(p,email,password){await p.goto(config.frontendUrl);await p.getByLabel('E-mail',{exact:true}).fill(email);await p.getByLabel('Senha',{exact:true}).fill(password);const pending=p.waitForResponse(r=>r.url()===config.apiUrl+'/api/auth/login'&&r.request().method()==='POST');await p.getByRole('button',{name:'Entrar na agenda',exact:true}).click();const response=await pending;assert.equal(response.status(),200);return (await response.json()).accessToken}
try{
 await page.goto(config.frontendUrl);await page.locator('.login-form').screenshot({path:path.join(folder,'tmp-public-login.png'),animations:'disabled'});
 token=await login(page,config.email,secrets.staff_password);await page.getByRole('heading',{name:'Agenda do dia',exact:true}).waitFor();observations.push('Login na interface pública confirmado.');
 const run=Date.now().toString(36);const customer=await call('/api/clientes','POST',{nome:'QA publicação '+run,telefone:'000000000'});assert.equal(customer.status,201);assert.ok(customer.headers.location.startsWith('/api/clientes/'));
 const service=await call('/api/servicos','POST',{nome:'QA atendimento '+run,duracaoMinutos:30,requerPrestador:false});assert.equal(service.status,201);assert.ok(service.headers.location.startsWith('/api/servicos/'));
 const provider=await call('/api/prestadores','POST',{nome:'QA profissional '+run});assert.equal(provider.status,201);assert.ok(provider.headers.location.startsWith('/api/prestadores/'));
 const date=new Date(Date.now()+2*86400000).toISOString().slice(0,10);const day=['Domingo','Segunda','Terca','Quarta','Quinta','Sexta','Sabado'][new Date(date+'T12:00:00Z').getUTCDay()];
 assert.equal((await call(`/api/servicos/${service.body.id}/disponibilidades/${day}`,'PUT',{horarioAbertura:'08:00',horarioFechamento:'18:00',ativo:true})).status,200);
 await page.getByLabel('Data da agenda',{exact:true}).fill(date);await page.getByRole('button',{name:'Novo agendamento',exact:true}).click();let dialog=page.getByRole('dialog');
 await dialog.getByRole('combobox',{name:'Cliente',exact:true}).selectOption(customer.body.id);await dialog.getByRole('combobox',{name:'Serviço',exact:true}).selectOption(service.body.id);await dialog.getByRole('button',{name:'Continuar',exact:true}).click();await dialog.getByRole('button',{name:/^08:00/}).click();await dialog.getByRole('button',{name:'Continuar',exact:true}).click();
 await dialog.screenshot({path:path.join(folder,'tmp-public-confirmation.png'),animations:'disabled'});
 const createdPromise=page.waitForResponse(r=>r.url()===config.apiUrl+'/api/agendamentos'&&r.request().method()==='POST');await dialog.getByRole('button',{name:'Confirmar agendamento',exact:true}).click();const createdResponse=await createdPromise;assert.equal(createdResponse.status(),201);assert.ok(createdResponse.headers().location.startsWith('/api/agendamentos/'));const booking=await createdResponse.json();
 assert.equal(sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"=${sqlLiteral(booking.id)}`),'Agendado');observations.push('Agendamento criado pela UI e confirmado no PostgreSQL publicado.');
 const duplicate=await call('/api/agendamentos','POST',{clienteId:customer.body.id,servicoId:service.body.id,data:date,horaInicio:'08:00'});assert.equal(duplicate.status,409);assert.equal(duplicate.body.codigo,'HORARIO_INDISPONIVEL');observations.push('Conflito 409 confirmado sem segunda reserva.');
 await page.getByRole('button',{name:`Ver detalhes de ${customer.body.nome} às 08:00`,exact:true}).click();dialog=page.getByRole('dialog');await dialog.getByRole('button',{name:'Cancelar agendamento',exact:true}).click();const cancelPromise=page.waitForResponse(r=>r.url().endsWith(`/api/agendamentos/${booking.id}/cancelar`));await dialog.getByRole('button',{name:'Confirmar cancelamento',exact:true}).click();assert.equal((await cancelPromise).status(),200);assert.equal(sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"=${sqlLiteral(booking.id)}`),'Cancelado');
 const available=await call(`/api/servicos/${service.body.id}/horarios-disponiveis?data=${date}`);assert.ok(available.body.horarios.some(x=>x.horaInicio==='08:00'));observations.push('Cancelamento pela UI liberou o intervalo.');
 const providerEmail='qa-prestador-'+run+'@example.test';
 const adminOutput=remote('agendamentos-api',['dotnet','/app/Agendamentos.Api.dll','provision-user','--email',providerEmail,'--nome','PrestadorQA','--papel','Prestador','--prestador-id',provider.body.id],secrets.provider_password+'\n');assert.ok(!adminOutput.includes(secrets.provider_password));
 assert.equal((await call(`/api/servicos/${service.body.id}`,'PUT',{nome:service.body.nome,duracaoMinutos:30,requerPrestador:true,ativo:true})).status,200);
 const own=await call('/api/agendamentos','POST',{clienteId:customer.body.id,servicoId:service.body.id,prestadorId:provider.body.id,data:date,horaInicio:'09:00'});assert.equal(own.status,201);
 providerContext=await browser.newContext({viewport:{width:1280,height:900},locale:'pt-BR'});const providerPage=await providerContext.newPage();const providerToken=await login(providerPage,providerEmail,secrets.provider_password);await providerPage.getByRole('heading',{name:'Minha agenda',exact:true}).waitFor();await providerPage.getByLabel('Data da agenda',{exact:true}).fill(date);await providerPage.getByLabel('Lista de agendamentos',{exact:true}).getByRole('heading',{name:customer.body.nome,exact:true}).waitFor();
 assert.equal(await providerPage.getByRole('link',{name:'Clientes',exact:true}).count(),0);
 const denied=await call('/api/clientes','POST',{nome:'Não permitido publicação '+run,telefone:'000000000'},providerToken);assert.equal(denied.status,403);assert.equal(sql(`SELECT count(*) FROM "Clientes" WHERE "Nome"=${sqlLiteral('Não permitido publicação '+run)}`),'0');
 await providerPage.screenshot({path:path.join(folder,'tmp-public-provider.png'),animations:'disabled'});observations.push('Perfil de prestador isolado e escrita recusada com 403 e zero registros.');
 assert.equal((await call(`/api/agendamentos/${own.body.id}/cancelar`,'PUT')).status,200);
 assert.equal((await call(`/api/servicos/${service.body.id}`,'PUT',{nome:service.body.nome,duracaoMinutos:30,requerPrestador:true,ativo:false})).status,200);
 assert.equal((await call(`/api/clientes/${customer.body.id}`,'PUT',{nome:customer.body.nome,telefone:'000000000',ativo:false})).status,200);
 assert.equal((await call(`/api/prestadores/${provider.body.id}`,'PUT',{nome:provider.body.nome,ativo:false})).status,200);
 assert.deepEqual(errors,[]);
 const result={status:'APROVADO',frontend:config.frontendUrl,api:config.apiUrl,observations,residual:{customerId:customer.body.id,serviceId:service.body.id,providerId:provider.body.id,providerEmail,bookingIds:[booking.id,own.body.id],bookingStatus:'Cancelado',catalogsActive:false},sql:sql(`SELECT "Status",count(*) FROM "Agendamentos" GROUP BY "Status"`)};
 fs.writeFileSync(path.join(root,'work/deploy/published-result.json'),JSON.stringify(result,null,2));console.log(JSON.stringify({status:result.status,observations,residual:result.residual}));
}finally{await providerContext?.close();await staffContext.close();await browser.close()}
