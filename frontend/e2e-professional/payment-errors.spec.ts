import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const bookingId = "11111111-1111-4111-8111-111111111111";

function receivable(priceCents: number) {
  return {
    bookingId,
    date: "2026-01-05",
    startTime: "09:00:00",
    customerId: "c1",
    customerName: "Cliente Sintética",
    customerMobile: "5585999990000",
    serviceName: "Corte",
    status: "AReceber",
    priceCents,
    paymentMethod: null,
    discountCents: 0,
    amountCents: null,
    paidAtUtc: null,
  };
}

function summary(priceCents: number) {
  const zero = { cents: 0, count: 0 };
  return {
    from: "2026-01-01",
    to: "2026-01-31",
    received: zero,
    receivable: { cents: priceCents, count: 1 },
    scheduled: zero,
    missed: zero,
    byMethod: [],
    byDay: [],
    receivables: [receivable(priceCents)],
    movements: [],
  };
}

async function open(
  page: Page,
  listCents: number,
  previewCents: number,
  posts: unknown[],
) {
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        canReadFinancialHistory: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/chave-pix")
      return respond(route, { pixKey: null });
    if (path === "/api/v2/financeiro/resumo")
      return respond(route, summary(listCents));
    if (path === `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`) {
      if (route.request().method() === "POST") {
        posts.push(route.request().postDataJSON());
        return respond(route, { state: "Confirmed" });
      }
      return respond(route, {
        customerId: "c1",
        customerName: "Cliente Sintética",
        serviceId: "s1",
        serviceName: "Corte",
        priceCents: previewCents,
        receivers: [
          { receiverKind: "Personal", canConfirm: true, blockingReasons: [] },
        ],
        blockingReasons: [],
      });
    }
    return undefined;
  });
  await page.goto("/#/financeiro");
  await page.getByRole("button", { name: "Registrar pagamento" }).click();
}

test("preço zero mostra o motivo de preço zero", async ({ page }) => {
  const posts: unknown[] = [];
  await open(page, 0, 0, posts);
  await page.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Atendimento com preço zero não pode ser registrado.",
  );
  expect(posts).toEqual([]);
});

test("erro de bloqueio continua visível depois de recarregar o resumo", async ({
  page,
}) => {
  let summaries = 0;
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        canReadFinancialHistory: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/resumo") {
      summaries++;
      return respond(route, summary(12000));
    }
    if (path === `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`)
      return respond(route, {
        customerId: "c1",
        customerName: "Cliente Sintética",
        serviceId: "s1",
        serviceName: "Corte",
        priceCents: 12000,
        receivers: [
          {
            receiverKind: "Personal",
            canConfirm: false,
            blockingReasons: ["PERSONAL_FINANCIAL_RIGHT_REQUIRED"],
          },
        ],
        blockingReasons: [],
      });
    return undefined;
  });
  await page.goto("/#/financeiro");
  await page.getByRole("button", { name: "Registrar pagamento" }).click();
  await page.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect.poll(() => summaries).toBe(2);
  await expect(page.getByRole("alert")).toHaveText(
    "Registrar pagamento faz parte do plano pago.",
  );
});

test("aviso de resultado incerto continua visível quando o atendimento sai da lista", async ({
  page,
}) => {
  let summaries = 0;
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        canReadFinancialHistory: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/resumo") {
      summaries++;
      return respond(
        route,
        summaries === 1
          ? summary(12000)
          : {
              ...summary(12000),
              receivables: [],
              receivable: { cents: 0, count: 0 },
            },
      );
    }
    if (path.startsWith("/api/v2/financeiro/recebimentos/comandos/"))
      return respond(route, { codigo: "FALHA", mensagem: "Falha" }, 503);
    if (path === `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`) {
      if (route.request().method() === "POST")
        return respond(route, { codigo: "FALHA", mensagem: "Falha" }, 503);
      return respond(route, {
        customerId: "c1",
        customerName: "Cliente Sintética",
        serviceId: "s1",
        serviceName: "Corte",
        priceCents: 12000,
        receivers: [
          { receiverKind: "Personal", canConfirm: true, blockingReasons: [] },
        ],
        blockingReasons: [],
      });
    }
    return undefined;
  });
  await page.goto("/#/financeiro");
  await page.getByRole("button", { name: "Registrar pagamento" }).click();
  await page.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect.poll(() => summaries).toBe(2);
  await expect(page.getByRole("alert")).toHaveText(
    "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.",
  );
});
