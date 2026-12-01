import { test, expect } from "@playwright/test";
import type { Page } from "@playwright/test";
import { mockApi, respond, hours } from "./mockApi";

type Sent = { method: string; path: string; body: unknown };

const hoursPath = "/api/v2/particular/horario-atendimento";
const pixPath = "/api/v2/financeiro/chave-pix";
const passwordPath = "/api/acesso/senha";
const logoutPath = "/api/auth/logout";

type Interval = { startTime: string; endTime: string };

async function openHours(
  page: Page,
  fail?: { status: number; mensagem: string },
) {
  const sent: Sent[] = [];
  let stored = hours as {
    configured: boolean;
    days: { dayOfWeek: number; intervals: Interval[] }[];
  };
  await mockApi(page, (route, url) => {
    if (url.pathname !== hoursPath) return undefined;
    const request = route.request();
    if (request.method() === "GET") return respond(route, stored);
    const body = request.postDataJSON() as {
      days: { dayOfWeek: number; intervals: Interval[] }[];
    };
    sent.push({ method: "PUT", path: url.pathname, body });
    if (fail)
      return respond(
        route,
        { codigo: "FALHA", mensagem: fail.mensagem },
        fail.status,
      );
    stored = {
      configured: true,
      days: [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({
        dayOfWeek,
        intervals: (
          body.days.find((day) => day.dayOfWeek === dayOfWeek)?.intervals ?? []
        ).map((item) => ({
          startTime: `${item.startTime}:00`,
          endTime: `${item.endTime}:00`,
        })),
      })),
    };
    return route.fulfill({ status: 204 });
  });
  await page.goto("/#/conta?aba=horario");
  return sent;
}

async function openPix(
  page: Page,
  options: {
    pixKey?: string | null;
    fail?: { status: number; mensagem: string };
  } = {},
) {
  const sent: Sent[] = [];
  let pixKey = options.pixKey ?? null;
  await mockApi(page, (route, url) => {
    if (url.pathname !== pixPath) return undefined;
    const request = route.request();
    if (request.method() === "GET") return respond(route, { pixKey });
    const body = request.postDataJSON() as { pixKey: string | null };
    sent.push({ method: request.method(), path: url.pathname, body });
    if (options.fail)
      return respond(
        route,
        { codigo: "FALHA", mensagem: options.fail.mensagem },
        options.fail.status,
      );
    pixKey = body.pixKey;
    return route.fulfill({ status: 204 });
  });
  await page.goto("/#/conta?aba=pagamentos");
  await expect(
    page.getByRole("button", { name: "Salvar chave Pix" }),
  ).toBeEnabled();
  return sent;
}

test("salva o horário com dias abertos, fechados e intervalos", async ({
  page,
}) => {
  const sent = await openHours(page);
  await page.getByRole("button", { name: "Editar" }).click();
  await expect(
    page.getByRole("heading", { name: "Horário de atendimento" }),
  ).toBeVisible();
  const monday = page.getByRole("group", { name: "Segunda" });
  const wednesday = page.getByRole("group", { name: "Quarta" });
  const saturday = page.getByRole("group", { name: "Sábado" });
  await expect(monday.getByLabel("Aberto")).toBeChecked();
  await expect(wednesday.getByLabel("Fechado")).not.toBeChecked();

  await monday.getByLabel("Fim").selectOption("18:00");
  await wednesday.getByLabel("Fechado").check();
  await wednesday.getByRole("button", { name: "+ intervalo" }).click();
  await saturday.getByLabel("Aberto").uncheck();
  await page.getByRole("button", { name: "Salvar horário" }).click();

  await expect(
    page.getByText("Horário de atendimento salvo.", { exact: true }),
  ).toBeVisible();
  expect(sent).toEqual([
    {
      method: "PUT",
      path: hoursPath,
      body: {
        days: [
          {
            dayOfWeek: 1,
            intervals: [{ startTime: "09:00", endTime: "18:00" }],
          },
          {
            dayOfWeek: 2,
            intervals: [
              { startTime: "08:00", endTime: "12:00" },
              { startTime: "13:00", endTime: "18:00" },
            ],
          },
          {
            dayOfWeek: 3,
            intervals: [
              { startTime: "09:00", endTime: "12:00" },
              { startTime: "13:00", endTime: "19:00" },
            ],
          },
        ],
      },
    },
  ]);

  await page.getByRole("button", { name: "Voltar ao resumo" }).click();
  const rows = page.locator(".acc-hours > div");
  await expect(rows.nth(0)).toHaveText(/Segunda\s*09:00 – 18:00/);
  await expect(rows.nth(2)).toHaveText(
    /Quarta\s*09:00 – 12:00 · 13:00 – 19:00/,
  );
  await expect(rows.nth(5)).toHaveText(/Sábado\s*Fechado/);
});

test("falha ao salvar o horário mostra a mensagem e não confirma", async ({
  page,
}) => {
  const sent = await openHours(page, {
    status: 422,
    mensagem: "Horário conflita com atendimentos já marcados.",
  });
  await page.getByRole("button", { name: "Editar" }).click();
  await page
    .getByRole("group", { name: "Segunda" })
    .getByLabel("Fim")
    .selectOption("17:00");
  await page.getByRole("button", { name: "Salvar horário" }).click();

  await expect(page.getByRole("alert")).toHaveText(
    "Horário conflita com atendimentos já marcados.",
  );
  await expect(page.getByText("Horário de atendimento salvo.")).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Salvar horário" }),
  ).toBeEnabled();
  expect(sent).toHaveLength(1);
  expect(sent[0].body).toMatchObject({
    days: expect.arrayContaining([
      { dayOfWeek: 1, intervals: [{ startTime: "09:00", endTime: "17:00" }] },
    ]),
  });
});

test("salva a chave Pix em branco como erro e a válida com PUT", async ({
  page,
}) => {
  const sent = await openPix(page);
  const input = page.getByLabel("Chave Pix", { exact: true });
  await expect(input).toHaveValue("");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Digite sua chave Pix para salvar.",
  );
  expect(sent).toHaveLength(0);

  await input.fill("abc");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Use um CPF, CNPJ, e-mail, celular com DDD ou chave aleatória.",
  );
  expect(sent).toHaveLength(0);

  await input.fill("  pix@synthetic.invalid  ");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect(
    page.getByText("Chave Pix salva.", { exact: true }),
  ).toBeVisible();
  await expect(page.getByRole("alert")).toHaveCount(0);
  await expect(input).toHaveValue("pix@synthetic.invalid");
  expect(sent).toEqual([
    {
      method: "PUT",
      path: pixPath,
      body: { pixKey: "pix@synthetic.invalid" },
    },
  ]);
});

test("aceita celular formatado e chave aleatória como chave Pix", async ({
  page,
}) => {
  const sent = await openPix(page);
  const input = page.getByLabel("Chave Pix", { exact: true });
  await input.fill("(85) 99999-1234");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect(
    page.getByText("Chave Pix salva.", { exact: true }),
  ).toBeVisible();

  await input.fill("123e4567-e89b-12d3-a456-426614174000");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent.map((item) => item.body)).toEqual([
    { pixKey: "(85) 99999-1234" },
    { pixKey: "123e4567-e89b-12d3-a456-426614174000" },
  ]);
  await expect(page.getByRole("alert")).toHaveCount(0);
});

test("remove a chave Pix guardada enviando nulo", async ({ page }) => {
  const sent = await openPix(page, { pixKey: "pix@synthetic.invalid" });
  const input = page.getByLabel("Chave Pix", { exact: true });
  await expect(input).toHaveValue("pix@synthetic.invalid");
  await input.fill("");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();

  await expect(
    page.getByText("Chave Pix removida.", { exact: true }),
  ).toBeVisible();
  await expect(input).toHaveValue("");
  expect(sent).toEqual([
    { method: "PUT", path: pixPath, body: { pixKey: null } },
  ]);
});

test("erro da API ao salvar a chave Pix aparece sem confirmar", async ({
  page,
}) => {
  const sent = await openPix(page, {
    fail: { status: 422, mensagem: "Chave Pix recusada pelo servidor." },
  });
  await page
    .getByLabel("Chave Pix", { exact: true })
    .fill("pix@synthetic.invalid");
  await page.getByRole("button", { name: "Salvar chave Pix" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Chave Pix recusada pelo servidor.",
  );
  await expect(page.getByText("Chave Pix salva.")).toHaveCount(0);
  expect(sent).toHaveLength(1);
});

test("trocar a senha envia a troca, encerra a sessão e volta ao login", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname !== passwordPath && url.pathname !== logoutPath)
      return undefined;
    const request = route.request();
    sent.push({
      method: request.method(),
      path: url.pathname,
      body: request.postData() ? request.postDataJSON() : null,
    });
    return route.fulfill({ status: 204 });
  });
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Alterar senha" }).click();
  await page.getByLabel("Senha atual", { exact: true }).fill("Antiga-senha-1");
  await page.getByLabel("Nova senha", { exact: true }).fill("Abcdefghij1!");
  await page
    .getByLabel("Repita a nova senha", { exact: true })
    .fill("Abcdefghij1!");
  await page.getByRole("button", { name: "Salvar nova senha" }).click();

  await expect(page.getByRole("status")).toHaveText("Você saiu com segurança.");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect(page.getByLabel("Nova senha", { exact: true })).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "PUT",
      path: passwordPath,
      body: { senhaAtual: "Antiga-senha-1", novaSenha: "Abcdefghij1!" },
    },
    { method: "POST", path: logoutPath, body: null },
  ]);
});

test("senha atual recusada mostra o erro e não encerra a sessão", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname !== passwordPath && url.pathname !== logoutPath)
      return undefined;
    const request = route.request();
    sent.push({
      method: request.method(),
      path: url.pathname,
      body: request.postData() ? request.postDataJSON() : null,
    });
    return url.pathname === passwordPath
      ? respond(
          route,
          {
            codigo: "SENHA_INCORRETA",
            mensagem: "A senha atual está incorreta.",
          },
          400,
        )
      : route.fulfill({ status: 204 });
  });
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Alterar senha" }).click();
  await page.getByLabel("Senha atual", { exact: true }).fill("Errada-123456");
  await page.getByLabel("Nova senha", { exact: true }).fill("Abcdefghij1!");
  await page
    .getByLabel("Repita a nova senha", { exact: true })
    .fill("Abcdefghij1!");
  await page.getByRole("button", { name: "Salvar nova senha" }).click();

  await expect(page.getByRole("alert")).toHaveText(
    "A senha atual está incorreta.",
  );
  await expect(page.getByLabel("Nova senha", { exact: true })).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Sair" }).first(),
  ).toBeVisible();
  expect(sent.map((item) => item.path)).toEqual([passwordPath]);
});

test("confirmação diferente e senha atual vazia não enviam a troca", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname !== passwordPath) return undefined;
    sent.push({
      method: route.request().method(),
      path: url.pathname,
      body: null,
    });
    return route.fulfill({ status: 204 });
  });
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Alterar senha" }).click();
  await page.getByRole("button", { name: "Salvar nova senha" }).click();
  await expect(page.getByRole("alert")).toHaveText("Informe a senha atual.");

  await page.getByLabel("Senha atual", { exact: true }).fill("Antiga-senha-1");
  await page.getByLabel("Nova senha", { exact: true }).fill("Abcdefghij1!");
  await page
    .getByLabel("Repita a nova senha", { exact: true })
    .fill("Abcdefghij2!");
  await page.getByRole("button", { name: "Salvar nova senha" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "As senhas precisam ser iguais.",
  );
  expect(sent).toHaveLength(0);
});

test("falha incerta na troca de senha pede conferir o acesso antes de repetir", async ({
  page,
}) => {
  let calls = 0;
  await mockApi(page, (route, url) => {
    if (url.pathname !== passwordPath) return undefined;
    calls += 1;
    return respond(route, { codigo: "ERRO", mensagem: "Falha interna." }, 500);
  });
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Alterar senha" }).click();
  await page.getByLabel("Senha atual", { exact: true }).fill("Antiga-senha-1");
  await page.getByLabel("Nova senha", { exact: true }).fill("Abcdefghij1!");
  await page
    .getByLabel("Repita a nova senha", { exact: true })
    .fill("Abcdefghij1!");
  await page.getByRole("button", { name: "Salvar nova senha" }).click();

  await expect(page.getByRole("alert")).toHaveText(
    "Não conseguimos confirmar a troca. Tente entrar com a nova senha antes de repetir.",
  );
  await expect(
    page.getByRole("button", { name: "Conferir meu acesso" }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Salvar nova senha" }),
  ).toBeDisabled();
  expect(calls).toBe(1);
});
