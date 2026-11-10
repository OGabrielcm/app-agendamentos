import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const owner = {
  id: "00000000-0000-0000-0000-0000000000a1",
  nome: "Ana Profissional",
  email: "ana@synthetic.invalid",
  habilitada: true,
  gerenciaContas: false,
  convitePendente: false,
  cadastroPendente: false,
};

test("administrador libera e anula o plano pago de uma conta", async ({
  page,
}) => {
  const cycles: Record<string, unknown>[] = [];
  const posts: { path: string; body: Record<string, string> }[] = [];
  const base = `/api/v2/administracao/contas/${owner.id}/ciclos-pagos`;
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Admin sintético",
          gerenciaContas: true,
        },
      });
    if (path === "/api/contas")
      return respond(route, { contas: [owner], total: 1 });
    if (path === base && route.request().method() === "GET") {
      const active = cycles.find((c) => !c.annulment) as
        | { id: string }
        | undefined;
      return respond(route, {
        userId: owner.id,
        userName: owner.nome,
        email: owner.email,
        evaluatedAtUtc: new Date().toISOString(),
        activeCycleId: active?.id ?? null,
        items: cycles,
        hasMore: false,
      });
    }
    if (path === base && route.request().method() === "POST") {
      const body = route.request().postDataJSON();
      posts.push({ path, body });
      const cycle = {
        id: "00000000-0000-0000-0000-0000000000c1",
        userId: owner.id,
        startsAtUtc: body.startsAtUtc,
        endsAtUtc: body.endsAtUtc,
        origin: "ApprovedPayment",
        recordedAtUtc: body.startsAtUtc,
        annulment: null,
      };
      cycles.push(cycle);
      return respond(route, cycle);
    }
    if (path.endsWith("/anulacao")) {
      const body = route.request().postDataJSON();
      posts.push({ path, body });
      cycles[0] = {
        ...cycles[0],
        annulment: {
          annulledAtUtc: new Date().toISOString(),
          reason: body.reason,
        },
      };
      return respond(route, cycles[0]);
    }
    return undefined;
  });
  await page.goto("/#/contas");
  await page.getByRole("button", { name: "Plano de Ana Profissional" }).click();
  const dialog = page.getByRole("dialog", {
    name: "Plano de Ana Profissional",
  });
  await expect(
    dialog.getByText("Plano grátis: nenhum ciclo pago vigente."),
  ).toBeVisible();
  await dialog.getByLabel("Referência do pagamento").fill("PIX-E2E-0001");
  await dialog.getByRole("button", { name: "Liberar plano pago" }).click();
  await expect(
    dialog.getByText("Plano pago liberado para esta conta."),
  ).toBeVisible();
  await expect(dialog.getByText(/^Plano pago até/)).toBeVisible();

  const register = posts[0].body;
  expect(register.evidenceReference).toBe("PIX-E2E-0001");
  expect(register.commandId).toMatch(/^[0-9a-f-]{36}$/);
  const days =
    (Date.parse(register.endsAtUtc) - Date.parse(register.startsAtUtc)) /
    86400000;
  expect(days).toBeGreaterThanOrEqual(27);
  expect(days).toBeLessThanOrEqual(32);

  await dialog.getByRole("button", { name: "Anular" }).click();
  await dialog.getByLabel("Motivo").fill("Pagamento devolvido ao cliente");
  await dialog.getByRole("button", { name: "Anular ciclo" }).click();
  await expect(
    dialog.getByText("Plano grátis: nenhum ciclo pago vigente."),
  ).toBeVisible();
  expect(posts[1].path).toBe(
    `${base}/00000000-0000-0000-0000-0000000000c1/anulacao`,
  );
  expect(posts[1].body.reason).toBe("Pagamento devolvido ao cliente");
});

test("profissional no plano grátis vê como assinar", async ({ page }) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/v2/particular/direitos"
      ? respond(route, {
          state: "Free",
          paidCycle: null,
          monthlyBookingLimit: 30,
        })
      : undefined,
  );
  await page.goto("/#/conta?aba=pagamentos");
  const subscribe = page.getByRole("link", { name: "Quero assinar" });
  await expect(subscribe).toBeVisible();
  await expect(subscribe).toHaveAttribute(
    "href",
    /^mailto:contato@atendaly\.com\?subject=/,
  );
});
