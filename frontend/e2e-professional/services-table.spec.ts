import { test, expect } from "@playwright/test";
import { mockApi } from "./mockApi";

const hint =
  "Serviços indisponíveis não aparecem na hora de marcar um atendimento.";

test("lista serviços com cabeçalho e a dica abaixo", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/servicos");
  const head = page.locator(".pro-srow.pro-headrow");
  await expect(head).toHaveText(
    /Serviço\s*Tempo\s*Valor\s*Disponibilidade\s*Ações/,
  );
  const time = await head.getByText("Tempo").boundingBox();
  const pill = await page.locator(".pro-srow .pro-pill").first().boundingBox();
  expect(Math.abs(time!.x - pill!.x)).toBeLessThan(2);
  const actions = await head.getByText("Ações").boundingBox();
  const edit = await page.locator(".pro-srow .pro-edit").nth(1).boundingBox();
  expect(
    Math.abs(actions!.x + actions!.width - edit!.x - edit!.width),
  ).toBeLessThan(2);
  const card = await page.locator(".pro-card").boundingBox();
  const text = await page.getByText(hint).boundingBox();
  expect(text!.y).toBeGreaterThan(card!.y + card!.height);
});

test("cabe no celular sem rolar para os lados", async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await mockApi(page);
  await page.goto("/#/servicos");
  await expect(page.getByText("Design de sobrancelha com henna")).toBeVisible();
  await expect(page.locator(".pro-srow.pro-headrow")).toBeHidden();
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - window.innerWidth,
  );
  expect(overflow).toBeLessThanOrEqual(0);
});

for (const width of [800, 900, 1024, 1280]) {
  test(`mantém a disponibilidade em uma linha em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await mockApi(page);
    await page.goto("/#/servicos");
    const toggle = page.getByRole("switch", {
      name: "Disponível para agendar",
    });
    await expect(toggle.first()).toBeVisible();
    const lines = await toggle.first().evaluate((el) => {
      const range = document.createRange();
      range.selectNodeContents(el.lastChild!);
      return new Set([...range.getClientRects()].map((rect) => rect.top)).size;
    });
    expect(lines).toBe(1);
    const head = page.locator(".pro-srow.pro-headrow");
    const time = await head.getByText("Tempo").boundingBox();
    const pill = await page
      .locator(".pro-srow .pro-pill")
      .first()
      .boundingBox();
    expect(Math.abs(time!.x - pill!.x)).toBeLessThan(2);
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - window.innerWidth,
    );
    expect(overflow).toBeLessThanOrEqual(0);
  });
}
