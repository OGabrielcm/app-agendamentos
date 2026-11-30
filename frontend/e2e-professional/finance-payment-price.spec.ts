import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const bookingId = "11111111-1111-4111-8111-111111111111";
const receiptPath = `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`;

function receivable(id: string, customerName: string, priceCents: number) {
  return {
    bookingId: id,
    date: "2026-11-02",
    startTime: "10:00:00",
    customerId: `c-${id}`,
    customerName,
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

function summary(
  priceCents: number,
  receivables = [receivable(bookingId, "Ana Lima", priceCents)],
) {
  return {
    from: "2026-11-01",
    to: "2026-11-30",
    received: { cents: 0, count: 0 },
    receivable: { cents: priceCents, count: 1 },
    scheduled: { cents: 0, count: 0 },
    missed: { cents: 0, count: 0 },
    byMethod: [],
    byDay: [],
    receivables,
    movements: [],
  };
}

async function staleList(page: Page, from: number, to: number) {
  let listPrice = from;
  const posted: Record<string, unknown>[] = [];
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    const method = route.request().method();
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/resumo")
      return respond(route, summary(listPrice));
    if (path === receiptPath && method === "GET") {
      listPrice = to;
      return respond(route, {
        customerId: "c1",
        customerName: "Ana Lima",
        serviceId: "s1",
        serviceName: "Corte",
        priceCents: to,
        receivers: [
          { receiverKind: "Personal", canConfirm: true, blockingReasons: [] },
        ],
        blockingReasons: [],
      });
    }
    if (path === receiptPath && method === "POST") {
      const body = route.request().postDataJSON();
      if (body.discountCents >= body.expectedPriceCents)
        return respond(route, { codigo: "VALIDACAO" }, 400);
      posted.push(body);
      return respond(route, { state: "Confirmed" });
    }
    return undefined;
  });
  await page.goto(`/#/financeiro?pagar=${bookingId}`);
  return posted;
}

test("preço alterado depois da lista não registra total diferente do exibido", async ({
  page,
}) => {
  const posted = await staleList(page, 10000, 12000);
  const panel = page.getByRole("dialog", { name: "Registrar pagamento" });
  await panel.getByRole("button", { name: "Crédito" }).click();
  await panel.getByLabel("Desconto (opcional)").fill("2000");
  await expect(panel.locator(".fin-total")).toContainText("R$ 80,00");
  await panel.getByRole("button", { name: "Confirmar pagamento" }).click();

  await expect(
    panel.getByText(
      "O valor deste atendimento mudou para R$ 120,00. Confira o total e confirme de novo.",
    ),
  ).toBeVisible();
  expect(posted).toHaveLength(0);
  await expect(panel.locator(".fin-total")).toContainText("R$ 100,00");
  await expect(panel.getByLabel("Desconto (opcional)")).toHaveValue("20,00");
  await expect(panel.getByRole("button", { name: "Crédito" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );

  await panel.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(page.locator(".fin-notice")).toContainText(
    "Pagamento de Ana Lima registrado: R$ 100,00 no Crédito.",
  );
  expect(posted).toHaveLength(1);
  expect(posted[0]).toMatchObject({
    expectedPriceCents: 12000,
    discountCents: 2000,
    paymentMethod: "Credito",
  });
});

test("desconto é conferido contra o preço atual do atendimento", async ({
  page,
}) => {
  const posted = await staleList(page, 10000, 8000);
  const panel = page.getByRole("dialog", { name: "Registrar pagamento" });
  await panel.getByLabel("Desconto (opcional)").fill("9000");
  await panel.getByRole("button", { name: "Confirmar pagamento" }).click();

  await expect(
    panel.getByText("O valor deste atendimento mudou para R$ 80,00."),
  ).toBeVisible();
  await expect(panel.locator(".fin-sum")).toContainText("R$ 80,00");

  await panel.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(
    panel.getByText("O desconto precisa ser menor que o valor do serviço."),
  ).toBeVisible();
  expect(posted).toHaveLength(0);
});

test("pagamento que saiu da lista fecha o painel sem passar os dados a outro atendimento", async ({
  page,
}) => {
  const other = receivable(
    "22222222-2222-4222-8222-222222222222",
    "Bruno Costa",
    5000,
  );
  let list = [receivable(bookingId, "Ana Lima", 10000), other];
  const posted: Record<string, unknown>[] = [];
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    const method = route.request().method();
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/resumo")
      return respond(route, summary(10000, list));
    if (path.endsWith("/recebimento") && method === "GET")
      return respond(route, {
        customerId: "c1",
        customerName: "Ana Lima",
        serviceId: "s1",
        serviceName: "Corte",
        priceCents: 10000,
        receivers: [
          { receiverKind: "Personal", canConfirm: true, blockingReasons: [] },
        ],
        blockingReasons: [],
      });
    if (path.endsWith("/recebimento") && method === "POST") {
      posted.push(route.request().postDataJSON());
      list = [other];
      return respond(
        route,
        { codigo: "RECEIPT_ALREADY_CONFIRMED", mensagem: "Já recebido." },
        409,
      );
    }
    return undefined;
  });
  await page.goto("/#/financeiro");
  await page.getByRole("button", { name: "Registrar pagamento" }).click();
  const panel = page.getByRole("dialog", { name: "Registrar pagamento" });
  await expect(panel.getByLabel("Atendimento")).toHaveValue(bookingId);
  await panel.getByRole("button", { name: "Dinheiro" }).click();
  await panel.getByLabel("Desconto (opcional)").fill("3000");
  await panel.getByRole("button", { name: "Confirmar pagamento" }).click();

  await expect(panel).toBeHidden();
  expect(posted).toHaveLength(1);
  expect(posted[0]).toMatchObject({ discountCents: 3000 });
});
