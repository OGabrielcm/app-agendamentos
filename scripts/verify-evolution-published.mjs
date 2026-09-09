import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import assert from 'node:assert/strict';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const require=createRequire(path.join(root,'frontend/package.json'));
const {chromium,expect}=require('@playwright/test');
const config=JSON.parse(fs.readFileSync(path.join(root,'work/deploy/published-config.json'),'utf8'));
const secret=JSON.parse(fs.readFileSync(path.join(root,'work/deploy/secrets.json'),'utf8'));
const site=config.frontendUrl; const endpoint=site+'/api';
const folder=path.join(root,'work/qa/evolution-20260908-1958/published');fs.mkdirSync(folder,{recursive:true});
const browser=await chromium.launch();const context=await browser.newContext({viewport:{width:1440,height:1000},locale:'pt-BR'});const page=await context.newPage();
const errors=[];page.on('pageerror',e=>errors.push(e.message));
async function login(p,email,password){await p.goto(site);await p.getByLabel('E-mail',{exact:true}).fill(email);await p.getByLabel('Senha',{exact:true}).fill(password);const wait=p.waitForResponse(r=>r.url()===endpoint+'/auth/login');await p.getByRole('button',{name:'Entrar na agenda',exact:true}).click();const r=await wait;assert.equal(r.status(),200);return r.json();}
function sql(text){return execFileSync('ssh',['-F',path.join(root,'work/deploy/ssh-config'),'-T','-o','BatchMode=yes','agendamentos-db','psql -X -U agendamentos -d agendamentos -At'],{input:text,encoding:'utf8',timeout:45000}).trim();}
try{
 const auth=await login(page,config.email,secret.staff_password);assert.equal(auth.usuario.gerenciaContas,true);
 await expect(page.getByRole('heading',{name:'Agenda do dia',exact:true})).toBeVisible();
 const cookie=(await context.cookies()).find(x=>x.name==='AgendaSession');assert.ok(cookie?.httpOnly&&cookie.secure&&cookie.sameSite==='Strict');assert.equal(cookie.domain,new URL(site).hostname);assert.equal(cookie.path,'/api');
 await page.reload();await expect(page.getByRole('heading',{name:'Agenda do dia',exact:true})).toBeVisible();
 assert.deepEqual(await page.evaluate(()=>[localStorage.length,sessionStorage.length,document.cookie]),[0,0,'']);
 const headers={Authorization:'Bearer '+auth.accessToken,'X-Agenda-Request':'1',Origin:site};
 async function call(route,method='GET',data){const response=await context.request.fetch(endpoint+route,{method,headers,...(data===undefined?{}:{data})});return{status:response.status(),headers:response.headers(),body:await response.json().catch(()=>null)};}
 assert.deepEqual((await call('/assistente/status')).body,{disponivel:false,modo:'local'});
 const run=Date.now().toString(36);const customer=(await call('/clientes','POST',{nome:'QA evolução '+run,telefone:'000000000'}));assert.equal(customer.status,201);
 const provider=(await call('/prestadores','POST',{nome:'QA profissional evolução '+run}));assert.equal(provider.status,201);
 const service=(await call('/servicos','POST',{nome:'QA serviço evolução '+run,duracaoMinutos:30,requerPrestador:true}));assert.equal(service.status,201);
 const future=new Date();future.setUTCDate(future.getUTCDate()+2);const date=future.toISOString().slice(0,10);const day=['Domingo','Segunda','Terca','Quarta','Quinta','Sexta','Sabado'][new Date(date+'T12:00:00Z').getUTCDay()];
 assert.equal((await call(`/servicos/${service.body.id}/disponibilidades/${day}`,'PUT',{horarioAbertura:'08:00',horarioFechamento:'10:00',ativo:true})).status,200);
 await page.getByRole('button',{name:'Novo agendamento',exact:true}).click();await expect(page.getByText('Agendar com ajuda da IA',{exact:true})).toHaveCount(0);
 await page.getByRole('combobox',{name:'Cliente',exact:true}).selectOption(customer.body.id);await page.getByRole('combobox',{name:'Serviço',exact:true}).selectOption(service.body.id);await page.getByRole('combobox',{name:'Prestador',exact:true}).selectOption(provider.body.id);await page.getByRole('button',{name:'Continuar',exact:true}).click();await page.getByLabel('Data do atendimento',{exact:true}).fill(date);await page.getByRole('button',{name:/^08:00/}).click();await page.getByRole('button',{name:'Continuar',exact:true}).click();
 const save=page.waitForResponse(r=>r.url()===endpoint+'/agendamentos'&&r.request().method()==='POST');await page.getByRole('button',{name:'Confirmar agendamento',exact:true}).click();const saved=await save;assert.equal(saved.status(),201);const booking=await saved.json();assert.match(booking.id,/^[a-f0-9-]{36}$/);assert.equal(sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${booking.id}'`),'Agendado');
 assert.equal((await call('/agendamentos','POST',{clienteId:customer.body.id,servicoId:service.body.id,prestadorId:provider.body.id,data:date,horaInicio:'08:00'})).status,409);
 await page.getByRole('button',{name:'Semana',exact:true}).click();await expect(page.getByLabel('Agenda semanal',{exact:true})).toContainText(customer.body.nome);await page.screenshot({path:path.join(folder,'tmp-public-week.png'),fullPage:true,animations:'disabled'});
 const email='qa-evolucao-'+run+'@example.test';const memberPassword='Qa!9'+randomBytes(18).toString('hex');
 const invitation=await call('/contas/convites','POST',{nome:'Prestador QA evolução',email,papel:'Prestador',prestadorId:provider.body.id,gerenciaContas:false});assert.equal(invitation.status,200);
 const memberContext=await browser.newContext({viewport:{width:1280,height:900}});const member=await memberContext.newPage();await member.goto(site+'/#/ativar?token='+invitation.body.token);await member.getByLabel('Nova senha',{exact:true}).fill(memberPassword);await member.getByLabel('Repita a senha',{exact:true}).fill(memberPassword);await member.getByRole('button',{name:'Definir senha',exact:true}).click();await expect(member.getByRole('heading',{name:'Sua senha está pronta',exact:true})).toBeVisible();await member.getByRole('button',{name:'Ir para o login',exact:true}).click();const memberAuth=await login(member,email,memberPassword);await member.getByLabel('Data da agenda',{exact:true}).fill(date);await expect(member.getByLabel('Lista de agendamentos',{exact:true})).toContainText(customer.body.nome);await member.reload();await expect(member.getByRole('heading',{name:'Minha agenda',exact:true})).toBeVisible();
 const denied=await memberContext.request.get(endpoint+'/contas',{headers:{Authorization:'Bearer '+memberAuth.accessToken,'X-Agenda-Request':'1',Origin:site}});assert.equal(denied.status(),403);await memberContext.close();
 assert.equal((await call(`/clientes/${customer.body.id}/agendamentos`)).body.agendamentos.some(x=>x.id===booking.id),true);
 const ops=await call('/operacao');assert.equal(ops.status,200);assert.ok(ops.body.bancoBytes>0);
 assert.equal((await call(`/agendamentos/${booking.id}/cancelar`,'PUT')).status,200);assert.equal(sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${booking.id}'`),'Cancelado');
 for(const [route,item,extra] of [['clientes',customer.body,{telefone:'000000000'}],['servicos',service.body,{duracaoMinutos:30,requerPrestador:true}],['prestadores',provider.body,{}]])assert.equal((await call(`/${route}/${item.id}`,'PUT',{nome:item.nome,ativo:false,...extra})).status,200);
 await page.getByRole('link',{name:'Operação',exact:true}).click();await expect(page.getByRole('heading',{name:'Operação',exact:true})).toBeVisible();await expect(page.getByText('Agendamento cancelado',{exact:true}).first()).toBeVisible();await page.screenshot({path:path.join(folder,'tmp-public-operations.png'),fullPage:true,animations:'disabled'});
 await page.getByRole('button',{name:'Sair',exact:true}).click();await expect(page.getByText('Você saiu com segurança.',{exact:true})).toBeVisible();assert.equal((await call('/clientes')).status,401);assert.deepEqual(errors,[]);
 const record={status:'APROVADO',site,api:config.apiUrl,sameOriginCookie:{httpOnly:cookie.httpOnly,secure:cookie.secure,sameSite:cookie.sameSite,domain:cookie.domain,path:cookie.path},reloadRestored:true,invitationAccepted:true,providerIsolation:true,conflict:409,finalBookingStatus:'Cancelado',logoutRevoked:true,iaPublicDisabled:true,operations:ops.body,residual:{customerId:customer.body.id,serviceId:service.body.id,providerId:provider.body.id,bookingId:booking.id,providerEmail:email,catalogsActive:false},pageErrors:errors};
 fs.writeFileSync(path.join(folder,'result.json'),JSON.stringify(record,null,2));console.log(JSON.stringify({status:record.status,reloadRestored:true,invitationAccepted:true,providerIsolation:true,logoutRevoked:true,bookingId:booking.id}));
}finally{await browser.close();}
