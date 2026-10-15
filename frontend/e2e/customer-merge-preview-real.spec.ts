import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
for (const address of [env.uiUrl, env.apiUrl]) {
  const url = new URL(address);
  if (
    !["127.0.0.1", "localhost", "[::1]"].includes(url.hostname) ||
    !["http:", "https:"].includes(url.protocol) ||
    url.username ||
    url.password
  )
    throw new Error("Use somente a API e UI loopback de QA.");
}
if (
  !env.container.startsWith("agendamentos-ui-qa-") ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use o banco descartável de QA com IA desligada.");

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Review = {
  id: string;
  status: "Pending" | "Different" | "Merged";
  createdAtUtc: string;
  decidedAtUtc: string | null;
  emailMatches: boolean;
  mobileMatches: boolean;
  firstCustomer: Customer;
  secondCustomer: Customer;
  reviewFingerprint: string;
  survivorCustomerId: string | null;
  nameSourceCustomerId: string | null;
  emailSourceCustomerId: string | null;
  mobileSourceCustomerId: string | null;
  activeSourceCustomerId: string | null;
};
type ReviewPage = { items: Review[]; nextCursor: string | null };
type Field = "name" | "email" | "mobile" | "active";
type Source = "First" | "Second";
type Choices = Record<Field, Source>;
type Preview = {
  contractVersion: string;
  reviewId: string;
  survivorCustomerId: string;
  sourceCustomerId: string;
  result: Customer;
  differingFields: string[];
  associations: {
    customerId: string;
    bookings: number;
    proposals: number;
    links: number;
    notifications: number;
    failedNotifications: number;
    inboxEntries: number;
    reviews: number;
  }[];
  conflicts: { code: string; count: number; message: string }[];
  reviewFingerprint: string;
  previewDigest: string;
};
const fieldLabels: Record<Field, string> = {
  name: "Origem de Nome",
  email: "Origem de E-mail",
  mobile: "Origem de Celular",
  active: "Origem de Situação do cadastro",
};
const fields = Object.keys(fieldLabels) as Field[];

for (const width of [1440, 390]) {
  test(`prévia explícita não unifica nem altera clientes, revisão, atendimento, link e proposta em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/atuacao");
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();
    const run = `${Date.now().toString(36)}-${width}`;
    const mobile = `859${String(Date.now()).slice(-8)}`;
    const basePath = "/api/v2/particular/clientes";
    const endpoint = `${basePath}/revisoes`;
    const created: Customer[] = [];
    for (const [index, name] of [
      `Ana sintética prévia ${run}`,
      `Bia sintética prévia ${run}`,
    ].entries()) {
      const response = await request.post(env.apiUrl + basePath, {
        headers,
        data: { name, email: `previa-${index}-${run}@example.test`, mobile },
      });
      expect(response.status()).toBe(201);
      created.push((await response.json()) as Customer);
    }
    const inactiveResponse = await request.put(
      `${env.apiUrl}${basePath}/${created[1].id}`,
      {
        headers,
        data: {
          name: created[1].name,
          email: created[1].email,
          mobile: created[1].mobile,
          active: false,
        },
      },
    );
    expect(inactiveResponse.status()).toBe(200);
    created[1] = (await inactiveResponse.json()) as Customer;
    const findReview = async (status: "Pending" | "Different") => {
      let cursor: string | null = null;
      const seen = new Set<string>();
      do {
        const params = new URLSearchParams({ status });
        if (cursor) params.set("cursor", cursor);
        const response = await request.get(
          `${env.apiUrl}${endpoint}?${params}`,
          { headers },
        );
        expect(response.status()).toBe(200);
        expect(response.headers()["cache-control"]).toContain("no-store");
        const result = (await response.json()) as ReviewPage;
        const found = result.items.find(
          (item) =>
            item.firstCustomer.id !== item.secondCustomer.id &&
            [item.firstCustomer.id, item.secondCustomer.id].every((id) =>
              created.some((customer) => customer.id === id),
            ),
        );
        if (found) return found;
        cursor = result.nextCursor;
        if (cursor) {
          expect(seen.has(cursor)).toBe(false);
          seen.add(cursor);
        }
      } while (cursor);
      return null;
    };
    const pending = await findReview("Pending");
    expect(pending).not.toBeNull();
    const review = pending!;
    expect(review.emailMatches).toBe(false);
    expect(review.mobileMatches).toBe(true);
    expect(review.decidedAtUtc).toBeNull();
    const serviceResponse = await request.post(
      env.apiUrl + "/api/v2/particular/servicos",
      {
        headers,
        data: {
          name: `Consulta sintética prévia ${run}`,
          durationMinutes: 30,
          price: 55,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    const candidateDates = Array.from({ length: 28 }, (_, index) =>
      new Date(Date.now() + (334 + (width === 390 ? 1 : 0) + index) * 86400000)
        .toISOString()
        .slice(0, 10),
    );
    const existingBookingsResponse = await request.get(
      `${env.apiUrl}/api/v2/particular/agendamentos?from=${candidateDates[0]}&to=${candidateDates.at(-1)}`,
      { headers },
    );
    expect(existingBookingsResponse.status()).toBe(200);
    const existingBookings = (await existingBookingsResponse.json()) as {
      date: string;
    }[];
    const freeDate = candidateDates.find(
      (candidate) => !existingBookings.some((item) => item.date === candidate),
    );
    expect(freeDate).toBeDefined();
    const date = freeDate!;
    const bookingResponse = await request.post(
      env.apiUrl + "/api/v2/particular/agendamentos",
      {
        headers,
        data: {
          customerId: created[0].id,
          serviceId: service.id,
          date,
          startTime: "23:00",
        },
      },
    );
    expect(bookingResponse.status()).toBe(201);
    const booking = (await bookingResponse.json()) as { id: string };
    const bookingPath = `/api/v2/particular/agendamentos/${booking.id}`;
    const linkResponse = await request.post(
      env.apiUrl + bookingPath + "/link-cliente",
      { headers },
    );
    expect(linkResponse.status()).toBe(200);
    const link = (await linkResponse.json()) as { token: string };
    const proposalResponse = await request.post(
      env.apiUrl + bookingPath + "/propostas",
      { headers, data: { date, startTime: "22:00" } },
    );
    expect(proposalResponse.status()).toBe(201);
    const proposal = (await proposalResponse.json()) as {
      id: string;
      status: string;
    };
    expect(proposal.status).toBe("Pending");
    const companyResponse = await request.post(
      env.apiUrl + "/api/v2/empresas",
      { headers, data: { nome: `Empresa sintética contexto prévia ${run}` } },
    );
    expect(companyResponse.status()).toBe(201);
    const company = (await companyResponse.json()) as { id: string };
    const inventory = async () => {
      const customersResponse = await request.get(env.apiUrl + basePath, {
        headers,
      });
      expect(customersResponse.status()).toBe(200);
      const customers = (await customersResponse.json()) as Customer[];
      const savedBooking = await request.get(env.apiUrl + bookingPath, {
        headers,
      });
      expect(savedBooking.status()).toBe(200);
      const savedProposal = await request.get(
        env.apiUrl + bookingPath + "/propostas",
        { headers },
      );
      expect(savedProposal.status()).toBe(200);
      const publicBooking = await request.post(
        env.apiUrl + "/api/v2/cliente/atendimento/consultar",
        { data: { token: link.token } },
      );
      expect(publicBooking.status()).toBe(200);
      return {
        customers: created.map((customer) =>
          customers.find((item) => item.id === customer.id),
        ),
        review: await findReview("Pending"),
        different: await findReview("Different"),
        booking: await savedBooking.json(),
        proposal: await savedProposal.json(),
        publicBooking: await publicBooking.json(),
      };
    };
    const before = await inventory();
    expect(before.customers).toEqual(created);
    expect(before.review).toEqual(review);
    expect(before.different).toBeNull();
    const previewPath = `${endpoint}/${review.id}/previa-unificacao`;
    const choices: Choices = {
      name: "First",
      email: "Second",
      mobile: "First",
      active: "Second",
    };
    const incomplete = await request.post(env.apiUrl + previewPath, {
      headers,
      data: {
        reviewFingerprint: review.reviewFingerprint,
        survivorCustomerId: review.firstCustomer.id,
        fields: {
          nameSourceCustomerId: review.firstCustomer.id,
          emailSourceCustomerId: review.secondCustomer.id,
          mobileSourceCustomerId: review.firstCustomer.id,
        },
      },
    });
    expect(incomplete.status()).toBe(400);
    expect(incomplete.headers()["cache-control"]).toContain("no-store");
    const providerSession = await authenticateQaActor(env, "provider");
    const denied = await request.post(env.apiUrl + previewPath, {
      headers: {
        Authorization: `Bearer ${providerSession.accessToken}`,
        "X-Agenda-Request": "1",
      },
      data: {
        reviewFingerprint: review.reviewFingerprint,
        survivorCustomerId: review.firstCustomer.id,
        fields: {
          nameSourceCustomerId: review.firstCustomer.id,
          emailSourceCustomerId: review.secondCustomer.id,
          mobileSourceCustomerId: review.firstCustomer.id,
          activeSourceCustomerId: review.secondCustomer.id,
        },
      },
    });
    expect(denied.status()).toBe(404);
    expect(denied.headers()["cache-control"]).toContain("no-store");
    const denial = JSON.stringify(await denied.json());
    for (const customer of created)
      for (const value of [customer.id, customer.name, customer.email, mobile])
        expect(denial.includes(value)).toBe(false);
    await page.reload();
    const customerMutations: { path: string; method: string }[] = [];
    page.on("request", (outgoing) => {
      const path = new URL(outgoing.url()).pathname;
      if (path.includes("/clientes") && outgoing.method() !== "GET")
        customerMutations.push({ path, method: outgoing.method() });
    });
    const panel = page.getByRole("region", {
      name: "Revisão de clientes semelhantes",
      exact: true,
    });
    await expect(panel).toBeVisible();
    await panel
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    const row = panel
      .getByRole("listitem")
      .filter({ hasText: created[0].name })
      .filter({ hasText: created[1].name });
    await expect(row).toBeVisible();
    await expect(row).toContainText("celular");
    await row
      .getByRole("button", { name: "Prévia de unificação", exact: true })
      .click();
    const form = panel.getByRole("group", {
      name: "Escolhas para prévia de unificação",
      exact: true,
    });
    const survivor = form.getByRole("combobox", {
      name: "Cadastro sobrevivente",
      exact: true,
    });
    const consult = form.getByRole("button", {
      name: "Consultar prévia de unificação",
      exact: true,
    });
    const result = form.getByRole("region", {
      name: "Resultado da prévia de unificação",
      exact: true,
    });
    const expectEmptyChoices = async () => {
      await expect(form).toBeVisible();
      await expect(survivor).toHaveValue("");
      for (const field of fields)
        await expect(
          form.getByRole("combobox", { name: fieldLabels[field], exact: true }),
        ).toHaveValue("");
      await expect(consult).toBeDisabled();
      await expect(result).toHaveCount(0);
    };
    await expectEmptyChoices();
    expect(customerMutations).toEqual([]);
    await survivor.selectOption(review.firstCustomer.id);
    await expect(consult).toBeDisabled();
    for (const [index, field] of fields.entries()) {
      await form
        .getByRole("combobox", { name: fieldLabels[field], exact: true })
        .selectOption(choices[field]);
      if (index < fields.length - 1) await expect(consult).toBeDisabled();
    }
    const previewFingerprints = new Set<string>();
    const consultPreview = async (survivorCustomerId: string) => {
      const responsePromise = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === previewPath &&
          response.request().method() === "POST",
      );
      await expect(consult).toBeEnabled();
      await consult.click();
      const response = await responsePromise;
      expect(response.status()).toBe(200);
      expect(response.headers()["cache-control"]).toContain("no-store");
      expect(response.request().postDataJSON()).toEqual({
        reviewFingerprint: review.reviewFingerprint,
        survivorCustomerId,
        fields: {
          nameSourceCustomerId:
            choices.name === "First"
              ? review.firstCustomer.id
              : review.secondCustomer.id,
          emailSourceCustomerId:
            choices.email === "First"
              ? review.firstCustomer.id
              : review.secondCustomer.id,
          mobileSourceCustomerId:
            choices.mobile === "First"
              ? review.firstCustomer.id
              : review.secondCustomer.id,
          activeSourceCustomerId:
            choices.active === "First"
              ? review.firstCustomer.id
              : review.secondCustomer.id,
        },
      });
      const preview = (await response.json()) as Preview;
      expect(preview.contractVersion).toBe("0.4");
      expect(preview.reviewId).toBe(review.id);
      expect(preview.reviewFingerprint).toBe(review.reviewFingerprint);
      expect(preview.previewDigest).toMatch(/^[0-9A-Fa-f]{64}$/);
      expect(previewFingerprints.has(preview.previewDigest)).toBe(false);
      previewFingerprints.add(preview.previewDigest);
      expect(preview.survivorCustomerId).toBe(survivorCustomerId);
      expect(preview.sourceCustomerId).toBe(
        survivorCustomerId === review.firstCustomer.id
          ? review.secondCustomer.id
          : review.firstCustomer.id,
      );
      const source = (field: Field) =>
        choices[field] === "First"
          ? review.firstCustomer
          : review.secondCustomer;
      const expected = {
        id: survivorCustomerId,
        name: source("name").name,
        email: source("email").email,
        mobile: source("mobile").mobile,
        active: source("active").active,
      };
      expect(preview.result).toEqual(expected);
      expect([...preview.differingFields].sort()).toEqual([
        "active",
        "email",
        "name",
      ]);
      expect(preview.associations).toHaveLength(2);
      expect(
        preview.associations.map((item) => item.customerId).sort(),
      ).toEqual(created.map((item) => item.id).sort());
      for (const association of preview.associations) {
        expect(Object.keys(association).sort()).toEqual([
          "bookings",
          "customerId",
          "failedNotifications",
          "inboxEntries",
          "links",
          "notifications",
          "proposals",
          "reviews",
        ]);
        const ownsBooking = association.customerId === created[0].id;
        expect(association.bookings).toBe(ownsBooking ? 1 : 0);
        expect(association.proposals).toBe(ownsBooking ? 1 : 0);
        expect(association.links).toBe(ownsBooking ? 1 : 0);
        expect(association.reviews).toBe(1);
        for (const count of [
          association.notifications,
          association.failedNotifications,
          association.inboxEntries,
        ]) {
          expect(Number.isSafeInteger(count)).toBe(true);
          expect(count).toBeGreaterThanOrEqual(0);
        }
      }
      for (const conflict of preview.conflicts) {
        expect(Object.keys(conflict).sort()).toEqual([
          "code",
          "count",
          "message",
        ]);
        expect(typeof conflict.code).toBe("string");
        expect(typeof conflict.message).toBe("string");
        expect(Number.isSafeInteger(conflict.count)).toBe(true);
        expect(conflict.count).toBeGreaterThan(0);
      }
      const serialized = JSON.stringify(preview);
      for (const value of [link.token, booking.id, proposal.id])
        expect(serialized.includes(value)).toBe(false);
      await expect(result).toBeVisible();
      for (const value of [expected.name, expected.email, expected.mobile])
        await expect(result).toContainText(value);
      await expect(
        result
          .getByText("Situação do cadastro", { exact: true })
          .locator("..")
          .locator("dd"),
      ).toHaveText(expected.active ? "Ativo" : "Inativo");
      await expect(result).toContainText("Associações a preservar");
      await expect(result).toContainText("Conflitos que exigiriam resolução");
      expect(preview.conflicts).toEqual([]);
      await expect(
        form.getByRole("button", { name: "Confirmar unificação", exact: true }),
      ).toBeEnabled();
    };
    await consultPreview(review.firstCustomer.id);
    for (const field of fields) {
      choices[field] = choices[field] === "First" ? "Second" : "First";
      await form
        .getByRole("combobox", { name: fieldLabels[field], exact: true })
        .selectOption(choices[field]);
      await expect(result).toHaveCount(0);
      await consultPreview(review.firstCustomer.id);
    }
    await survivor.selectOption(review.secondCustomer.id);
    await expect(result).toHaveCount(0);
    await consultPreview(review.secondCustomer.id);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("customer-merge-preview.png"),
      fullPage: true,
    });
    const context = page.getByRole("combobox", {
      name: "Atuação",
      exact: true,
    });
    await context.selectOption(company.id);
    await expect(form).toHaveCount(0);
    await expect(
      page.getByRole("region", {
        name: "Resultado da prévia de unificação",
        exact: true,
      }),
    ).toHaveCount(0);
    for (const customer of created)
      for (const value of [customer.name, customer.email, customer.mobile])
        await expect(panel).not.toContainText(value);
    await context.selectOption("personal");
    await panel
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    await row
      .getByRole("button", { name: "Prévia de unificação", exact: true })
      .click();
    await expectEmptyChoices();
    await form
      .getByRole("button", { name: "Voltar às revisões", exact: true })
      .click();
    await expect(form).toHaveCount(0);
    expect(customerMutations).toEqual(
      Array.from({ length: 6 }, () => ({
        path: previewPath,
        method: "POST",
      })),
    );
    expect(await inventory()).toEqual(before);
  });
}
