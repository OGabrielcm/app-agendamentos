import { mkdtemp, mkdir, rm, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { test, expect } from "@playwright/test";
import { build } from "vite";

const frontendRoot = fileURLToPath(new URL("../", import.meta.url));
let code: string;

test.beforeAll(async () => {
  await mkdir(path.join(frontendRoot, "test-results"), { recursive: true });
  const entryDirectory = await mkdtemp(
    path.join(frontendRoot, "test-results", "monetary-input-"),
  );
  const entryPath = path.join(entryDirectory, "entry.mjs");
  try {
    await writeFile(
      entryPath,
      `
import React from "react";
import { createRoot } from "react-dom/client";
import CompanyFinancialTerms from "../../src/features/financeiro/CompanyFinancialTerms.tsx";
const posts = [];
const base = "/api/v2/empresas/company/vinculos/membership/termos-financeiros";
const api = async (requestPath, options = {}) => {
  if (options.method === "POST") {
    if (requestPath !== base) throw new Error("Unexpected POST path");
    posts.push(JSON.parse(options.body));
    return {};
  }
  if (requestPath === base) return [];
  if (requestPath === "/api/v2/empresas/company/termos-financeiros/vinculos")
    return [{ id: "membership", userId: "professional", name: "Profissional QA", role: "Profissional", status: "Ativo" }];
  if (requestPath.startsWith(base + "/vigente?")) return null;
  throw new Error("Unexpected API path " + requestPath);
};
window.monetaryPosts = posts;
createRoot(document.getElementById("root")).render(React.createElement(CompanyFinancialTerms, {
  api, companyId: "company", userId: "owner", owner: true, zone: "UTC"
}));
`,
    );
    const result = await build({
      root: frontendRoot,
      configFile: false,
      plugins: [react()],
      define: { "process.env.NODE_ENV": '"production"' },
      build: {
        write: false,
        minify: false,
        lib: { entry: entryPath, name: "MonetaryInput", formats: ["iife"] },
      },
    });
    const bundle = Array.isArray(result) ? result[0] : result;
    const chunk = bundle.output.find((item) => item.type === "chunk");
    if (!chunk || chunk.type !== "chunk")
      throw new Error("O bundle do formulário monetário não foi gerado.");
    code = chunk.code;
  } finally {
    await rm(entryDirectory, { recursive: true, force: true });
  }
});

for (const width of [1440, 390]) {
  test.describe(`entrada monetária com API simulada em ${width}px`, () => {
    test.use({ viewport: { width, height: 1000 } });

    for (const scenario of ["rent", "commission", "both", "limits"]) {
      test(`${scenario} preserva texto e payload`, async ({ page }) => {
        await page.setContent('<div id="root"></div>');
        await page.addScriptTag({ content: code });
        await expect(
          page.getByRole("region", { name: "Condições do vínculo" }),
        ).toBeVisible();
        await page
          .getByRole("combobox", {
            name: "Profissional do acordo",
            exact: true,
          })
          .selectOption("membership");
        await page
          .getByLabel("Data futura de vigência", { exact: true })
          .fill("2099-01-01");
        await page
          .getByRole("combobox", {
            name: "Ausência exige aprovação da empresa?",
            exact: true,
          })
          .selectOption("yes");
        await page
          .getByLabel("Incluir condições monetárias", { exact: true })
          .check();
        await page.getByLabel("Incluir aluguel", { exact: true }).check();
        await page.getByLabel("Incluir comissão", { exact: true }).check();
        const rent = page.getByLabel("Valor do aluguel (R$)", { exact: true });
        const commission = page.getByLabel("Percentual da comissão (%)", {
          exact: true,
        });
        const submit = page.getByRole("button", {
          name: "Propor condições do acordo",
          exact: true,
        });
        await page
          .getByRole("combobox", {
            name: "Periodicidade do aluguel",
            exact: true,
          })
          .selectOption("Monthly");
        await page
          .getByRole("combobox", { name: "Base da comissão", exact: true })
          .selectOption("Concluded");
        await page
          .getByRole("combobox", {
            name: "Periodicidade do acerto",
            exact: true,
          })
          .selectOption("Fortnightly");
        const rentValue =
          scenario === "rent"
            ? "0000000000001,239"
            : scenario === "limits"
              ? "9999999999,99"
              : scenario === "both"
                ? "00000000000123,45"
                : "123,45";
        const commissionValue =
          scenario === "commission"
            ? "00000,12345"
            : scenario === "limits"
              ? "100,0000"
              : scenario === "both"
                ? "000012,3456"
                : "12,3456";
        await rent.focus();
        await page.keyboard.insertText(rentValue);
        await commission.focus();
        await page.keyboard.insertText(commissionValue);
        await expect(rent).toHaveValue(rentValue);
        await expect(commission).toHaveValue(commissionValue);
        if (scenario === "rent" || scenario === "commission") {
          await expect(scenario === "rent" ? rent : commission).toHaveAttribute(
            "aria-invalid",
            "true",
          );
          await expect(submit).toBeDisabled();
          await page.locator("form").evaluate((form) => {
            (form as HTMLFormElement).requestSubmit();
          });
          expect(
            await page.evaluate(
              () =>
                (window as Window & { monetaryPosts: unknown[] }).monetaryPosts,
            ),
          ).toEqual([]);
        } else {
          await expect(submit).toBeEnabled();
          await submit.click();
          expect(
            await page.evaluate(
              () =>
                (window as Window & { monetaryPosts: unknown[] }).monetaryPosts,
            ),
          ).toEqual([
            {
              effectiveFrom: "2099-01-01",
              requiresAbsenceApproval: true,
              monetaryTerms: {
                rentCents: scenario === "limits" ? 999999999999 : 12345,
                rentPeriod: "Monthly",
                commissionPercent: scenario === "limits" ? 100 : 12.3456,
                commissionBasis: "Concluded",
                settlementPeriod: "Fortnightly",
              },
            },
          ]);
        }
      });
    }
  });
}
