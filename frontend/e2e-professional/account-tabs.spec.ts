import { test, expect } from "@playwright/test";
import { mockApi, profile, respond } from "./mockApi";

test("card do plano mostra o erro do fuso e tenta de novo", async ({
  page,
}) => {
  let zoneUp = false;
  await mockApi(page, (route, url) => {
    if (url.pathname !== "/api/v2/fuso-horario") return undefined;
    return !zoneUp
      ? respond(
          route,
          { codigo: "FALHA", mensagem: "Não foi possível consultar o fuso." },
          500,
        )
      : respond(route, { timeZoneId: "Etc/UTC" });
  });
  await page.goto("/#/conta?aba=pagamentos");
  const alert = page.getByRole("alert");
  await expect(alert).toContainText("Não foi possível consultar o fuso.");
  await expect(page.getByRole("heading", { name: "Seu plano" })).toBeVisible();
  await expect(page.getByText(/Atendimentos em/)).toHaveCount(0);
  zoneUp = true;
  await alert.getByRole("button").click();
  await expect(alert).toHaveCount(0);
  await expect(page.getByText(/Atendimentos em/)).toBeVisible();
});

test("card do plano não mostra zero quando os atendimentos do mês falham", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/v2/particular/agendamentos"
      ? respond(route, { codigo: "FALHA", mensagem: "Falha na agenda." }, 500)
      : url.pathname === "/api/v2/particular/direitos"
        ? respond(route, {
            state: "Free",
            paidCycle: null,
            monthlyBookingLimit: 30,
          })
        : undefined,
  );
  await page.goto("/#/conta?aba=pagamentos");
  await expect(page.getByRole("alert")).toContainText("Falha na agenda.");
  await expect(page.locator(".acc-tiles")).not.toContainText("0 de 30");
});

test("nome do perfil é salvo sem espaços nas pontas", async ({ page }) => {
  let sent: { nome?: string } | null = null;
  await mockApi(page, (route, url) => {
    if (
      url.pathname === "/api/v2/minha-conta/perfil" &&
      route.request().method() === "PUT"
    ) {
      sent = route.request().postDataJSON();
      return respond(route, { ...profile, nome: "Nome novo" });
    }
    return undefined;
  });
  await page.goto("/#/conta");
  await page.getByLabel("Nome").fill("  Nome novo  ");
  await page.getByRole("button", { name: "Salvar perfil" }).click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Salvar" })
    .click();
  await expect(page.getByText("Perfil salvo.")).toBeVisible();
  expect(sent).toMatchObject({ nome: "Nome novo" });
});
