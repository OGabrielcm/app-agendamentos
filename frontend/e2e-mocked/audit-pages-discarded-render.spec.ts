import { test, expect } from "@playwright/test";

test("render descartado com outro contexto não deixa a consulta presa", async ({
  page,
}) => {
  await page.goto("/e2e-mocked/fixtures/audit-pages.html");
  const panel = page.getByRole("region", { name: "Auditoria sintética" });
  await panel.getByRole("button", { name: "Consultar auditoria" }).click();
  await expect(panel.getByRole("status")).toHaveText("Consultando registros…");
  await page.getByRole("button", { name: "Trocar contexto" }).click();
  await expect
    .poll(() =>
      page.evaluate(
        () => (window as unknown as { harness: { held: number } }).harness.held,
      ),
    )
    .toBeGreaterThan(0);
  await expect(page.getByText("Carregando")).toHaveCount(0);
  await page.evaluate(() =>
    (
      window as unknown as { answerAudit: (items: string[]) => void }
    ).answerAudit(["registro-do-contexto-atual"]),
  );
  await expect(panel.locator("article")).toHaveText([
    "registro-do-contexto-atual",
  ]);
  await expect(panel.getByRole("status")).toHaveCount(0);
  await expect(
    panel.getByRole("button", { name: "Consultar auditoria" }),
  ).toBeEnabled();
});
