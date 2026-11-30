import { test, expect, type Page, type Route } from "@playwright/test";
import type {
  ManualReceipt,
  ReceiptPreview,
} from "../src/features/financeiro/manualReceipts";

const actor = {
  id: "00000000-0000-0000-0000-000000000701",
  nome: "Recebedor sintético F1",
};
const bookingId = "00000000-0000-0000-0000-000000000702";
const companyId = "00000000-0000-0000-0000-000000000703";
const listPath = "/api/v2/financeiro/recebimentos/atendimentos";
const receiptPath = `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`;
const commandPath = "/api/v2/financeiro/recebimentos/comandos/";

function preview(overrides: Partial<ReceiptPreview> = {}): ReceiptPreview {
  return {
    bookingId,
    companyId: null,
    personalOwnerId: actor.id,
    status: "Pending",
    customerId: "00000000-0000-0000-0000-000000000704",
    customerName: "Cliente sintético F1",
    serviceId: "00000000-0000-0000-0000-000000000705",
    serviceName: "Serviço conservado F1",
    professionalId: actor.id,
    professionalName: actor.nome,
    priceCents: 5537,
    currency: "BRL",
    snapshotState: "Personal",
    attributionNeedsReview: false,
    receivers: [
      {
        receiverKind: "Personal",
        receiverUserId: actor.id,
        receiverName: actor.nome,
        canConfirm: true,
        blockingReasons: [],
      },
    ],
    receipt: null,
    blockingReasons: [],
    ...overrides,
  };
}

function receipt(): ManualReceipt {
  return {
    id: "00000000-0000-0000-0000-000000000706",
    bookingId,
    receiverKind: "Personal",
    receiverUserId: actor.id,
    receiverName: actor.nome,
    priceCents: 5537,
    currency: "BRL",
    confirmedAtUtc: "2026-10-07T12:34:56Z",
  };
}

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

type RecordedRequest = { method: string; path: string; body: unknown };
const diagnostics = new WeakMap<
  Page,
  {
    requests: RecordedRequest[];
    errors: string[];
    consoleErrors: string[];
    assets: { path: string; status?: number; error?: string }[];
  }
>();

test.afterEach(async ({ page }, testInfo) => {
  if (testInfo.status === testInfo.expectedStatus) return;
  const details = diagnostics.get(page);
  if (details)
    await testInfo.attach("manual-receipts-browser-diagnostics", {
      body: JSON.stringify(details, null, 2),
      contentType: "application/json",
    });
});
type Handlers = {
  preview?: (route: Route) => Promise<void>;
  confirm?: (route: Route) => Promise<void>;
  command?: (route: Route, id: string) => Promise<void>;
  items?: () => ReceiptPreview[];
  ignoreAbort?: boolean;
};

async function app(page: Page, handlers: Handlers = {}) {
  const requests: RecordedRequest[] = [];
  const errors: string[] = [];
  const consoleErrors: string[] = [];
  const assets: { path: string; status?: number; error?: string }[] = [];
  diagnostics.set(page, { requests, errors, consoleErrors, assets });
  let confirmed: ManualReceipt | null = null;
  page.on("pageerror", (error) => errors.push(error.message));
  page.on("console", (entry) => {
    if (entry.type() === "error") consoleErrors.push(entry.text());
  });
  page.on("response", (response) => {
    const path = new URL(response.url()).pathname;
    if (!path.startsWith("/api/") && response.status() >= 400)
      assets.push({ path, status: response.status() });
  });
  page.on("requestfailed", (request) => {
    const path = new URL(request.url()).pathname;
    if (!path.startsWith("/api/"))
      assets.push({ path, error: request.failure()?.errorText });
  });
  if (handlers.ignoreAbort)
    await page.addInitScript(() => {
      const original = window.fetch.bind(window);
      window.fetch = (input, options) => {
        const path = new URL(
          input instanceof Request ? input.url : String(input),
          location.href,
        ).pathname;
        return original(
          input,
          path.includes("/recebimento")
            ? { ...options, signal: undefined }
            : options,
        );
      };
    });
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    const method = request.method();
    requests.push({ method, path, body: request.postDataJSON() });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-f1-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: actor,
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas")
      return respond(route, [
        { id: companyId, nome: "Empresa sintética F1", acesso: "Atendente" },
      ]);
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Manaus" });
    if (path.endsWith("/direitos"))
      return respond(route, {
        context: path.includes("/empresas/") ? "Company" : "Personal",
        state: "Paid",
        evaluatedAtUtc: "2026-10-07T12:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: 5,
        canCreateBookings: false,
        canCreateInvitations: false,
        canCreateFinancialEntries: true,
        canReadFinancialHistory: false,
        canExportFinancialData: false,
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: [],
        benefitFromCompanyId: null,
      });
    if (path === listPath)
      return respond(route, {
        context: url.searchParams.get("context"),
        companyId: url.searchParams.get("companyId"),
        items:
          url.searchParams.get("context") === "Personal"
            ? handlers.items?.() || [preview({ receipt: confirmed })]
            : [],
        nextCursor: null,
      });
    if (path === receiptPath && method === "GET")
      return handlers.preview
        ? handlers.preview(route)
        : respond(route, preview({ receipt: confirmed }));
    if (path === receiptPath && method === "POST") {
      if (handlers.confirm) return handlers.confirm(route);
      confirmed = receipt();
      return respond(route, confirmed, 201);
    }
    if (path.startsWith(commandPath)) {
      const id = path.slice(commandPath.length);
      return handlers.command
        ? handlers.command(route, id)
        : respond(route, {
            commandId: id,
            state: confirmed ? "Confirmed" : "NotFound",
            receipt: confirmed,
          });
    }
    return respond(route, []);
  });
  await page.goto("/#/financeiro");
  await expect(panel(page)).toBeVisible();
  return { requests, errors };
}

function panel(page: Page) {
  return page.getByRole("region", {
    name: "Recebimentos manuais",
    exact: true,
  });
}

function dialog(page: Page) {
  return page.getByRole("dialog", {
    name: "Confirmar recebimento manual",
    exact: true,
  });
}

async function choose(page: Page) {
  await panel(page)
    .getByRole("button", { name: "Consultar recebimento", exact: true })
    .click();
  await expect(
    dialog(page).getByRole("combobox", {
      name: "Quem recebeu e onde",
      exact: true,
    }),
  ).toBeEnabled();
  await dialog(page)
    .getByRole("combobox", { name: "Quem recebeu e onde", exact: true })
    .selectOption(`Personal:${actor.id}`);
}

function confirmation(page: Page) {
  return dialog(page).getByRole("button", {
    name: "Confirmar que recebi o valor integral",
    exact: true,
  });
}

function posts(requests: RecordedRequest[]) {
  return requests.filter(
    (item) => item.method === "POST" && item.path === receiptPath,
  );
}

for (const width of [1440, 390]) {
  test(`confirmação integral explícita com recebedor e captura em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const log = await app(page);
    await panel(page)
      .getByRole("button", { name: "Consultar recebimento", exact: true })
      .click();
    await expect(dialog(page)).toContainText("Cliente: Cliente sintético F1.");
    await expect(dialog(page)).toContainText("Serviço: Serviço conservado F1.");
    await expect(dialog(page)).toContainText(
      /Valor integral capturado: R\$\s*55,37/,
    );
    await expect(confirmation(page)).toBeDisabled();
    await expect(dialog(page).getByRole("combobox")).toHaveValue("");
    await dialog(page)
      .getByRole("combobox")
      .selectOption(`Personal:${actor.id}`);
    await expect(dialog(page)).toContainText(
      `Recebedor: ${actor.nome} · Recebimento particular.`,
    );
    await confirmation(page).click();
    await expect(
      panel(page).getByRole("heading", {
        name: "Recebimento manual declarado",
        exact: true,
      }),
    ).toBeVisible();
    await expect(panel(page)).toContainText(
      "Declarado por Recebedor sintético F1",
    );
    await expect(panel(page)).toContainText(
      "Registrado em 07/10/2026, 08:34 (fuso America/Manaus).",
    );
    await expect(panel(page)).toContainText("Atendimento concluído");
    expect(posts(log.requests)).toHaveLength(1);
    expect(posts(log.requests)[0].body).toEqual({
      commandId: expect.any(String),
      receiverKind: "Personal",
      receiverUserId: actor.id,
      expectedPriceCents: 5537,
      expectedCustomerId: preview().customerId,
      expectedCustomerName: preview().customerName,
      expectedServiceId: preview().serviceId,
      expectedServiceName: preview().serviceName,
    });
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    expect(log.errors).toEqual([]);
  });
}

for (const failure of [
  "rede",
  "500",
  "resposta ilegível",
  "estrutura inválida",
  "recebedor divergente",
]) {
  test(`resposta incerta por ${failure} consulta chave sem reenviar`, async ({
    page,
  }) => {
    const log = await app(page, {
      confirm: (route) =>
        failure === "rede"
          ? route.abort("failed")
          : failure === "500"
            ? respond(route, { mensagem: "Falha sintética" }, 500)
            : failure === "recebedor divergente"
              ? respond(route, { ...receipt(), receiverUserId: companyId }, 201)
              : failure === "estrutura inválida"
                ? respond(route, { bookingId }, 201)
                : route.fulfill({
                    status: 201,
                    contentType: "application/json",
                    body: "{",
                  }),
      command: (route, id) =>
        respond(route, {
          commandId: id,
          state: "Confirmed",
          receipt: receipt(),
        }),
    });
    await choose(page);
    await confirmation(page).click();
    await expect(dialog(page).getByRole("alert")).toContainText(
      "Não conseguimos confirmar o resultado",
    );
    await expect(confirmation(page)).toBeDisabled();
    const saved = await page.evaluate(() =>
      Object.fromEntries(Object.entries(sessionStorage)),
    );
    const command = JSON.parse(Object.values(saved)[0]);
    expect(Object.keys(command).sort()).toEqual([
      "bookingId",
      "commandId",
      "contextCompanyId",
      "payloadHash",
      "receiverKind",
    ]);
    expect(command.payloadHash).toMatch(/^[0-9a-f]{64}$/);
    await dialog(page)
      .getByRole("button", {
        name: "Conferir resultado antes de repetir",
        exact: true,
      })
      .click();
    await expect(
      panel(page).getByRole("heading", {
        name: "Recebimento manual declarado",
        exact: true,
      }),
    ).toBeVisible();
    expect(posts(log.requests)).toHaveLength(1);
    expect(log.errors).toEqual([]);
  });
}

for (const stage of ["command", "fresh"]) {
  test(`resultado incompleto em ${stage} conserva chave e bloqueio sem quebrar a tela`, async ({
    page,
  }) => {
    let submitted = false;
    const log = await app(page, {
      confirm: (route) => {
        submitted = true;
        return route.abort("failed");
      },
      preview: (route) =>
        respond(
          route,
          preview({
            receipt:
              stage === "fresh" && submitted
                ? ({ bookingId } as ManualReceipt)
                : null,
          }),
        ),
      command: (route, id) =>
        respond(route, {
          commandId: id,
          state: stage === "command" ? "Confirmed" : "NotFound",
          receipt: stage === "command" ? { bookingId } : null,
        }),
    });
    await choose(page);
    await confirmation(page).click();
    await dialog(page)
      .getByRole("button", {
        name: "Conferir resultado antes de repetir",
        exact: true,
      })
      .click();
    await expect(dialog(page).getByRole("alert")).toBeVisible();
    await expect(confirmation(page)).toBeDisabled();
    expect(
      await page.evaluate(
        () =>
          Object.keys(sessionStorage).filter((key) =>
            key.startsWith("manual-receipt-command:"),
          ).length,
      ),
    ).toBe(1);
    expect(posts(log.requests)).toHaveLength(1);
    expect(log.errors).toEqual([]);
  });
}

test("409 de expectativa libera nova confirmação após reload com prévia e chave novas", async ({
  page,
}) => {
  const updatedName = "Cliente sintético F1 renomeado";
  const storageKey = `manual-receipt-command:${actor.id}`;
  let renamed = false;
  let confirmed = false;
  let attempts = 0;
  const currentPreview = () =>
    preview({
      customerName: renamed ? updatedName : preview().customerName,
      status: confirmed ? "Confirmed" : "Pending",
      receipt: confirmed ? receipt() : null,
    });
  const log = await app(page, {
    items: () => [currentPreview()],
    preview: (route) => respond(route, currentPreview()),
    confirm: (route) => {
      if (++attempts === 1) {
        renamed = true;
        return respond(
          route,
          {
            codigo: "RECEIPT_EXPECTATION_MISMATCH",
            mensagem:
              "Os dados mudaram. Consulte a prévia e confirme novamente.",
          },
          409,
        );
      }
      confirmed = true;
      return respond(route, receipt(), 201);
    },
    command: (route, id) =>
      respond(route, { commandId: id, state: "NotFound", receipt: null }),
  });
  await choose(page);
  await confirmation(page).click();
  await expect(
    page.getByRole("alert").filter({ hasText: "Os dados mudaram" }),
  ).toBeVisible();
  expect(posts(log.requests)).toHaveLength(1);
  const rejected = posts(log.requests)[0].body as {
    commandId: string;
    expectedCustomerName: string;
  };
  expect(rejected.expectedCustomerName).toBe(preview().customerName);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();

  await page.reload();
  await expect(
    panel(page).getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    }),
  ).toHaveCount(0);
  await expect(
    panel(page).getByRole("button", {
      name: "Consultar recebimento",
      exact: true,
    }),
  ).toBeEnabled();
  expect(posts(log.requests)).toHaveLength(1);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
  await choose(page);
  await expect(dialog(page)).toContainText(`Cliente: ${updatedName}.`);
  await expect(confirmation(page)).toBeEnabled();
  await confirmation(page).click();
  await expect(
    panel(page).getByRole("heading", {
      name: "Recebimento manual declarado",
      exact: true,
    }),
  ).toBeVisible();
  expect(posts(log.requests)).toHaveLength(2);
  const accepted = posts(log.requests)[1].body as {
    commandId: string;
    expectedCustomerName: string;
  };
  expect(accepted.commandId).not.toBe(rejected.commandId);
  expect(accepted.expectedCustomerName).toBe(updatedName);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
  expect(log.errors).toEqual([]);
});

test("NotFound libera somente decisão explícita de reenviar payload e chave idênticos", async ({
  page,
}) => {
  let attempts = 0;
  const log = await app(page, {
    confirm: (route) =>
      ++attempts === 1 ? route.abort("failed") : respond(route, receipt(), 201),
  });
  await choose(page);
  await confirmation(page).click();
  await dialog(page)
    .getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    })
    .click();
  const retry = dialog(page).getByRole("button", {
    name: "Reenviar a mesma confirmação",
    exact: true,
  });
  await expect(retry).toBeEnabled();
  expect(posts(log.requests)).toHaveLength(1);
  await expect(dialog(page).getByRole("combobox")).toBeDisabled();
  await retry.click();
  await expect(
    panel(page).getByRole("heading", {
      name: "Recebimento manual declarado",
      exact: true,
    }),
  ).toBeVisible();
  expect(posts(log.requests)).toHaveLength(2);
  expect(posts(log.requests)[1].body).toEqual(posts(log.requests)[0].body);
});

test("falha na reconciliação conserva bloqueio de novas declarações", async ({
  page,
}) => {
  const log = await app(page, {
    confirm: (route) => route.abort("failed"),
    command: (route) => respond(route, { mensagem: "Consulta negada" }, 404),
  });
  await choose(page);
  await confirmation(page).click();
  await dialog(page)
    .getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    })
    .click();
  await expect(dialog(page).getByRole("alert")).toContainText(
    "Consulta negada",
  );
  await expect(confirmation(page)).toBeDisabled();
  await dialog(page)
    .getByRole("button", { name: "Voltar", exact: true })
    .click();
  await expect(
    panel(page).getByRole("button", {
      name: "Consultar recebimento",
      exact: true,
    }),
  ).toBeDisabled();
  expect(posts(log.requests)).toHaveLength(1);
});

for (const state of ["Confirmed", "NotFound", "Changed"]) {
  test(`reload reconcilia pendência ${state} sem guardar cliente ou preço`, async ({
    page,
  }) => {
    let changed = false;
    let attempts = 0;
    const log = await app(page, {
      confirm: (route) =>
        ++attempts === 1
          ? route.abort("failed")
          : respond(route, receipt(), 201),
      preview: (route) =>
        respond(
          route,
          preview(
            changed ? { customerName: "Nome alterado depois do envio" } : {},
          ),
        ),
      command: (route, id) =>
        respond(route, {
          commandId: id,
          state: state === "Confirmed" ? "Confirmed" : "NotFound",
          receipt: state === "Confirmed" ? receipt() : null,
        }),
    });
    await choose(page);
    await confirmation(page).click();
    await expect(dialog(page).getByRole("alert")).toBeVisible();
    changed = state === "Changed";
    await page.reload();
    if (state === "Confirmed")
      await expect(
        panel(page).getByRole("heading", {
          name: "Recebimento manual declarado",
          exact: true,
        }),
      ).toBeVisible();
    else if (state === "Changed") {
      await expect(panel(page).getByRole("alert")).toContainText(
        "Os dados do atendimento mudaram",
      );
      await expect(
        panel(page).getByRole("button", {
          name: "Consultar recebimento",
          exact: true,
        }),
      ).toBeDisabled();
    } else {
      const retry = dialog(page).getByRole("button", {
        name: "Reenviar a mesma confirmação",
        exact: true,
      });
      await expect(retry).toBeEnabled();
      expect(posts(log.requests)).toHaveLength(1);
      await retry.click();
      expect(posts(log.requests)[1].body).toEqual(posts(log.requests)[0].body);
    }
    expect(posts(log.requests)).toHaveLength(state === "NotFound" ? 2 : 1);
    expect(log.errors).toEqual([]);
  });
}

for (const reason of [
  "ZERO_PRICE_DECISION_PENDING",
  "FINANCIAL_SNAPSHOT_REQUIRED",
  "FINANCIAL_ATTRIBUTION_REVIEW_REQUIRED",
]) {
  test(`impedimento ${reason} aparece e impede confirmação`, async ({
    page,
  }) => {
    const current = preview({
      priceCents:
        reason === "ZERO_PRICE_DECISION_PENDING"
          ? 0
          : reason === "FINANCIAL_SNAPSHOT_REQUIRED"
            ? null
            : 5537,
      blockingReasons: [reason],
    });
    const log = await app(page, {
      preview: (route) => respond(route, current),
    });
    await choose(page);
    await expect(dialog(page).locator("ul.notice")).toBeVisible();
    await expect(confirmation(page)).toBeDisabled();
    expect(posts(log.requests)).toHaveLength(0);
  });
}

for (const leave of ["contexto", "navegação", "logout"]) {
  test(`prévia tardia que ignora abort desaparece após ${leave}`, async ({
    page,
  }) => {
    const started = gate();
    const released = gate();
    const delivered = gate();
    const log = await app(page, {
      ignoreAbort: true,
      preview: async (route) => {
        started.resolve();
        await released.promise;
        try {
          await respond(
            route,
            preview({ customerName: "Cliente tardio proibido F1" }),
          );
        } finally {
          delivered.resolve();
        }
      },
    });
    await panel(page)
      .getByRole("button", { name: "Consultar recebimento", exact: true })
      .click();
    await started.promise;
    if (leave === "contexto")
      await page
        .getByRole("combobox", { name: "Atuação", exact: true })
        .selectOption(companyId);
    else {
      await page.evaluate(() => {
        location.hash = "/empresas";
      });
      await expect(dialog(page)).toHaveCount(0);
      if (leave === "logout")
        await page.getByRole("button", { name: "Sair", exact: true }).click();
    }
    released.resolve();
    await delivered.promise;
    await expect(page.getByText("Cliente tardio proibido F1")).toHaveCount(0);
    await expect(dialog(page)).toHaveCount(0);
    expect(posts(log.requests)).toHaveLength(0);
    expect(log.errors).toEqual([]);
  });
}

test("resposta tardia do POST não muda contexto e pendência é reconciliada ao voltar", async ({
  page,
}) => {
  const started = gate();
  const released = gate();
  const delivered = gate();
  let committed = false;
  const log = await app(page, {
    ignoreAbort: true,
    items: () => [preview({ receipt: committed ? receipt() : null })],
    preview: (route) =>
      respond(route, preview({ receipt: committed ? receipt() : null })),
    confirm: async (route) => {
      started.resolve();
      await released.promise;
      try {
        committed = true;
        await respond(
          route,
          { ...receipt(), receiverName: "Declaração tardia proibida F1" },
          201,
        );
      } finally {
        delivered.resolve();
      }
    },
    command: (route, id) =>
      respond(route, {
        commandId: id,
        state: committed ? "Confirmed" : "NotFound",
        receipt: committed ? receipt() : null,
      }),
  });
  await choose(page);
  await confirmation(page).click();
  await started.promise;
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companyId);
  await expect(
    dialog(page).getByRole("button", {
      name: "Reenviar a mesma confirmação",
      exact: true,
    }),
  ).toBeVisible();
  released.resolve();
  await delivered.promise;
  await expect(
    page.getByText("Declaração tardia proibida F1", { exact: false }),
  ).toHaveCount(0);
  await dialog(page)
    .getByRole("button", { name: "Voltar", exact: true })
    .click();
  await panel(page)
    .getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    })
    .click();
  await expect(
    panel(page).getByRole("heading", {
      name: "Recebimento manual declarado",
      exact: true,
    }),
  ).toBeVisible();
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption("personal");
  await expect(panel(page).getByRole("article")).toContainText(
    "declarado manualmente",
  );
  await panel(page)
    .getByRole("button", { name: "Consultar recebimento", exact: true })
    .click();
  await expect(
    panel(page).getByRole("heading", {
      name: "Recebimento manual declarado",
      exact: true,
    }),
  ).toBeVisible();
  await expect(dialog(page)).toContainText(
    "Registrado em 07/10/2026, 08:34 (fuso America/Manaus).",
  );
  expect(posts(log.requests)).toHaveLength(1);
  expect(log.errors).toEqual([]);
});
