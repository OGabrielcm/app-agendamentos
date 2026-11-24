// Gera os prints da landing (frontend/public/landing/*.webp) com dados fictícios.
// Uso: com "npm run dev:mock" rodando (VITE_PROFESSIONAL_MODE=true), rode
//   node frontend/scripts/landing-screenshots.cjs <pasta-de-saida>
// e converta os PNGs para WebP (por exemplo com Pillow, qualidade 82).
const { chromium } = require('playwright');
const out = process.argv[2];
const today = new Date().toISOString().slice(0, 10);
const day = (d) => { const x = new Date(today + 'T12:00:00Z'); x.setUTCDate(x.getUTCDate() + d); return x.toISOString().slice(0, 10); };
const services = [
  { id: 's1', name: 'Corte feminino', durationMinutes: 60, price: 90, active: true },
  { id: 's2', name: 'Escova', durationMinutes: 45, price: 60, active: true },
  { id: 's3', name: 'Coloração', durationMinutes: 90, price: 220, active: true },
  { id: 's4', name: 'Manicure', durationMinutes: 45, price: 45, active: true },
];
const customers = ['Ana Beatriz Costa','Bruna Ferreira','Camila Rocha','Daniela Martins','Fernanda Alves','Helena Duarte'].map((name, i) => ({ id: 'c' + i, name, mobile: '1198765432' + i, active: true }));
const mk = (i, start, end, svc, cust, extra = {}) => ({ id: 'b' + i, customerId: cust.id, customerName: cust.name, serviceId: svc.id, serviceName: svc.name, durationMinutes: svc.durationMinutes, price: svc.price, date: today, startTime: start + ':00', endTime: end + ':00', status: 'Agendado', note: null, confirmedAtUtc: null, arrivedAtUtc: null, ...extra });
const bookings = [
  mk(1, '09:00', '10:00', services[0], customers[0], { status: 'Concluido' }),
  mk(2, '10:30', '11:15', services[1], customers[1], { confirmedAtUtc: new Date().toISOString(), arrivedAtUtc: new Date().toISOString() }),
  mk(3, '13:00', '14:30', services[2], customers[2], { confirmedAtUtc: new Date().toISOString() }),
  mk(4, '14:30', '15:15', services[3], customers[3], { confirmedAtUtc: new Date().toISOString() }),
  mk(5, '16:00', '17:00', services[0], customers[4]),
  mk(6, '17:30', '18:15', services[1], customers[5]),
];
const week = { 2: [{ startTime: '09:00:00', endTime: '12:00:00' }, { startTime: '13:00:00', endTime: '19:00:00' }] };
const hours = { configured: true, days: [0,1,2,3,4,5,6].map((d) => ({ dayOfWeek: d, intervals: d === 0 || d === 1 ? [] : week[2] })) };
const first = today.slice(0, 8) + '01';
const byDay = []; for (let d = 1; d <= Number(today.slice(8, 10)); d++) { const date = today.slice(0, 8) + String(d).padStart(2, '0'); const wd = new Date(date + 'T12:00:00Z').getUTCDay(); if (wd >= 2) byDay.push({ date, cents: 18000 + ((d * 7919) % 25) * 1500 }); }
const total = byDay.reduce((s, x) => s + x.cents, 0);
const items = [
  { bookingId: 'b1', date: today, startTime: '09:00:00', customerId: 'c0', customerName: 'Ana Beatriz Costa', customerMobile: '11987654320', serviceName: 'Corte feminino', status: 'Pago', priceCents: 9000, paymentMethod: 'Pix', discountCents: 0, amountCents: 9000, paidAtUtc: new Date().toISOString() },
  { bookingId: 'b0', date: day(-1), startTime: '16:00:00', customerId: 'c4', customerName: 'Fernanda Alves', customerMobile: '11987654324', serviceName: 'Coloração', status: 'AReceber', priceCents: 22000, paymentMethod: null, discountCents: 0, amountCents: null, paidAtUtc: null },
];
const summary = { from: first, to: today, received: { cents: total, count: byDay.length * 3 }, receivable: { cents: 22000, count: 1 }, scheduled: { cents: 51500, count: 6 }, missed: { cents: 9000, count: 1 },
  byMethod: [{ method: 'Pix', cents: Math.round(total * 0.58), count: 40 }, { method: 'Credito', cents: Math.round(total * 0.22), count: 15 }, { method: 'Debito', cents: Math.round(total * 0.12), count: 9 }, { method: 'Dinheiro', cents: total - Math.round(total * 0.58) - Math.round(total * 0.22) - Math.round(total * 0.12), count: 6 }],
  byDay, receivables: [items[1]], movements: items };
const expenses = { items: [
  { id: 'e1', amountCents: 85000, currency: 'BRL', occurrenceDate: first.slice(0, 8) + '05', category: 'Aluguel', description: 'Aluguel da sala', status: 'Paid', createdAtUtc: new Date().toISOString(), paidAtUtc: new Date().toISOString(), paidOn: first.slice(0, 8) + '05' },
  { id: 'e2', amountCents: 9990, currency: 'BRL', occurrenceDate: first.slice(0, 8) + '10', category: 'Internet', description: 'Internet e telefone', status: 'Paid', createdAtUtc: new Date().toISOString(), paidAtUtc: new Date().toISOString(), paidOn: first.slice(0, 8) + '10' },
  { id: 'e3', amountCents: 21500, currency: 'BRL', occurrenceDate: first.slice(0, 8) + '15', category: 'Material', description: 'Produtos e material', status: 'Paid', createdAtUtc: new Date().toISOString(), paidAtUtc: new Date().toISOString(), paidOn: first.slice(0, 8) + '15' },
], nextCursor: null };
const json = (route, body) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) });
(async () => {
  const browser = await chromium.launch();
  for (const [name, hash] of [['agenda', '#/agenda'], ['financeiro', '#/financeiro']]) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, colorScheme: 'light', locale: 'pt-BR' });
    await page.route('**/api/**', (route) => {
      const p = new URL(route.request().url()).pathname;
      if (p === '/api/auth/session') return json(route, { accessToken: 'x', expiresAt: new Date(Date.now() + 3600000).toISOString(), usuario: { id: '00000000-0000-0000-0000-000000000001', nome: 'Marina Souza' } });
      if (p === '/api/v2/fuso-horario') return json(route, { timeZoneId: 'America/Sao_Paulo' });
      if (p === '/api/v2/minha-conta/perfil') return json(route, { nome: 'Marina Souza', email: 'marina@exemplo.com', whatsApp: '11987650000', profession: 'Cabeleireira' });
      if (p === '/api/v2/particular/horario-atendimento') return json(route, hours);
      if (p === '/api/v2/particular/direitos') return json(route, { state: 'Paid', paidCycle: null, monthlyBookingLimit: null, canCreateFinancialEntries: true, canReadFinance: true, financeTrialEndsAtUtc: null });
      if (p === '/api/v2/particular/servicos') return json(route, services);
      if (p === '/api/v2/particular/clientes') return json(route, customers);
      if (p === '/api/v2/particular/agendamentos') return json(route, bookings);
      if (p === '/api/v2/financeiro/resumo') return json(route, summary);
      if (p === '/api/v2/particular/despesas') return json(route, expenses);
      if (p.includes('chave-pix')) return json(route, { pixKey: '(11) 98765-0000' });
      return json(route, []);
    });
    await page.goto('http://127.0.0.1:43217/' + hash);
    await page.addStyleTag({ content: '.assistant-fab, [aria-label*="assistente" i] { display: none !important; }' }); await page.waitForTimeout(2000);
    if (name === 'financeiro') { const b = page.getByRole('button', { name: /^Mês$/ }); if (await b.count()) { await b.first().click(); await page.waitForTimeout(1500); } }
    await page.screenshot({ path: `${out}/${name}.png` });
    await page.close();
  }
  await browser.close();
})();
