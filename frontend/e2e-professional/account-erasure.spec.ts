import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const owner = {
  id: "00000000-0000-0000-0000-0000000000b1",
  nome: "Bia Profissional",
  email: "bia@synthetic.invalid",
  habilitada: true,
  gerenciaContas: false,
  convitePendente: false,
  cadastroPendente: false,
};
const base = `/api/v2/administracao/contas/${owner.id}/exclusao`;

const session = {
  accessToken: "synthetic-interface-session",
  expiresAt: new Date(Date.now() + 3600000).toISOString(),
  usuario: {
    id: "00000000-0000-0000-0000-000000000001",
    nome: "Admin sintético",
    gerenciaContas: true,
  },
};

function preview(overrides: Record<string, unknown> = {}) {
  return {
    userId: owner.id,
    userName: owner.nome,
    email: owner.email,
    evaluatedAtUtc: new Date().toISOString(),
    erased: false,
    activePaidCycleEndsAtUtc: new Date(Date.now() + 86400000).toISOString(),
    deleted: [
      { category: "reservas", count: 12 },
      { category: "clientes", count: 5 },
      { category: "despesas", count: 0 },
    ],
    kept: [{ category: "ciclos_pagos", count: 2 }],
    blockers: [],
    ...overrides,
  };
}

test("administrador exclui uma conta pessoal e copia a resposta ao pedido", async ({
  page,
}) => {
  const posts: Record<string, unknown>[] = [];
  let erased = false;
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session") return respond(route, session);
    if (path === "/api/contas")
      return respond(route, {
        contas: [
          erased
            ? {
                ...owner,
                nome: "Conta excluída",
                email: `excluida-x@conta-excluida.invalid`,
                habilitada: false,
              }
            : owner,
        ],
        total: 1,
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Sao_Paulo" });
    if (path === `${base}/previa`) return respond(route, preview());
    if (path === base && route.request().method() === "POST") {
      const body = route.request().postDataJSON();
      posts.push(body);
      erased = true;
      return respond(route, {
        userId: owner.id,
        commandId: body.commandId,
        requestedOn: body.requestedOn,
        completedAtUtc: new Date().toISOString(),
        requesterEmail: owner.email,
        delayReason: null,
        deleted: preview().deleted,
        kept: preview().kept,
      });
    }
    return undefined;
  });
  await page.goto("/#/contas");
  await page
    .getByRole("button", { name: "Excluir conta de Bia Profissional" })
    .click();
  const dialog = page.getByRole("dialog", {
    name: "Excluir conta de Bia Profissional",
  });
  await expect(dialog.getByText("Atendimentos: 12")).toBeVisible();
  await expect(dialog.getByText("Despesas: 0")).toHaveCount(0);
  await expect(dialog.getByText("Períodos do plano pago: 2")).toBeVisible();

  const submit = dialog.getByRole("button", { name: "Excluir conta" });
  await expect(submit).toBeDisabled();
  await dialog.getByLabel("E-mail da conta").fill("BIA@synthetic.invalid");
  await dialog.getByLabel("Digite EXCLUIR para confirmar").fill("EXCLUIR");
  await expect(submit).toBeDisabled();
  await dialog
    .getByLabel(/plano pago vigente. Já tratei a devolução proporcional/)
    .check();
  await expect(submit).toBeEnabled();
  await submit.click();

  await expect(dialog.getByText(/^Conta excluída\./)).toBeVisible();
  const reply = dialog.getByLabel("Resposta ao pedido");
  await expect(reply).toHaveValue(/Atendimentos: 12/);
  await expect(reply).toHaveValue(/Períodos do plano pago: 2/);
  expect(posts).toHaveLength(1);
  expect(posts[0].commandId).toMatch(/^[0-9a-f-]{36}$/);
  expect(posts[0].emailConfirmation).toBe("BIA@synthetic.invalid");
  expect(posts[0].paidCycleRefundHandled).toBe(true);
  expect(posts[0].requestedOn).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  expect(posts[0]).not.toHaveProperty("delayReason");

  await dialog.getByRole("button", { name: "Concluir" }).click();
  await expect(page.getByText("Conta excluída").first()).toBeVisible();
  await expect(
    page.getByRole("button", { name: /Excluir conta de/ }),
  ).toHaveCount(0);
});

test("impedimentos aparecem e o formulário não é oferecido", async ({
  page,
}) => {
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session") return respond(route, session);
    if (path === "/api/contas")
      return respond(route, { contas: [owner], total: 1 });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Sao_Paulo" });
    if (path === `${base}/previa`)
      return respond(
        route,
        preview({
          blockers: [
            {
              code: "ATENDIMENTOS_FUTUROS",
              message:
                "A conta tem atendimentos futuros. Peça para cancelá-los ou concluí-los antes.",
            },
          ],
        }),
      );
    return undefined;
  });
  await page.goto("/#/contas");
  await page
    .getByRole("button", { name: "Excluir conta de Bia Profissional" })
    .click();
  const dialog = page.getByRole("dialog", {
    name: "Excluir conta de Bia Profissional",
  });
  await expect(dialog.getByText(/atendimentos futuros/)).toBeVisible();
  await expect(dialog.getByLabel("E-mail da conta")).toHaveCount(0);
});

test("pedido atrasado pede o motivo e o envia", async ({ page }) => {
  const posts: Record<string, unknown>[] = [];
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session") return respond(route, session);
    if (path === "/api/contas")
      return respond(route, { contas: [owner], total: 1 });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Sao_Paulo" });
    if (path === `${base}/previa`)
      return respond(route, preview({ activePaidCycleEndsAtUtc: null }));
    if (path === base && route.request().method() === "POST") {
      const body = route.request().postDataJSON();
      posts.push(body);
      return respond(route, {
        userId: owner.id,
        commandId: body.commandId,
        requestedOn: body.requestedOn,
        completedAtUtc: new Date().toISOString(),
        requesterEmail: owner.email,
        delayReason: body.delayReason,
        deleted: [],
        kept: [],
      });
    }
    return undefined;
  });
  await page.goto("/#/contas");
  await page
    .getByRole("button", { name: "Excluir conta de Bia Profissional" })
    .click();
  const dialog = page.getByRole("dialog", {
    name: "Excluir conta de Bia Profissional",
  });
  const late = new Date(Date.now() - 20 * 86400000).toISOString().slice(0, 10);
  await dialog.getByLabel("Data do pedido").fill(late);
  await dialog.getByLabel("E-mail da conta").fill(owner.email);
  await dialog.getByLabel("Digite EXCLUIR para confirmar").fill("EXCLUIR");
  const submit = dialog.getByRole("button", { name: "Excluir conta" });
  await expect(submit).toBeDisabled();
  await dialog
    .getByLabel(/Motivo do atraso/)
    .fill("Pedido chegou na caixa de spam");
  await submit.click();
  await expect(dialog.getByText(/^Conta excluída\./)).toBeVisible();
  expect(posts[0].delayReason).toBe("Pedido chegou na caixa de spam");
  expect(posts[0].requestedOn).toBe(late);
});
