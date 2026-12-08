import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

test("temas aparecem com os nomes das cores e mantêm o identificador salvo", async ({
  page,
}) => {
  await mockApi(page);
  await page.addInitScript(() =>
    localStorage.setItem("agenda-visual", "elegant-luxury"),
  );
  await page.goto("/#/conta");
  const themes = page.getByRole("group", { name: "Tema" });
  await expect(themes.getByRole("button")).toHaveText([
    "Floresta",
    "Mar",
    "Carmim",
    "Areia",
  ]);
  await expect(themes.getByRole("button", { name: "Carmim" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await themes.getByRole("button", { name: "Mar" }).click();
  await expect
    .poll(() => page.evaluate(() => localStorage.getItem("agenda-visual")))
    .toBe("twitter");
  await expect(page.locator("html")).toHaveAttribute("data-theme", "twitter");
});

test("a página reserva o espaço da barra de rolagem", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  expect(
    await page.evaluate(
      () => getComputedStyle(document.documentElement).scrollbarGutter,
    ),
  ).toBe("stable");
});

test("o triângulo das perguntas frequentes fica dentro da caixa", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/auth/session"
      ? respond(route, { codigo: "NAO_AUTENTICADO" }, 401)
      : url.pathname === "/api/acesso/recursos"
        ? respond(route, { cadastro: true, recuperacaoSenha: true })
        : undefined,
  );
  await page.goto("/");
  const summaries = page.locator(".landing-faq-list summary");
  await expect(summaries.first()).toBeVisible();
  const styles = await summaries.evaluateAll((items) =>
    items.map((item) => getComputedStyle(item).listStylePosition),
  );
  expect(styles.length).toBeGreaterThan(0);
  expect(new Set(styles)).toEqual(new Set(["inside"]));
});
