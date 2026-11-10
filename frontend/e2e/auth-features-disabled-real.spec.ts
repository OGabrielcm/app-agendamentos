import { test, expect } from "@playwright/test";
import { existsSync, readFileSync } from "node:fs";
import path from "node:path";

const manifestPath =
  process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json");
if (!existsSync(manifestPath))
  throw new Error("A jornada exige manifesto sintético QA_ENV_FILE.");

const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  apiUrl: string;
  uiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
};

for (const address of [env.apiUrl, env.uiUrl]) {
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
  throw new Error("Use o ambiente descartável de QA com IA desligada.");

const apiBase = env.apiUrl.replace(/\/+$/, "");
const uiBase = env.uiUrl.replace(/\/+$/, "");
const requestHeaders = { "X-Agenda-Request": "1" };
const loginBaseline = {
  rootClass: "login-page",
  sections: ["login-story", "login-form-side"],
  heading: "Vamos organizaro seu dia?",
  labels: ["E-mail", "Senha"],
  fields: [
    { type: "email", autocomplete: "username", maxLength: 256 },
    { type: "password", autocomplete: "current-password", maxLength: 1024 },
  ],
  submit: "Entrar na agenda",
  help: "Precisa de acesso ou esqueceu a senha?Fale com o responsável pela sua conta.",
  links: [],
};

async function loginSnapshot(page: import("@playwright/test").Page) {
  return page.locator("main.login-page").evaluate((element) => ({
    rootClass: element.className,
    sections: Array.from(element.children).map((child) => child.className),
    heading: element
      .querySelector("h2")
      ?.textContent?.replace(/\s+/g, " ")
      .trim(),
    labels: Array.from(element.querySelectorAll("label")).map((label) =>
      label.textContent?.replace(/\s+/g, " ").trim(),
    ),
    fields: Array.from(element.querySelectorAll("input")).map((input) => ({
      type: input.type,
      autocomplete: input.autocomplete,
      maxLength: input.maxLength,
    })),
    submit: element
      .querySelector("form button")
      ?.textContent?.replace(/\s+/g, " ")
      .trim(),
    help: element
      .querySelector(".login-help")
      ?.textContent?.replace(/\s+/g, " ")
      .trim(),
    links: Array.from(element.querySelectorAll("a")).map((link) => link.href),
  }));
}

test("recursos desligados retornam false e os pedidos públicos não criam fluxos", async ({
  request,
}) => {
  const resources = await request.get(apiBase + "/api/acesso/recursos", {
    headers: requestHeaders,
  });
  expect(resources.status()).toBe(200);
  expect(await resources.json()).toEqual({
    cadastro: false,
    recuperacaoSenha: false,
  });

  const registration = await request.post(apiBase + "/api/acesso/cadastro", {
    headers: requestHeaders,
    data: {
      nome: "Pessoa sintética",
      email: "signup-stage4@example.invalid",
      aceiteVersao: "stage4-synthetic",
    },
  });
  expect(registration.status()).toBe(404);

  const recovery = await request.post(apiBase + "/api/acesso/recuperar-senha", {
    headers: requestHeaders,
    data: { email: "recovery-stage4@example.invalid" },
  });
  expect(recovery.status()).toBe(404);
});

for (const route of ["cadastro", "esqueci-senha", "verificar-email"]) {
  test(
    "rota #" + route + " preserva o login sem ativar o formulário novo",
    async ({ page }) => {
      const resourcesResponses: number[] = [];
      page.on("response", (response) => {
        if (
          new URL(response.url()).pathname === "/api/acesso/recursos" &&
          response.request().method() === "GET"
        )
          resourcesResponses.push(response.status());
      });
      await page.goto(uiBase + "/#/" + route);
      await expect(
        page.getByRole("button", { name: "Entrar na agenda" }),
      ).toBeVisible();
      await expect(page.locator("main.login-page")).toBeVisible();
      expect(await loginSnapshot(page)).toEqual(loginBaseline);
      expect(resourcesResponses.length).toBeGreaterThan(0);
      expect(resourcesResponses.every((status) => status === 200)).toBe(true);
      await expect(page.getByLabel("E-mail")).toHaveCount(1);
      await expect(page.getByLabel("Senha")).toHaveCount(1);
      await expect(page.getByLabel("Nome")).toHaveCount(0);
      await expect(page.getByRole("checkbox")).toHaveCount(0);
      await expect(
        page.getByRole("heading", { name: "Esqueci minha senha" }),
      ).toHaveCount(0);
      await expect(page.locator("main.login-page a")).toHaveCount(0);
    },
  );
}

test("login direto mantém o DOM de referência sem links novos", async ({
  page,
}) => {
  await page.goto(uiBase + "/#/login");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  expect(await loginSnapshot(page)).toEqual(loginBaseline);
  await expect(page.locator("main.login-page a")).toHaveCount(0);
});
