import {
  test,
  expect,
  type APIRequestContext,
  type Page,
} from "@playwright/test";
import { execFileSync } from "node:child_process";
import { randomBytes, randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";
import type { PersonalExpense } from "../src/features/financeiro/personalExpenses";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  pgPort: string | number;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
type Headers = { Authorization: string; "X-Agenda-Request": string };
let databaseValidated = false;

function uuid(value: string) {
  if (
    !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    )
  )
    throw new Error("A fixture exige um identificador UUID.");
  return value;
}

function sql(statement: string) {
  if (!databaseValidated) {
    for (const address of [env.apiUrl, env.uiUrl]) {
      const url = new URL(address);
      if (
        url.protocol !== "http:" ||
        url.hostname !== "127.0.0.1" ||
        url.username ||
        url.password
      )
        throw new Error("A fixture aceita somente serviços loopback de QA.");
    }
    if (
      !/^agendamentos-ui-qa-[a-z0-9-]+$/.test(env.container) ||
      env.agendaAiEnabled !== false
    )
      throw new Error(
        "A fixture exige banco sintético descartável com IA desligada.",
      );
    const ports = JSON.parse(
      execFileSync(
        "docker",
        [
          "inspect",
          env.container,
          "--format",
          "{{json .NetworkSettings.Ports}}",
        ],
        { encoding: "utf8", stdio: "pipe" },
      ),
    );
    if (
      !ports["5432/tcp"]?.some(
        (port: { HostIp: string; HostPort: string }) =>
          port.HostIp === "127.0.0.1" &&
          Number(port.HostPort) === Number(env.pgPort),
      )
    )
      throw new Error(
        "O container não corresponde ao banco loopback do manifesto.",
      );
    databaseValidated = true;
  }
  return execFileSync(
    "docker",
    [
      "exec",
      "-i",
      env.container,
      "psql",
      "-U",
      "agendamentos",
      "-d",
      "agendamentos",
      "-v",
      "ON_ERROR_STOP=1",
      "-At",
    ],
    { input: statement, encoding: "utf8", stdio: "pipe", timeout: 15000 },
  ).trim();
}

async function createActor(
  request: APIRequestContext,
  headers: Headers,
  suffix: string,
  role: string,
) {
  const email = `f2-${role}-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const invitation = await request.post(env.apiUrl + "/api/contas/convites", {
    headers,
    data: {
      nome: `Titular sintético ${role} F2 ${suffix}`,
      email,
      gerenciaContas: false,
    },
  });
  expect(invitation.status()).toBe(200);
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    headers: { "X-Agenda-Request": "1" },
    data: { token: (await invitation.json()).token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const session = await authenticateQaActor({
    ...env,
    accounts: { staff: { email, password } },
  });
  return {
    session,
    headers: {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    } as Headers,
  };
}

function syntheticCycle(userId: string, reference: string, ends = "2 days") {
  sql(`INSERT INTO "SubscriptionPaidCycles" ("Id", "PersonalOwnerId", "CompanyId", "SpaceLimit", "StartsAtUtc", "EndsAtUtc", "RecordedAtUtc", "Origin", "EvidenceReference")
    VALUES (gen_random_uuid(), '${uuid(userId)}', NULL, NULL, NOW() - INTERVAL '1 day', NOW() + INTERVAL '${ends}', NOW(), 'SyntheticTest', '${reference}');`);
}

function panel(page: Page) {
  return page.getByRole("region", {
    name: "Despesas particulares",
    exact: true,
  });
}

for (const width of [1440, 390]) {
  test(`despesa particular real criada, paga e preservada em ${width}px`, async ({
    page,
    browser,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const manager = await authenticateQaActor(env);
    const managerHeaders: Headers = {
      Authorization: `Bearer ${manager.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const suffix = `${width}-${randomBytes(8).toString("hex")}`;
    const owner = await createActor(request, managerHeaders, suffix, "paid");
    const expired = await createActor(request, managerHeaders, suffix, "free");
    syntheticCycle(owner.session.usuario.id, `ui-f2-paid-${suffix}`);
    syntheticCycle(
      expired.session.usuario.id,
      `ui-f2-expired-${suffix}`,
      "10 seconds",
    );
    const seeded = await request.post(
      env.apiUrl + "/api/v2/particular/despesas",
      {
        headers: expired.headers,
        data: {
          commandId: randomUUID(),
          amountCents: 4321,
          occurrenceDate: "2026-09-30",
          category: `Transporte ${suffix}`,
          description: "Despesa sintética anterior ao fim do ciclo",
        },
      },
    );
    expect(seeded.status()).toBe(200);
    expect(seeded.headers()["cache-control"]).toContain("no-store");
    const seededExpense = (await seeded.json()) as PersonalExpense;
    await expect
      .poll(
        () =>
          sql(
            `SELECT (NOW() >= "EndsAtUtc")::text FROM "SubscriptionPaidCycles" WHERE "EvidenceReference" = 'ui-f2-expired-${suffix}';`,
          ).trim(),
        { timeout: 30000, intervals: [500] },
      )
      .toBe("true");

    await page.context().addCookies(owner.session.cookies);
    await page.goto(env.uiUrl + "/#/financeiro");
    await expect(panel(page)).toContainText(
      "Nenhuma despesa particular registrada.",
    );
    const category = `Mercado ${suffix}`;
    await panel(page).getByLabel("Valor (R$)", { exact: true }).fill("87,65");
    await panel(page)
      .getByLabel("Data de ocorrência (quando a despesa aconteceu)", {
        exact: true,
      })
      .fill("2026-10-14");
    await panel(page)
      .getByLabel("Categoria", { exact: true })
      .fill(` ${category} `);
    await panel(page)
      .getByLabel("Descrição", { exact: true })
      .fill("Compra sintética da jornada F2");
    const created = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === "/api/v2/particular/despesas" &&
        response.request().method() === "POST",
    );
    await panel(page)
      .getByRole("button", { name: "Registrar despesa", exact: true })
      .click();
    const createdResponse = await created;
    expect(createdResponse.status()).toBe(200);
    expect(createdResponse.headers()["cache-control"]).toContain("no-store");
    const expense = (await createdResponse.json()) as PersonalExpense;
    expect(expense).toMatchObject({
      amountCents: 8765,
      currency: "BRL",
      occurrenceDate: "2026-10-14",
      category,
      status: "Planned",
      paidAtUtc: null,
    });
    const card = panel(page).getByRole("article", {
      name: `Despesa ${category}`,
      exact: true,
    });
    await expect(card).toContainText("Prevista, ainda não paga");
    await expect(card).toContainText(
      "R$ 87,65 · ocorrida em 14 de outubro de 2026",
    );
    expect(
      await page.evaluate(() => JSON.stringify(sessionStorage)),
    ).not.toContain(category);
    await card
      .getByRole("button", { name: "Marcar como paga", exact: true })
      .click();
    const dialog = page.getByRole("dialog", {
      name: "Marcar despesa como paga",
      exact: true,
    });
    await expect(dialog).toContainText(category);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await dialog.screenshot({
      path: testInfo.outputPath(`expense-confirm-${width}.png`),
      animations: "disabled",
    });
    const paid = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname ===
          `/api/v2/particular/despesas/${expense.id}/marcar-paga` &&
        response.request().method() === "POST",
    );
    await dialog
      .getByRole("button", { name: "Confirmar pagamento", exact: true })
      .click();
    const paidResponse = await paid;
    expect(paidResponse.status()).toBe(200);
    const paidExpense = (await paidResponse.json()) as PersonalExpense;
    expect(paidExpense.status).toBe("Paid");
    expect(paidExpense.occurrenceDate).toBe("2026-10-14");
    expect(paidExpense.createdAtUtc).toBe(expense.createdAtUtc);
    await expect(panel(page)).toContainText("Despesa marcada como paga em");
    await page.reload();
    await expect(card).toContainText("Situação: Paga em");
    await expect(
      card.getByRole("button", { name: "Marcar como paga" }),
    ).toHaveCount(0);
    const detail = await request.get(
      env.apiUrl + `/api/v2/particular/despesas/${expense.id}`,
      { headers: owner.headers },
    );
    expect(await detail.json()).toEqual(paidExpense);
    const blocked = await request.get(
      env.apiUrl + `/api/v2/particular/despesas/${expense.id}`,
      { headers: expired.headers },
    );
    expect(blocked.status()).toBe(403);
    expect((await blocked.json()).codigo).toBe("FINANCEIRO_BLOQUEADO");
    const stranger = await createActor(
      request,
      managerHeaders,
      suffix,
      "stranger",
    );
    const foreign = await request.get(
      env.apiUrl + `/api/v2/particular/despesas/${expense.id}`,
      { headers: stranger.headers },
    );
    expect(foreign.status()).toBe(404);
    await page.screenshot({
      path: testInfo.outputPath(`expense-paid-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });

    const expiredContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    try {
      await expiredContext.addCookies(expired.session.cookies);
      const expiredPage = await expiredContext.newPage();
      await expiredPage.goto(env.uiUrl + "/#/financeiro");
      await expect(panel(expiredPage)).toContainText(
        "Registrar novas despesas exige direito vigente ao financeiro particular pago.",
      );
      await expect(
        panel(expiredPage).getByLabel("Valor (R$)", { exact: true }),
      ).toBeDisabled();
      await expect(
        panel(expiredPage).getByRole("button", {
          name: "Registrar despesa",
          exact: true,
        }),
      ).toBeDisabled();
      await expect(panel(expiredPage).getByRole("alert")).toBeVisible();
      await expect(
        panel(expiredPage).getByRole("article", {
          name: `Despesa ${seededExpense.category}`,
          exact: true,
        }),
      ).toHaveCount(0);
      await expect(panel(expiredPage)).not.toContainText(category);
      const denied = await request.post(
        env.apiUrl + "/api/v2/particular/despesas",
        {
          headers: expired.headers,
          data: {
            commandId: randomUUID(),
            amountCents: 100,
            occurrenceDate: "2026-10-01",
            category: "Bloqueada",
            description: "Sem direito vigente",
          },
        },
      );
      expect(denied.status()).toBe(403);
      expect((await denied.json()).codigo).toBe("FINANCEIRO_BLOQUEADO");
      const settled = await request.post(
        env.apiUrl +
          `/api/v2/particular/despesas/${seededExpense.id}/marcar-paga`,
        { headers: expired.headers, data: { commandId: randomUUID() } },
      );
      expect(settled.status()).toBe(200);
      expect((await settled.json()).status).toBe("Paid");
      await expiredPage.screenshot({
        path: testInfo.outputPath(`expense-expired-${width}.png`),
        fullPage: true,
        animations: "disabled",
      });
    } finally {
      await expiredContext.close();
    }
  });
}
