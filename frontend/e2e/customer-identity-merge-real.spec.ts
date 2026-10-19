import { test, expect, type APIRequestContext } from "@playwright/test";
import { execFileSync } from "node:child_process";
import { randomBytes, randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  pgPort: string | number;
  agendaAiEnabled: boolean;
  accounts: { staff: { email: string; password: string } };
};
for (const address of [env.uiUrl, env.apiUrl]) {
  const url = new URL(address);
  if (
    url.protocol !== "http:" ||
    url.hostname !== "127.0.0.1" ||
    url.username ||
    url.password
  )
    throw new Error("Use somente a API e UI loopback de QA.");
}
if (
  !/^agendamentos-ui-qa-[a-z0-9-]+$/.test(env.container) ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use o banco descartável de QA com IA desligada.");

type Headers = { Authorization: string; "X-Agenda-Request": string };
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
type Booking = {
  id: string;
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  status: string;
};
type Snapshot = {
  bookingId: string;
  state: string;
  priceCents: number | null;
  currency: string;
};
type BookingProposal = {
  id: string;
  bookingId: string;
  status: string;
  proposedDate: string;
  proposedStartTime: string;
  expiresAtUtc: string;
};
type ProposalLookup = { proposal: BookingProposal | null };
type Receipt = {
  id: string;
  bookingId: string;
  receiverKind: string;
  receiverUserId: string;
  receiverName: string;
  priceCents: number;
  currency: string;
  confirmedAtUtc: string;
};
type ReceiptPreview = {
  bookingId: string;
  status: string;
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  priceCents: number | null;
  snapshotState: string;
  receipt: Receipt | null;
  blockingReasons: string[];
  receivers: {
    receiverKind: string;
    receiverUserId: string;
    canConfirm: boolean;
    blockingReasons: string[];
  }[];
};
type MergePreview = {
  contractVersion: string;
  reviewId: string;
  reviewFingerprint: string;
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
  previewDigest: string;
};
type Field = "name" | "email" | "mobile" | "active";
type Source = "First" | "Second";
type Choices = Record<Field, Source>;

let databaseValidated = false;

function uuid(value: string) {
  if (
    !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    )
  )
    throw new Error("A jornada sintética exige IDs UUID válidos.");
  return value;
}

function postgresDateTime(value: string) {
  const match = /^(.*?)(?:\.(\d+))?Z$/.exec(value);
  if (!match) throw new Error("A data UTC não tem formato serializado válido.");
  const microseconds = (match[2] ?? "").padEnd(6, "0").slice(0, 6);
  return `${match[1]}.${microseconds}Z`;
}

function sql(statement: string) {
  if (!databaseValidated) {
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
      throw new Error("O banco não corresponde ao manifesto de QA.");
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

function databaseRows(table: string, column: string, id: string) {
  const safeId = uuid(id);
  const result = sql(
    `SELECT COALESCE(json_agg(to_jsonb(row_value)), '[]'::json)::text FROM (SELECT * FROM "${table}" WHERE "${column}" = '${safeId}') AS row_value;`,
  );
  return JSON.parse(result) as Record<string, unknown>[];
}

function moveBookingToPastFreeSlot(bookingId: string) {
  const safeId = uuid(bookingId);
  const moved = JSON.parse(
    sql(`WITH target AS (
      SELECT "Id", "ProfessionalId" FROM "AgendamentosContextuais"
      WHERE "Id" = '${safeId}' AND "Status" = 'Agendado'
        AND "PersonalOwnerId" IS NOT NULL AND "CompanyId" IS NULL
    ), facts AS (
      SELECT other."StartsAtUtc" AS starts_at_utc
      FROM "AgendamentosContextuais" AS other
      JOIN target ON target."ProfessionalId" = other."ProfessionalId"
      WHERE other."Id" <> target."Id"
      UNION ALL
      SELECT proposal."StartsAtUtc" AS starts_at_utc
      FROM "PropostasMudancaAtendimento" AS proposal
      JOIN target ON target."ProfessionalId" = proposal."ProfessionalId"
      WHERE proposal."Status" = 'Pending' AND proposal."ExpiresAtUtc" > NOW()
    ), candidate AS (
      SELECT starts_at_utc,
        starts_at_utc + INTERVAL '30 minutes' AS ends_at_utc
      FROM (
        SELECT LEAST(NOW() - INTERVAL '1 day',
          COALESCE(MIN(starts_at_utc), NOW()) - INTERVAL '1 day') AS starts_at_utc
        FROM facts
      ) AS boundary
    ), moved AS (
      UPDATE "AgendamentosContextuais" AS booking
      SET "StartsAtUtc" = candidate.starts_at_utc,
          "EndsAtUtc" = candidate.ends_at_utc
      FROM target, candidate
      WHERE booking."Id" = target."Id"
        AND NOT EXISTS (
          SELECT 1 FROM "AgendamentosContextuais" AS other
          WHERE other."Id" <> booking."Id"
            AND other."ProfessionalId" = target."ProfessionalId"
            AND other."Status" <> 'Cancelado'
            AND other."StartsAtUtc" < candidate.ends_at_utc
            AND other."EndsAtUtc" > candidate.starts_at_utc
        )
        AND NOT EXISTS (
          SELECT 1 FROM "PropostasMudancaAtendimento" AS proposal
          WHERE proposal."ProfessionalId" = target."ProfessionalId"
            AND proposal."Status" = 'Pending'
            AND proposal."ExpiresAtUtc" > NOW()
            AND proposal."StartsAtUtc" < candidate.ends_at_utc
            AND proposal."EndsAtUtc" > candidate.starts_at_utc
        )
      RETURNING json_build_object(
        'id', booking."Id",
        'startsAtUtc', booking."StartsAtUtc",
        'endsAtUtc', booking."EndsAtUtc"
      ) AS payload
    )
    SELECT COALESCE(json_agg(payload), '[]'::json)::text FROM moved;`),
  ) as { id: string; startsAtUtc: string; endsAtUtc: string }[];
  expect(moved).toHaveLength(1);
  expect(moved[0].id).toBe(bookingId);
  const startsAtUtc = Date.parse(moved[0].startsAtUtc);
  const endsAtUtc = Date.parse(moved[0].endsAtUtc);
  expect(startsAtUtc).toBeLessThan(Date.now());
  expect(endsAtUtc - startsAtUtc).toBe(30 * 60 * 1000);

  const overlaps = JSON.parse(
    sql(`SELECT json_build_object(
      'bookingOverlap', EXISTS (
        SELECT 1 FROM "AgendamentosContextuais" AS target_booking
        JOIN "AgendamentosContextuais" AS other
          ON other."ProfessionalId" = target_booking."ProfessionalId"
        WHERE target_booking."Id" = '${safeId}' AND other."Id" <> target_booking."Id"
          AND other."Status" <> 'Cancelado'
          AND other."StartsAtUtc" < target_booking."EndsAtUtc"
          AND other."EndsAtUtc" > target_booking."StartsAtUtc"
      ),
      'proposalHoldOverlap', EXISTS (
        SELECT 1 FROM "AgendamentosContextuais" AS target_booking
        JOIN "PropostasMudancaAtendimento" AS proposal
          ON proposal."ProfessionalId" = target_booking."ProfessionalId"
        WHERE target_booking."Id" = '${safeId}' AND proposal."Status" = 'Pending'
          AND proposal."ExpiresAtUtc" > NOW()
          AND proposal."StartsAtUtc" < target_booking."EndsAtUtc"
          AND proposal."EndsAtUtc" > target_booking."StartsAtUtc"
      )
    )::text;`),
  ) as { bookingOverlap: boolean; proposalHoldOverlap: boolean };
  expect(overlaps).toEqual({
    bookingOverlap: false,
    proposalHoldOverlap: false,
  });
}

function withoutIdentityProjection(row: Record<string, unknown>) {
  const result = { ...row };
  delete result.IdentityCustomerId;
  return result;
}

function ensurePersonalPaidCycle(actorId: string, run: string) {
  const actor = uuid(actorId);
  sql(`INSERT INTO "SubscriptionPaidCycles" ("Id", "PersonalOwnerId", "CompanyId", "SpaceLimit", "StartsAtUtc", "EndsAtUtc", "RecordedAtUtc", "Origin", "EvidenceReference")
    SELECT gen_random_uuid(), '${actor}', NULL, NULL, NOW() - INTERVAL '1 day', NOW() + INTERVAL '2 days', NOW(), 'SyntheticTest', 'ui-identity-merge-${run}'
    WHERE NOT EXISTS (SELECT 1 FROM "SubscriptionPaidCycles" WHERE "PersonalOwnerId" = '${actor}' AND "StartsAtUtc" <= NOW() AND "EndsAtUtc" > NOW());`);
}

function minute(value: string) {
  return Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
}

async function freeSlots(
  request: APIRequestContext,
  date: string,
  headers: Headers,
) {
  const response = await request.get(
    `${env.apiUrl}/api/v2/minha-agenda?from=${date}&to=${date}`,
    { headers },
  );
  expect(response.status()).toBe(200);
  const calendar = (await response.json()) as {
    bookings: { startTime: string; endTime: string; status: string }[];
    contractedBlocks: { startTime: string; endTime: string }[];
  };
  const occupied = [
    ...calendar.bookings.filter((booking) => booking.status !== "Cancelado"),
    ...calendar.contractedBlocks,
  ];
  const result: string[] = [];
  for (let start = 9 * 60; start + 30 <= 22 * 60; start += 30) {
    if (
      occupied.some(
        (item) =>
          minute(item.startTime) < start + 30 && minute(item.endTime) > start,
      )
    )
      continue;
    result.push(
      `${String(Math.floor(start / 60)).padStart(2, "0")}:${String(start % 60).padStart(2, "0")}`,
    );
  }
  return result;
}

function pendingProposalIntervals(actorId: string, date: string) {
  const actor = uuid(actorId);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date))
    throw new Error("A jornada sintética exige uma data válida.");
  const result = sql(
    `SELECT COALESCE(json_agg(json_build_array("StartTime"::text, "EndTime"::text)), '[]'::json)::text FROM "PropostasMudancaAtendimento" WHERE "ProfessionalId" = '${actor}' AND "Date" = '${date}'::date AND "Status" = 'Pending' AND "ExpiresAtUtc" > NOW();`,
  );
  return JSON.parse(result) as [string, string][];
}

async function dateWithFreeSlots(
  request: APIRequestContext,
  headers: Headers,
  actorId: string,
) {
  for (let offset = 100; offset < 160; offset++) {
    const date = new Date(Date.now() + offset * 86400000)
      .toISOString()
      .slice(0, 10);
    const holds = pendingProposalIntervals(actorId, date);
    const times = (await freeSlots(request, date, headers)).filter((time) => {
      const start = minute(time);
      return !holds.some(
        ([heldStart, heldEnd]) =>
          minute(heldStart) < start + 30 && minute(heldEnd) > start,
      );
    });
    if (times.length >= 3) return { date, times };
  }
  throw new Error("A agenda QA não oferece três intervalos livres no período.");
}

async function findReview(
  request: APIRequestContext,
  headers: Headers,
  status: "Pending" | "Different" | "Merged",
  customerIds: string[],
) {
  let cursor: string | null = null;
  const seen = new Set<string>();
  do {
    const query = new URLSearchParams({ status });
    if (cursor) query.set("cursor", cursor);
    const response = await request.get(
      `${env.apiUrl}/api/v2/particular/clientes/revisoes?${query}`,
      { headers },
    );
    expect(response.status()).toBe(200);
    expect(response.headers()["cache-control"]).toContain("no-store");
    const page = (await response.json()) as ReviewPage;
    const result = page.items.find(
      (item) =>
        customerIds.length === 2 &&
        new Set([item.firstCustomer.id, item.secondCustomer.id]).size === 2 &&
        customerIds.every((id) =>
          [item.firstCustomer.id, item.secondCustomer.id].includes(id),
        ),
    );
    if (result) return result;
    cursor = page.nextCursor;
    if (cursor) {
      expect(seen.has(cursor)).toBe(false);
      seen.add(cursor);
    }
  } while (cursor);
  return null;
}

async function createBooking(
  request: APIRequestContext,
  headers: Headers,
  customerId: string,
  serviceId: string,
  date: string,
  startTime: string,
) {
  const response = await request.post(
    `${env.apiUrl}/api/v2/particular/agendamentos`,
    { headers, data: { customerId, serviceId, date, startTime } },
  );
  expect(response.status()).toBe(201);
  return (await response.json()) as Booking;
}

for (const width of [1440, 390]) {
  test(`unificação persistente pela interface conserva histórico F1 e projeções reais em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const run = `${width}-${randomUUID()}`;
    const staffLoginResponse = await request.post(
      `${env.apiUrl}/api/auth/login`,
      {
        headers: { "X-Agenda-Request": "1" },
        data: {
          email: env.accounts.staff.email,
          senha: env.accounts.staff.password,
        },
      },
    );
    expect(staffLoginResponse.status()).toBe(200);
    const staffLogin = (await staffLoginResponse.json()) as {
      accessToken: string;
      usuario: { gerenciaContas: boolean };
    };
    expect(staffLogin.usuario.gerenciaContas).toBe(true);

    const ownerEmail = `identity-owner-${run}@example.test`;
    const ownerPassword = `Qa!9-${randomBytes(24).toString("hex")}`;
    const staffHeaders = {
      Authorization: `Bearer ${staffLogin.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const invitationResponse = await request.post(
      `${env.apiUrl}/api/contas/convites`,
      {
        headers: staffHeaders,
        data: {
          nome: `Titular sintético identidade ${run}`,
          email: ownerEmail,
          gerenciaContas: false,
        },
      },
    );
    expect(invitationResponse.status()).toBe(200);
    const invitation = (await invitationResponse.json()) as { token: string };
    const passwordResponse = await request.post(
      `${env.apiUrl}/api/acesso/definir-senha`,
      {
        headers: { "X-Agenda-Request": "1" },
        data: { token: invitation.token, senha: ownerPassword },
      },
    );
    expect(passwordResponse.status()).toBe(204);

    const ownerEnv = {
      ...env,
      accounts: {
        ...env.accounts,
        staff: { email: ownerEmail, password: ownerPassword },
      },
    };
    const session = await openQaSession(page, ownerEnv, "/atuacao");
    const headers: Headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const accountManagement = await request.get(`${env.apiUrl}/api/contas`, {
      headers,
    });
    expect(accountManagement.status()).toBe(403);
    expect((await accountManagement.json()).codigo).toBe("ACESSO_NEGADO");
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();

    const basePath = "/api/v2/particular/clientes";
    const mobile = `859${String(Date.now()).slice(-8)}`;
    const created: Customer[] = [];
    for (const [index, name] of [
      `Cliente sintético merge fonte ${run}`,
      `Cliente sintético merge sobrevivente ${run}`,
    ].entries()) {
      const response = await request.post(env.apiUrl + basePath, {
        headers,
        data: {
          name,
          email: `identity-${index}-${run}@example.test`,
          mobile,
        },
      });
      expect(response.status()).toBe(201);
      created.push((await response.json()) as Customer);
    }
    let review = await findReview(
      request,
      headers,
      "Pending",
      created.map((customer) => customer.id),
    );
    expect(review).not.toBeNull();
    expect(review!.emailMatches).toBe(false);
    expect(review!.mobileMatches).toBe(true);
    expect(review!.firstCustomer.active).toBe(true);
    const inactive = await request.put(
      `${env.apiUrl}${basePath}/${review!.secondCustomer.id}`,
      {
        headers,
        data: {
          name: review!.secondCustomer.name,
          email: review!.secondCustomer.email,
          mobile: review!.secondCustomer.mobile,
          active: false,
        },
      },
    );
    expect(inactive.status()).toBe(200);
    review = await findReview(
      request,
      headers,
      "Pending",
      created.map((customer) => customer.id),
    );
    expect(review).not.toBeNull();
    expect(review!.firstCustomer.active).toBe(true);
    expect(review!.secondCustomer.active).toBe(false);

    ensurePersonalPaidCycle(session.usuario.id, run);
    const serviceResponse = await request.post(
      `${env.apiUrl}/api/v2/particular/servicos`,
      {
        headers,
        data: {
          name: `Serviço sintético identidade ${run}`,
          durationMinutes: 30,
          price: 55.37,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as {
      id: string;
      name: string;
    };
    const schedule = await dateWithFreeSlots(
      request,
      headers,
      session.usuario.id,
    );
    const sourceId = review!.firstCustomer.id;
    const survivorId = review!.secondCustomer.id;
    const receiptBooking = await createBooking(
      request,
      headers,
      sourceId,
      service.id,
      schedule.date,
      schedule.times[0],
    );
    const snapshotPath = `/api/v2/financeiro/atendimentos/${receiptBooking.id}/snapshot`;
    const snapshotResponse = await request.get(env.apiUrl + snapshotPath, {
      headers,
    });
    expect(snapshotResponse.status()).toBe(200);
    const snapshot = (await snapshotResponse.json()) as Snapshot;
    expect(snapshot).toMatchObject({
      bookingId: receiptBooking.id,
      state: "Personal",
      priceCents: 5537,
      currency: "BRL",
    });
    moveBookingToPastFreeSlot(receiptBooking.id);
    const completedResponse = await request.put(
      `${env.apiUrl}/api/v2/particular/agendamentos/${receiptBooking.id}/concluir`,
      { headers },
    );
    expect(completedResponse.status()).toBe(200);
    const completedBooking = (await completedResponse.json()) as Booking;
    expect(completedBooking.status).toBe("Concluido");

    const projectionBooking = await createBooking(
      request,
      headers,
      sourceId,
      service.id,
      schedule.date,
      schedule.times[1],
    );
    const projectionPath = `/api/v2/particular/agendamentos/${projectionBooking.id}`;
    const proposalResponse = await request.post(
      `${env.apiUrl}${projectionPath}/propostas`,
      {
        headers,
        data: { date: schedule.date, startTime: schedule.times[2] },
      },
    );
    expect(proposalResponse.status()).toBe(201);
    const createdProposal = (await proposalResponse.json()) as BookingProposal;
    expect(createdProposal).toMatchObject({
      bookingId: projectionBooking.id,
      status: "Pending",
    });
    const proposalsPath = `${env.apiUrl}${projectionPath}/propostas`;
    const proposalsBeforeResponse = await request.get(proposalsPath, {
      headers,
    });
    expect(proposalsBeforeResponse.status()).toBe(200);
    const proposalsBefore =
      (await proposalsBeforeResponse.json()) as ProposalLookup;
    expect(Object.keys(proposalsBefore)).toEqual(["proposal"]);
    expect(proposalsBefore.proposal).not.toBeNull();
    expect({
      ...proposalsBefore.proposal!,
      expiresAtUtc: postgresDateTime(proposalsBefore.proposal!.expiresAtUtc),
    }).toEqual({
      ...createdProposal,
      expiresAtUtc: postgresDateTime(createdProposal.expiresAtUtc),
    });
    expect(proposalsBefore.proposal).toMatchObject({
      bookingId: projectionBooking.id,
      status: "Pending",
    });
    const proposalId = uuid(proposalsBefore.proposal!.id);

    const receiptPath = `/api/v2/financeiro/atendimentos/${receiptBooking.id}/recebimento`;
    const receiptPreviewResponse = await request.get(env.apiUrl + receiptPath, {
      headers,
    });
    expect(receiptPreviewResponse.status()).toBe(200);
    expect(receiptPreviewResponse.headers()["cache-control"]).toContain(
      "no-store",
    );
    const receiptPreview =
      (await receiptPreviewResponse.json()) as ReceiptPreview;
    expect(receiptPreview).toMatchObject({
      bookingId: receiptBooking.id,
      status: "Pending",
      customerId: sourceId,
      customerName: review!.firstCustomer.name,
      serviceId: service.id,
      serviceName: service.name,
      priceCents: 5537,
      snapshotState: "Personal",
      blockingReasons: [],
    });
    expect(receiptPreview.receivers).toContainEqual(
      expect.objectContaining({
        receiverKind: "Personal",
        receiverUserId: session.usuario.id,
        canConfirm: true,
        blockingReasons: [],
      }),
    );
    const commandId = randomUUID();
    const receiptCreateResponse = await request.post(env.apiUrl + receiptPath, {
      headers,
      data: {
        commandId,
        receiverKind: "Personal",
        receiverUserId: session.usuario.id,
        expectedPriceCents: receiptPreview.priceCents,
        expectedCustomerId: receiptPreview.customerId,
        expectedCustomerName: receiptPreview.customerName,
        expectedServiceId: receiptPreview.serviceId,
        expectedServiceName: receiptPreview.serviceName,
      },
    });
    expect(receiptCreateResponse.status()).toBe(200);
    expect(receiptCreateResponse.headers()["cache-control"]).toContain(
      "no-store",
    );
    const receipt = (await receiptCreateResponse.json()) as Receipt;
    expect(receipt).toMatchObject({
      bookingId: receiptBooking.id,
      receiverKind: "Personal",
      receiverUserId: session.usuario.id,
      priceCents: 5537,
      currency: "BRL",
    });
    const receiptConfirmedResponse = await request.get(
      env.apiUrl + receiptPath,
      { headers },
    );
    expect(receiptConfirmedResponse.status()).toBe(200);
    const receiptConfirmed =
      (await receiptConfirmedResponse.json()) as ReceiptPreview;
    expect(receiptConfirmed.status).toBe("Confirmed");
    expect(receiptConfirmed.receipt).toEqual(receipt);
    const receiptsListResponse = await request.get(
      `${env.apiUrl}/api/v2/financeiro/recebimentos/atendimentos?context=Personal&limit=100`,
      { headers },
    );
    expect(receiptsListResponse.status()).toBe(200);
    const receiptsList = (await receiptsListResponse.json()) as {
      items: ReceiptPreview[];
    };
    expect(receiptsList.items).toContainEqual(
      expect.objectContaining({
        bookingId: receiptBooking.id,
        status: "Confirmed",
        receipt,
      }),
    );
    const receiptAuditBefore = databaseRows(
      "AuditEvents",
      "ResourceId",
      receipt.id,
    );
    expect(receiptAuditBefore).toHaveLength(1);
    expect(receiptAuditBefore[0]).toMatchObject({
      Action: "RecebimentoManual.Confirmado",
      ActorId: session.usuario.id,
      ResourceId: receipt.id,
    });
    const receiptRowBefore = databaseRows(
      "ManualBookingReceipts",
      "BookingId",
      receiptBooking.id,
    );
    expect(receiptRowBefore).toHaveLength(1);
    expect(receiptRowBefore[0]).toMatchObject({
      BookingId: receiptBooking.id,
      CustomerId: sourceId,
      CustomerName: review!.firstCustomer.name,
      PriceCents: 5537,
      SnapshotState: "Personal",
    });
    const snapshotRowBefore = databaseRows(
      "BookingFinancialSnapshots",
      "BookingId",
      receiptBooking.id,
    );
    expect(snapshotRowBefore).toHaveLength(1);
    const completedBookingPath = `/api/v2/particular/agendamentos/${receiptBooking.id}`;
    const completedBookingBeforeResponse = await request.get(
      env.apiUrl + completedBookingPath,
      { headers },
    );
    expect(completedBookingBeforeResponse.status()).toBe(200);
    const completedBookingBefore = await completedBookingBeforeResponse.json();
    const projectionBookingBeforeResponse = await request.get(
      env.apiUrl + projectionPath,
      { headers },
    );
    expect(projectionBookingBeforeResponse.status()).toBe(200);
    const projectionBookingBefore =
      await projectionBookingBeforeResponse.json();
    const bookingRowBefore = databaseRows(
      "AgendamentosContextuais",
      "Id",
      receiptBooking.id,
    );
    const projectionRowBefore = databaseRows(
      "AgendamentosContextuais",
      "Id",
      projectionBooking.id,
    );
    const proposalRowBefore = databaseRows(
      "PropostasMudancaAtendimento",
      "Id",
      proposalId,
    );
    const proposalsForBookingBefore = databaseRows(
      "PropostasMudancaAtendimento",
      "BookingId",
      projectionBooking.id,
    );
    expect(proposalsForBookingBefore).toHaveLength(1);
    expect(proposalsForBookingBefore[0]).toMatchObject({
      Id: proposalId,
      BookingId: projectionBooking.id,
      Status: "Pending",
    });
    expect(bookingRowBefore[0]).toMatchObject({
      CustomerId: sourceId,
      IdentityCustomerId: sourceId,
      Status: "Concluido",
    });
    expect(projectionRowBefore[0]).toMatchObject({
      CustomerId: sourceId,
      IdentityCustomerId: sourceId,
      Status: "Agendado",
    });
    expect(proposalRowBefore[0]).toMatchObject({
      BookingId: projectionBooking.id,
      CustomerId: sourceId,
      IdentityCustomerId: sourceId,
      Status: "Pending",
    });

    await page.reload();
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
      .filter({ hasText: review!.firstCustomer.name })
      .filter({ hasText: review!.secondCustomer.name });
    await expect(row).toBeVisible();
    await row
      .getByRole("button", { name: "Prévia de unificação", exact: true })
      .click();
    const form = panel.getByRole("group", {
      name: "Escolhas para prévia de unificação",
      exact: true,
    });
    await expect(form).toBeVisible();
    await form
      .getByRole("combobox", { name: "Cadastro sobrevivente", exact: true })
      .selectOption(survivorId);
    const choices: Choices = {
      name: "Second",
      email: "First",
      mobile: "Second",
      active: "First",
    };
    const sources: Record<Field, string> = {
      name: survivorId,
      email: sourceId,
      mobile: survivorId,
      active: sourceId,
    };
    const labels: Record<Field, string> = {
      name: "Origem de Nome",
      email: "Origem de E-mail",
      mobile: "Origem de Celular",
      active: "Origem de Situação do cadastro",
    };
    for (const field of Object.keys(labels) as Field[])
      await form
        .getByRole("combobox", { name: labels[field], exact: true })
        .selectOption(choices[field]);
    const previewPath = `/api/v2/particular/clientes/revisoes/${review!.id}/previa-unificacao`;
    const previewResponsePromise = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === previewPath &&
        response.request().method() === "POST",
    );
    await form
      .getByRole("button", {
        name: "Consultar prévia de unificação",
        exact: true,
      })
      .click();
    const previewResponse = await previewResponsePromise;
    expect(previewResponse.status()).toBe(200);
    expect(previewResponse.headers()["cache-control"]).toContain("no-store");
    const previewInput = {
      reviewFingerprint: review!.reviewFingerprint,
      survivorCustomerId: survivorId,
      fields: {
        nameSourceCustomerId: sources.name,
        emailSourceCustomerId: sources.email,
        mobileSourceCustomerId: sources.mobile,
        activeSourceCustomerId: sources.active,
      },
    };
    expect(previewResponse.request().postDataJSON()).toEqual(previewInput);
    const preview = (await previewResponse.json()) as MergePreview;
    expect(preview).toMatchObject({
      contractVersion: "0.4",
      reviewId: review!.id,
      reviewFingerprint: review!.reviewFingerprint,
      survivorCustomerId: survivorId,
      sourceCustomerId: sourceId,
      result: {
        id: survivorId,
        name: review!.secondCustomer.name,
        email: review!.firstCustomer.email,
        mobile: review!.secondCustomer.mobile,
        active: true,
      },
      differingFields: ["name", "email", "active"],
    });
    expect(preview.previewDigest).toMatch(/^[0-9A-F]{64}$/);
    expect(preview.conflicts).toEqual([]);
    expect(
      preview.associations.find((item) => item.customerId === sourceId),
    ).toMatchObject({ bookings: 2, proposals: 1, reviews: 1 });
    expect(JSON.stringify(preview)).not.toContain(receipt.id);
    expect(JSON.stringify(preview)).not.toContain("priceCents");
    const savedReviewBeforeResponse = await request.get(
      `${env.apiUrl}/api/v2/particular/clientes/revisoes/${review!.id}`,
      { headers },
    );
    expect(savedReviewBeforeResponse.status()).toBe(200);
    expect((await savedReviewBeforeResponse.json()).status).toBe("Pending");
    const confirmPath = `/api/v2/particular/clientes/revisoes/${review!.id}/confirmar-unificacao`;
    const confirmResponsePromise = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === confirmPath &&
        response.request().method() === "POST",
    );
    await form
      .getByRole("button", { name: "Confirmar unificação", exact: true })
      .click();
    const confirmResponse = await confirmResponsePromise;
    expect(confirmResponse.status()).toBe(200);
    expect(confirmResponse.headers()["cache-control"]).toContain("no-store");
    expect(confirmResponse.request().postDataJSON()).toEqual({
      ...previewInput,
      previewDigest: preview.previewDigest,
    });
    const decision = (await confirmResponse.json()) as Review;
    expect(decision).toMatchObject({
      id: review!.id,
      status: "Merged",
      survivorCustomerId: survivorId,
      nameSourceCustomerId: sources.name,
      emailSourceCustomerId: sources.email,
      mobileSourceCustomerId: sources.mobile,
      activeSourceCustomerId: sources.active,
    });
    await expect(panel).toContainText(
      "A unificação foi registrada com as mesmas escolhas",
    );
    const persistedDecision = panel.getByRole("group", {
      name: "Decisão persistida de unificação",
      exact: true,
    });
    await expect(persistedDecision).toBeVisible();
    await expect(persistedDecision).toContainText("Unificação registrada");
    await expect(persistedDecision).toContainText(
      `Cadastro sobrevivente: ${review!.secondCustomer.name}`,
    );
    await expect(persistedDecision).toContainText(
      `Nome: ${review!.secondCustomer.name}`,
    );
    await expect(persistedDecision).toContainText(
      `E-mail: ${review!.firstCustomer.name}`,
    );
    await expect(persistedDecision).toContainText(
      `Celular: ${review!.secondCustomer.name}`,
    );
    await expect(persistedDecision).toContainText(
      `Situação: ${review!.firstCustomer.name}`,
    );

    const replayResponse = await request.post(`${env.apiUrl}${confirmPath}`, {
      headers,
      data: { ...previewInput, previewDigest: preview.previewDigest },
    });
    expect(replayResponse.status()).toBe(200);
    expect(replayResponse.headers()["cache-control"]).toContain("no-store");
    const replayDecision = (await replayResponse.json()) as Review;
    expect(replayDecision).toEqual(decision);

    const detailResponse = await request.get(
      `${env.apiUrl}/api/v2/particular/clientes/revisoes/${review!.id}`,
      { headers },
    );
    expect(detailResponse.status()).toBe(200);
    expect(detailResponse.headers()["cache-control"]).toContain("no-store");
    const detail = (await detailResponse.json()) as Review;
    expect(detail).toEqual(decision);
    const mergedReview = await findReview(
      request,
      headers,
      "Merged",
      created.map((customer) => customer.id),
    );
    expect(mergedReview).toEqual(decision);
    const customersAfterResponse = await request.get(env.apiUrl + basePath, {
      headers,
    });
    expect(customersAfterResponse.status()).toBe(200);
    const customersAfter = (await customersAfterResponse.json()) as Customer[];
    expect(customersAfter.some((customer) => customer.id === sourceId)).toBe(
      false,
    );
    expect(customersAfter).toContainEqual({
      id: survivorId,
      name: review!.secondCustomer.name,
      email: review!.firstCustomer.email,
      mobile: review!.secondCustomer.mobile,
      active: true,
    });

    const snapshotAfterResponse = await request.get(env.apiUrl + snapshotPath, {
      headers,
    });
    expect(snapshotAfterResponse.status()).toBe(200);
    expect(await snapshotAfterResponse.json()).toEqual(snapshot);
    const receiptAfterResponse = await request.get(env.apiUrl + receiptPath, {
      headers,
    });
    expect(receiptAfterResponse.status()).toBe(200);
    const receiptAfter = (await receiptAfterResponse.json()) as ReceiptPreview;
    expect(receiptAfter.status).toBe("Confirmed");
    expect(receiptAfter.customerId).toBe(sourceId);
    expect(receiptAfter.customerName).toBe(review!.firstCustomer.name);
    expect(receiptAfter.receipt).toEqual(receipt);
    const receiptsAfterResponse = await request.get(
      `${env.apiUrl}/api/v2/financeiro/recebimentos/atendimentos?context=Personal&limit=100`,
      { headers },
    );
    expect(receiptsAfterResponse.status()).toBe(200);
    const receiptsAfter = (await receiptsAfterResponse.json()) as {
      items: ReceiptPreview[];
    };
    expect(receiptsAfter.items).toContainEqual(
      expect.objectContaining({
        bookingId: receiptBooking.id,
        status: "Confirmed",
        receipt,
      }),
    );
    const completedBookingAfterResponse = await request.get(
      env.apiUrl + completedBookingPath,
      { headers },
    );
    expect(completedBookingAfterResponse.status()).toBe(200);
    expect(await completedBookingAfterResponse.json()).toEqual(
      completedBookingBefore,
    );
    const projectionBookingAfterResponse = await request.get(
      env.apiUrl + projectionPath,
      { headers },
    );
    expect(projectionBookingAfterResponse.status()).toBe(200);
    expect(await projectionBookingAfterResponse.json()).toEqual(
      projectionBookingBefore,
    );
    const proposalsAfterResponse = await request.get(proposalsPath, {
      headers,
    });
    expect(proposalsAfterResponse.status()).toBe(200);
    const proposalsAfter =
      (await proposalsAfterResponse.json()) as ProposalLookup;
    expect(proposalsAfter).toEqual(proposalsBefore);
    expect(proposalsAfter.proposal).toMatchObject({
      id: proposalId,
      bookingId: projectionBooking.id,
      status: "Pending",
    });
    expect(
      databaseRows("ManualBookingReceipts", "BookingId", receiptBooking.id),
    ).toEqual(receiptRowBefore);
    expect(
      databaseRows("BookingFinancialSnapshots", "BookingId", receiptBooking.id),
    ).toEqual(snapshotRowBefore);
    expect(databaseRows("AuditEvents", "ResourceId", receipt.id)).toEqual(
      receiptAuditBefore,
    );
    const bookingRowAfter = databaseRows(
      "AgendamentosContextuais",
      "Id",
      receiptBooking.id,
    );
    const projectionRowAfter = databaseRows(
      "AgendamentosContextuais",
      "Id",
      projectionBooking.id,
    );
    const proposalRowAfter = databaseRows(
      "PropostasMudancaAtendimento",
      "Id",
      proposalId,
    );
    const proposalsForBookingAfter = databaseRows(
      "PropostasMudancaAtendimento",
      "BookingId",
      projectionBooking.id,
    );
    expect(bookingRowAfter).toHaveLength(1);
    expect(bookingRowAfter[0]).toMatchObject({
      Id: receiptBooking.id,
      CustomerId: sourceId,
      IdentityCustomerId: survivorId,
      Status: "Concluido",
    });
    expect(projectionRowAfter).toHaveLength(1);
    expect(projectionRowAfter[0]).toMatchObject({
      Id: projectionBooking.id,
      CustomerId: sourceId,
      IdentityCustomerId: survivorId,
      Status: "Agendado",
    });
    expect(proposalRowAfter).toHaveLength(1);
    expect(proposalsForBookingAfter).toHaveLength(1);
    expect(proposalsForBookingAfter[0]).toMatchObject({
      Id: proposalId,
      BookingId: projectionBooking.id,
      Status: "Pending",
    });
    expect(proposalRowAfter[0]).toMatchObject({
      Id: proposalId,
      BookingId: projectionBooking.id,
      CustomerId: sourceId,
      IdentityCustomerId: survivorId,
      Status: "Pending",
    });
    expect(bookingRowAfter[0].CustomerId).toBe(bookingRowBefore[0].CustomerId);
    expect(projectionRowAfter[0].CustomerId).toBe(
      projectionRowBefore[0].CustomerId,
    );
    expect(proposalRowAfter[0].CustomerId).toBe(
      proposalRowBefore[0].CustomerId,
    );
    expect(withoutIdentityProjection(bookingRowAfter[0])).toEqual(
      withoutIdentityProjection(bookingRowBefore[0]),
    );
    expect(withoutIdentityProjection(projectionRowAfter[0])).toEqual(
      withoutIdentityProjection(projectionRowBefore[0]),
    );
    expect(withoutIdentityProjection(proposalRowAfter[0])).toEqual(
      withoutIdentityProjection(proposalRowBefore[0]),
    );

    const personalAuditResponse = await request.get(
      `${env.apiUrl}/api/v2/particular/auditoria?limit=100`,
      { headers },
    );
    expect(personalAuditResponse.status()).toBe(200);
    const personalAudit = (await personalAuditResponse.json()) as {
      items: { acao: string; recursoId: string }[];
    };
    expect(personalAudit.items).toContainEqual(
      expect.objectContaining({
        acao: "ClienteSemelhante.Unificado",
        recursoId: review!.id,
      }),
    );
    const mergeAudit = databaseRows("AuditEvents", "ResourceId", review!.id);
    expect(mergeAudit).toHaveLength(2);
    expect(
      mergeAudit.some((item) => item.Action === "ClienteSemelhante.Unificado"),
    ).toBe(true);
    const identityMembers = databaseRows(
      "CustomerIdentityMergeMember",
      "ReviewId",
      review!.id,
    );
    expect(identityMembers).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          CustomerId: sourceId,
          ReviewId: review!.id,
          Role: "Source",
        }),
        expect.objectContaining({
          CustomerId: survivorId,
          ReviewId: review!.id,
          Role: "Survivor",
        }),
      ]),
    );
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("customer-identity-merge-real.png"),
      fullPage: true,
      animations: "disabled",
    });
  });
}
