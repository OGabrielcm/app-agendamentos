import { test, expect, type Page, type Route } from "@playwright/test";
import { readFile } from "node:fs/promises";

const endpoint = "/api/v2/minha-conta/exportacao";
const accountA = {
  id: "00000000-0000-0000-0000-000000000801",
  nome: "Conta Sintética A",
};
const accountB = {
  id: "00000000-0000-0000-0000-000000000802",
  nome: "Conta Sintética B",
};
const exported = {
  schemaVersion: 1,
  exportedAtUtc: "2026-10-01T12:00:00Z",
  scope: "personal-basic",
  profile: {
    ...accountA,
    email: "conta-a@example.test",
    emailConfirmed: false,
  },
  settings: {
    timeZoneId: "America/Fortaleza",
    cancellationNoticeHours: 12,
    usesDefaultNoticeHours: true,
  },
  customers: [
    {
      id: "00000000-0000-0000-0000-000000000811",
      name: "Cliente Sintético Inativo",
      email: "cliente@example.test",
      mobile: "85999990000",
      active: false,
    },
  ],
  services: [
    {
      id: "00000000-0000-0000-0000-000000000812",
      name: "Serviço Sintético Inativo",
      durationMinutes: 30,
      price: 45.5,
      active: false,
    },
  ],
  bookings: [
    {
      id: "00000000-0000-0000-0000-000000000813",
      customerId: "00000000-0000-0000-0000-000000000811",
      serviceId: "00000000-0000-0000-0000-000000000812",
      date: "2024-01-01",
      startTime: "09:00",
      status: "Cancelado",
      price: 45.5,
      durationMinutes: 30,
      cancellationNote: "Nota sintética histórica",
    },
  ],
  proposals: [
    {
      id: "00000000-0000-0000-0000-000000000814",
      bookingId: "00000000-0000-0000-0000-000000000813",
      status: "Declined",
    },
  ],
};

type BlobLog = {
  created: { url: string; type: string }[];
  revoked: string[];
};

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}

async function watchBlobUrls(page: Page) {
  await page.addInitScript(() => {
    const log: BlobLog = { created: [], revoked: [] };
    Object.assign(window, { exportBlobLog: log });
    const create = URL.createObjectURL.bind(URL);
    const revoke = URL.revokeObjectURL.bind(URL);
    URL.createObjectURL = (value) => {
      const url = create(value);
      log.created.push({ url, type: value instanceof Blob ? value.type : "" });
      return url;
    };
    URL.revokeObjectURL = (url) => {
      log.revoked.push(url);
      revoke(url);
    };
  });
}

function blobLog(page: Page) {
  return page.evaluate(
    () => (window as unknown as { exportBlobLog: BlobLog }).exportBlobLog,
  );
}

async function mockAccount(
  page: Page,
  exportResponse: (route: Route) => Promise<void>,
) {
  await watchBlobUrls(page);
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    const session = (account: typeof accountA) => ({
      accessToken: `synthetic-session-${account.id}`,
      expiresAt: new Date(Date.now() + 3600000).toISOString(),
      usuario: account,
    });
    if (path === "/api/auth/session") {
      await respond(route, session(accountA));
    } else if (path === endpoint) {
      expect(route.request().method()).toBe("GET");
      expect(new URL(route.request().url()).search).toBe("");
      await exportResponse(route);
    } else if (path === "/api/auth/logout") {
      await route.fulfill({ status: 204 });
    } else if (path === "/api/auth/login") {
      await respond(route, session(accountB));
    } else if (path === "/api/acesso/recursos") {
      await respond(route, { cadastro: false, recuperacaoSenha: false });
    } else {
      throw new Error(`Endpoint não previsto no teste: ${path}`);
    }
  });
  await page.goto("/#/conta");
  await expect(
    page.getByRole("heading", { name: "Minha conta" }),
  ).toBeVisible();
}

for (const width of [1440, 390]) {
  test(`exporta JSON pessoal completo por clique explícito em ${width}px`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    let requests = 0;
    await mockAccount(page, async (route) => {
      requests += 1;
      expect(route.request().headers().authorization).toBe(
        `Bearer synthetic-session-${accountA.id}`,
      );
      await respond(route, exported);
    });
    const button = page.getByRole("button", {
      name: "Baixar meus dados pessoais",
    });
    await expect(button).toBeEnabled();
    expect(requests).toBe(0);
    expect((await blobLog(page)).created).toHaveLength(0);
    await expect(
      page.getByText(
        "O arquivo contém os contatos dos seus clientes. Guarde-o em segurança.",
      ),
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Alterar senha" }),
    ).toBeEnabled();
    await page.screenshot({
      path: testInfo.outputPath("personal-export.png"),
      fullPage: true,
      animations: "disabled",
    });
    for (let attempt = 0; attempt < 2; attempt += 1) {
      const downloadEvent = page.waitForEvent("download");
      await button.click();
      const download = await downloadEvent;
      expect(download.suggestedFilename()).toBe("dados-pessoais-agenda.json");
      const filename = testInfo.outputPath(`personal-export-${attempt}.json`);
      await download.saveAs(filename);
      const contents = JSON.parse(await readFile(filename, "utf8"));
      expect(contents).toEqual(exported);
      expect(contents.profile.emailConfirmed).toBe(false);
      expect(contents.customers[0].active).toBe(false);
      expect(contents.bookings[0].date).toBe("2024-01-01");
      await expect(button).toBeEnabled();
      const log = await blobLog(page);
      expect(log.created).toHaveLength(attempt + 1);
      expect(log.revoked).toEqual(log.created.map(({ url }) => url));
      expect(log.created[attempt].type).toBe("application/json");
    }
    expect(requests).toBe(2);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true);
  });
}

test("falhas não baixam arquivo e permitem nova tentativa sem afetar a senha", async ({
  page,
}) => {
  const downloads: string[] = [];
  page.on("download", (download) =>
    downloads.push(download.suggestedFilename()),
  );
  let requests = 0;
  const failures = [
    { status: 413, mensagem: "Exportação sintética excede o limite" },
    { status: 409, mensagem: "Dados sintéticos inconsistentes" },
    { status: 500, mensagem: "Falha sintética temporária" },
  ];
  await mockAccount(page, async (route) => {
    const failure = failures[requests++];
    await respond(route, failure ?? exported, failure?.status ?? 200);
  });
  const button = page.getByRole("button", {
    name: "Baixar meus dados pessoais",
  });
  for (const failure of failures) {
    await button.click();
    await expect(page.getByRole("alert")).toContainText(failure.mensagem);
    await expect(button).toBeEnabled();
    await expect(
      page.getByRole("button", { name: "Alterar senha" }),
    ).toBeEnabled();
    expect((await blobLog(page)).created).toHaveLength(0);
    expect(downloads).toEqual([]);
  }
  const downloadEvent = page.waitForEvent("download");
  await button.click();
  await downloadEvent;
  await expect(page.getByRole("alert")).toHaveCount(0);
  expect(downloads).toEqual(["dados-pessoais-agenda.json"]);
});

test("resposta atrasada após logout e troca de conta não cria Blob nem download", async ({
  page,
}, testInfo) => {
  const started = gate();
  const release = gate();
  const completed = gate();
  const downloads: string[] = [];
  page.on("download", (download) =>
    downloads.push(download.suggestedFilename()),
  );
  let requests = 0;
  const exportedB = {
    ...exported,
    profile: {
      ...exported.profile,
      ...accountB,
      email: "conta-b@example.test",
    },
  };
  await mockAccount(page, async (route) => {
    requests += 1;
    if (requests === 1) {
      started.resolve();
      await release.promise;
      try {
        await respond(route, exported);
      } finally {
        completed.resolve();
      }
    } else {
      expect(route.request().headers().authorization).toBe(
        `Bearer synthetic-session-${accountB.id}`,
      );
      await respond(route, exportedB);
    }
  });
  await page
    .getByRole("button", { name: "Baixar meus dados pessoais" })
    .click();
  await started.promise;
  await expect(
    page.getByRole("button", { name: "Baixar meus dados pessoais" }),
  ).toBeDisabled();
  await expect(
    page.getByRole("button", { name: "Alterar senha" }),
  ).toBeEnabled();
  await expect(page.getByRole("status")).toContainText(
    "Preparando seus dados pessoais.",
  );
  await page.getByRole("button", { name: "Sair", exact: true }).click();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await page.getByLabel("E-mail", { exact: true }).fill("conta-b@example.test");
  await page
    .getByLabel("Senha", { exact: true })
    .fill("SenhaSomenteSintetica1!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(
    page.getByRole("heading", { name: "Minha conta" }),
  ).toBeVisible();
  await expect(page.getByText(accountB.nome)).toHaveCount(2);
  release.resolve();
  await completed.promise;
  expect((await blobLog(page)).created).toHaveLength(0);
  expect(downloads).toEqual([]);
  const downloadEvent = page.waitForEvent("download");
  await page
    .getByRole("button", { name: "Baixar meus dados pessoais" })
    .click();
  const download = await downloadEvent;
  const filename = testInfo.outputPath("account-b-export.json");
  await download.saveAs(filename);
  expect(JSON.parse(await readFile(filename, "utf8"))).toEqual(exportedB);
  expect((await blobLog(page)).created).toHaveLength(1);
  expect(downloads).toEqual(["dados-pessoais-agenda.json"]);
});
