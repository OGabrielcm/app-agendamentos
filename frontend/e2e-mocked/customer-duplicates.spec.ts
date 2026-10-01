import { test, expect, type Page, type Route } from "@playwright/test";

const ana = {
  id: "00000000-0000-0000-0000-000000000101",
  name: "Ana Sintética Particular",
  email: "ana@example.test",
  mobile: "85999990000",
  active: true,
};
const inactive = {
  ...ana,
  id: "00000000-0000-0000-0000-000000000102",
  name: "Bia Sintética Particular",
  email: "bia@example.test",
  active: false,
};
const companyA = "00000000-0000-0000-0000-000000000201";
const companyB = "00000000-0000-0000-0000-000000000202";
const companyCustomer = {
  ...ana,
  id: "00000000-0000-0000-0000-000000000103",
  name: "Ana Sintética Empresa A",
};
const companyPath = (id: string) => `/api/v2/empresas/${id}/clientes`;
const personalPath = "/api/v2/particular/clientes";

function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

async function mockApp(
  page: Page,
  customers: (route: Route, path: string) => Promise<void>,
) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session") {
      await respond(route, {
        accessToken: "synthetic-session-only",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta Sintética",
        },
      });
    } else if (path === "/api/v2/empresas") {
      await respond(
        route,
        [
          { id: companyA, nome: "Empresa Sintética A" },
          { id: companyB, nome: "Empresa Sintética B" },
        ].map((company) => ({
          ...company,
          assinaturaAtiva: true,
          pilotoAtivo: false,
          operacaoHabilitada: true,
          modoCatalogo: "Centralizado",
        })),
      );
    } else if (path.endsWith("/clientes")) {
      await customers(route, path);
    } else if (path.endsWith("/servicos")) {
      await respond(route, []);
    } else if (path.endsWith("/servicos/acesso")) {
      await respond(route, {
        mode: "Centralizado",
        canCreate: true,
        canManageAny: true,
        canChangeMode: false,
      });
    } else {
      throw new Error(`Endpoint não previsto no teste: ${path}`);
    }
  });
  await page.goto("/#/atuacao");
  await expect(
    page.getByRole("heading", { name: "Atuação", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("combobox", { name: "Atuação", exact: true }),
  ).toBeVisible();
}

async function fillContact(page: Page) {
  await page.getByLabel("Nome do cliente").fill("Novo Cliente Sintético");
  await page.getByLabel("E-mail do cliente").fill("ANA@EXAMPLE.TEST");
  await page.getByLabel("Celular do cliente").fill(ana.mobile);
}

for (const viewport of [
  { width: 1440, height: 1000 },
  { width: 390, height: 844 },
]) {
  test(`aviso, foco de revisão e cadastro sem bloqueio em ${viewport.width}px`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize(viewport);
    const submissions: unknown[] = [];
    const originalCustomers = [ana, inactive];
    await mockApp(page, async (route, path) => {
      expect(path).toBe(personalPath);
      if (route.request().method() === "POST") {
        submissions.push(route.request().postDataJSON());
        await respond(route, { ...ana, id: "novo-cliente-sintetico" }, 201);
      } else {
        await respond(route, originalCustomers);
      }
    });
    await expect(page.getByText(ana.name, { exact: true })).toBeVisible();
    await fillContact(page);
    const warning = page.locator("#customer-duplicate-warning");
    await expect(warning).toHaveAttribute("role", "status");
    await expect(warning).toHaveAttribute("aria-live", "polite");
    await expect(warning).toContainText("Possível cadastro duplicado");
    await expect(warning).toContainText("coincidência de e-mail e celular");
    await expect(warning).toContainText("Cadastro inativo");
    await expect(warning).toContainText("cadastros visíveis deste contexto");
    await expect(page.getByLabel("E-mail do cliente")).toHaveAttribute(
      "aria-describedby",
      "customer-duplicate-warning",
    );
    expect(submissions).toHaveLength(0);
    await page.screenshot({
      path: testInfo.outputPath("warning.png"),
      fullPage: true,
    });
    await page
      .getByRole("button", { name: "Revisar os clientes neste contexto" })
      .click();
    await expect(page.locator("#visible-context-customers")).toBeFocused();
    await expect(page).toHaveURL(/#\/atuacao$/);
    await page
      .getByRole("button", { name: "Continuar com novo cadastro" })
      .click();
    await expect.poll(() => submissions.length).toBe(1);
    expect(submissions[0]).toEqual({
      name: "Novo Cliente Sintético",
      email: "ANA@EXAMPLE.TEST",
      mobile: ana.mobile,
    });
    await expect(
      page.getByText("Cliente cadastrado neste contexto."),
    ).toBeVisible();
    await expect(warning).toBeEmpty();
    await expect(page.getByText(ana.name, { exact: true })).toBeVisible();
    await expect(page.getByText(inactive.name, { exact: true })).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Cadastrar cliente", exact: true }),
    ).toBeEnabled();
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true);
  });
}

test("troca de contexto oculta dados anteriores e ignora resposta atrasada", async ({
  page,
}) => {
  const started = gate();
  const release = gate();
  const completed = gate();
  await mockApp(page, async (route, path) => {
    if (path === personalPath) {
      await respond(route, [ana]);
    } else if (path === companyPath(companyA)) {
      started.resolve();
      await release.promise;
      try {
        await respond(route, [companyCustomer]);
      } finally {
        completed.resolve();
      }
    } else {
      expect(path).toBe(companyPath(companyB));
      await respond(route, []);
    }
  });
  await fillContact(page);
  const warning = page.locator("#customer-duplicate-warning");
  await expect(warning).toContainText(ana.name);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companyA);
  await started.promise;
  await expect(warning).toBeEmpty();
  await expect(page.getByText(ana.name, { exact: true })).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companyB);
  await expect(
    page.getByText("Nenhum cliente cadastrado neste contexto."),
  ).toBeVisible();
  release.resolve();
  await completed.promise;
  await expect(warning).toBeEmpty();
  await expect(
    page.getByText(companyCustomer.name, { exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cadastrar cliente", exact: true }),
  ).toBeEnabled();
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption("personal");
  await expect(warning).toContainText(ana.name);
  await page.getByLabel("E-mail do cliente").fill("outra@example.test");
  await page.getByLabel("Celular do cliente").fill("outro-contato");
  await expect(warning).toBeEmpty();
});

test("erro e carregamento descartam sugestões, e recuperação usa o contexto atual", async ({
  page,
}) => {
  let companyQueries = 0;
  const retryStarted = gate();
  const retryRelease = gate();
  await mockApp(page, async (route, path) => {
    if (path === personalPath) {
      await respond(route, [ana]);
    } else {
      expect(path).toBe(companyPath(companyA));
      companyQueries += 1;
      if (companyQueries === 1) {
        await respond(route, { mensagem: "Falha sintética de consulta" }, 500);
      } else {
        retryStarted.resolve();
        await retryRelease.promise;
        await respond(route, [companyCustomer]);
      }
    }
  });
  await fillContact(page);
  const warning = page.locator("#customer-duplicate-warning");
  await expect(warning).toContainText(ana.name);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companyA);
  await expect(page.getByRole("alert")).toContainText(
    "Falha sintética de consulta",
  );
  await expect(warning).toBeEmpty();
  await expect(
    page.getByRole("button", { name: "Cadastrar cliente", exact: true }),
  ).toBeEnabled();
  await page
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  await retryStarted.promise;
  await expect(warning).toBeEmpty();
  await expect(page.getByRole("alert")).toHaveCount(0);
  retryRelease.resolve();
  await expect(warning).toContainText(companyCustomer.name);
  await expect(warning).not.toContainText(ana.name);
});
