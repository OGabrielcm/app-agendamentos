import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

type Body = {
  mensagem?: string;
  confirmacao?: string;
  continuacao?: string;
  escolha?: string;
};

const reply = (overrides: Record<string, unknown>) => ({
  resposta: "",
  ferramenta: null,
  situacao: null,
  erro: false,
  dados: null,
  confirmacao: null,
  continuacao: null,
  ...overrides,
});

async function chatApi(page: Page) {
  const sent: Body[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname !== "/api/v2/assistente/conversa") return undefined;
    const body = route.request().postDataJSON() as Body;
    sent.push(body);
    if (body.confirmacao === "codigo-1")
      return respond(
        route,
        reply({
          resposta: "Pronto: Corte para Ana Souza marcado.",
          ferramenta: "criar_atendimento",
          situacao: "criado",
        }),
      );
    if (body.continuacao === "cont-1" && body.escolha === "c2")
      return respond(
        route,
        reply({
          resposta: "Confirma Corte para Ana Lima em 12/11 às 14:00?",
          ferramenta: "criar_atendimento",
          situacao: "aguardando_confirmacao",
          confirmacao: "codigo-1",
        }),
      );
    if (body.mensagem?.startsWith("Marcar"))
      return respond(
        route,
        reply({
          resposta: "Encontrei mais de uma Ana. Qual delas?",
          ferramenta: "criar_atendimento",
          situacao: "escolher_cliente",
          continuacao: "cont-1",
          dados: {
            situacao: "escolher_cliente",
            opcoes: [
              { id: "c1", nome: "Ana Souza", ultimoAtendimento: null },
              { id: "c2", nome: "Ana Lima", ultimoAtendimento: "2026-10-20" },
            ],
          },
        }),
      );
    if (body.mensagem === "falha") return respond(route, {}, 500);
    return respond(
      route,
      reply({
        resposta: "De 01/08/2026 a 31/10/2026: recebido R$ 1.200,00.",
        ferramenta: "resumo_financeiro",
      }),
    );
  });
  return sent;
}

test("o botão flutuante abre o painel e a conversa continua na tela cheia", async ({
  page,
}) => {
  const sent = await chatApi(page);
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page.getByRole("button", { name: "Abrir assistente" }).click();
  const sheet = page.getByRole("dialog", { name: "Assistente" });
  await expect(sheet).toBeVisible();
  await sheet
    .getByRole("button", { name: "Como foi meu balanço nos últimos 3 meses?" })
    .click();
  await expect(sheet.getByText("recebido R$ 1.200,00")).toBeVisible();
  expect(sent).toEqual([
    { mensagem: "Como foi meu balanço nos últimos 3 meses?" },
  ]);

  await sheet.getByRole("link", { name: "Abrir em tela cheia" }).click();
  await expect(sheet).toBeHidden();
  await expect(
    page.getByRole("heading", { name: "Converse com o Atendaly" }),
  ).toBeVisible();
  await expect(page.getByText("recebido R$ 1.200,00")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Abrir assistente" }),
  ).toHaveCount(0);
});

test("escolha e confirmação só gravam quando a pessoa confirma", async ({
  page,
}) => {
  const sent = await chatApi(page);
  await page.goto("/#/assistente");
  const input = page.getByLabel("Mensagem para o assistente");
  await input.fill("Marcar corte para Ana amanhã às 14:00");
  await input.press("Enter");
  await expect(page.getByText("Encontrei mais de uma Ana.")).toBeVisible();
  await page.getByRole("button", { name: /Ana Lima/ }).click();
  await expect(page.getByText("Confirma Corte para Ana Lima")).toBeVisible();
  await expect(page.getByRole("button", { name: /Ana Lima/ })).toHaveCount(0);
  expect(sent.at(-1)).toEqual({ continuacao: "cont-1", escolha: "c2" });

  await page.getByRole("button", { name: "Confirmar" }).click();
  await expect(
    page.getByText("Pronto: Corte para Ana Souza marcado."),
  ).toBeVisible();
  expect(sent.at(-1)).toEqual({ confirmacao: "codigo-1" });
  await expect(page.getByRole("button", { name: "Confirmar" })).toHaveCount(0);
  expect(sent).toHaveLength(3);
});

test("cancelar não envia nada e erro aparece na conversa", async ({ page }) => {
  const sent = await chatApi(page);
  await page.goto("/#/assistente");
  const input = page.getByLabel("Mensagem para o assistente");
  await input.fill("Marcar corte para Ana amanhã às 14:00");
  await input.press("Enter");
  await page.getByRole("button", { name: /Ana Lima/ }).click();
  await page.getByRole("button", { name: "Cancelar" }).click();
  await expect(page.getByText("Tudo bem, nada foi marcado.")).toBeVisible();
  expect(sent).toHaveLength(2);

  await input.fill("falha");
  await input.press("Enter");
  await expect(page.locator(".chat-turn.error")).toHaveCount(1);
  await expect(page.getByLabel("Mensagem para o assistente")).toBeEnabled();
});

test("no celular o painel sobe de baixo e fica acima da navegação", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await chatApi(page);
  await page.goto("/#/financeiro");
  const fab = page.getByRole("button", { name: "Abrir assistente" });
  await expect(fab).toBeVisible();
  const nav = page.getByRole("navigation", { name: "Navegação no celular" });
  const fabBox = (await fab.boundingBox())!;
  const navBox = (await nav.boundingBox())!;
  expect(fabBox.y + fabBox.height).toBeLessThanOrEqual(navBox.y);
  await fab.click();
  const sheet = page.getByRole("dialog", { name: "Assistente" });
  await expect(sheet).toBeVisible();
  const sheetBox = (await sheet.boundingBox())!;
  expect(Math.round(sheetBox.y + sheetBox.height)).toBeGreaterThanOrEqual(843);
  await page.keyboard.press("Escape");
  await expect(sheet).toBeHidden();
});
