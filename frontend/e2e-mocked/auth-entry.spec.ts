import { test, expect, type Page, type Route } from "@playwright/test";

type RecordedRequest = {
  method: string;
  path: string;
  body: unknown;
};

type AuthResources = {
  cadastro: boolean;
  recuperacaoSenha: boolean;
};

const privacyV1 = "https://legal.synthetic.invalid/privacy-v1";
const termsV1 = "https://legal.synthetic.invalid/terms-v1";
const privacyV2 = "https://legal.synthetic.invalid/privacy-v2";
const termsV2 = "https://legal.synthetic.invalid/terms-v2";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

function baselineSnapshot(value: {
  rootClass: string;
  sections: string[];
  heading: string;
  labels: string[];
  fields: Array<{ type: string; autocomplete: string; maxLength: number }>;
  submit: string;
  help: string;
  links: string[];
}) {
  return value;
}

async function installAuthMocks(
  page: Page,
  options: {
    resources?: AuthResources;
    resourcesStatus?: number;
    consultationStatus?: number;
    consultationBody?: unknown;
    staleFirstAcceptance?: boolean;
    wrongFirstPassword?: boolean;
    recoveryStatus?: number;
  } = {},
) {
  const requests: RecordedRequest[] = [];
  let definitionCount = 0;
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    const body = request.postData()
      ? JSON.parse(request.postData() || "null")
      : null;
    requests.push({ method, path, body });
    if (path === "/api/auth/session")
      return respond(
        route,
        { codigo: "NAO_AUTENTICADO", mensagem: "Sessão ausente." },
        401,
      );
    if (path === "/api/auth/login")
      return respond(route, {
        accessToken: "synthetic-access-token",
        expiresAt: "2099-01-01T00:00:00.000Z",
        usuario: { id: "synthetic-admin", nome: "Admin sintético" },
      });
    if (path === "/api/acesso/recursos")
      return respond(
        route,
        options.resources || { cadastro: false, recuperacaoSenha: false },
        options.resourcesStatus || 200,
      );
    if (path === "/api/acesso/cadastro/configuracao")
      return respond(route, {
        nomeApp: "Agenda sintética",
        aceiteVersao:
          options.staleFirstAcceptance && definitionCount > 0 ? "v2" : "v1",
        avisoPrivacidadeUrl:
          options.staleFirstAcceptance && definitionCount > 0
            ? privacyV2
            : privacyV1,
        termosUrl:
          options.staleFirstAcceptance && definitionCount > 0
            ? termsV2
            : termsV1,
      });
    if (path === "/api/acesso/cadastro")
      return respond(route, { accepted: true }, 202);
    if (path === "/api/acesso/cadastro/consultar")
      return respond(
        route,
        options.consultationBody || {
          nome: "Nome provisório",
          aceiteVersao: "v1",
          avisoPrivacidadeUrl: privacyV1,
          termosUrl: termsV1,
          nomeApp: "Agenda sintética",
        },
        options.consultationStatus || 200,
      );
    if (path === "/api/acesso/definir-senha") {
      definitionCount += 1;
      if (options.wrongFirstPassword && definitionCount === 1)
        return respond(
          route,
          {
            codigo: "SENHA_NAO_CONFERE",
            mensagem: "A senha não confere com a que você criou no cadastro.",
          },
          400,
        );
      if (options.staleFirstAcceptance && definitionCount === 1)
        return respond(
          route,
          {
            codigo: "AVISO_DESATUALIZADO",
            mensagem: "A versão vigente mudou.",
            aceiteVersao: "v2",
          },
          409,
        );
      return route.fulfill({ status: 204, body: "" });
    }
    if (path === "/api/acesso/recuperar-senha")
      return respond(route, { accepted: true }, options.recoveryStatus || 202);
    if (path === "/api/acesso/verificar-email")
      return route.fulfill({ status: 204, body: "" });
    return respond(
      route,
      {
        codigo: "RECURSO_NAO_ENCONTRADO",
        mensagem: "Registro não encontrado.",
      },
      404,
    );
  });
  return requests;
}

async function loginSnapshot(page: Page) {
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

const loginBaseline = baselineSnapshot({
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
});

test("login mantém o DOM de referência quando recursos estão desligados", async ({
  page,
}) => {
  const requests = await installAuthMocks(page);
  await page.goto("/#/login");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect
    .poll(
      () =>
        requests.filter((request) => request.path === "/api/acesso/recursos")
          .length,
    )
    .toBeGreaterThan(0);
  expect(await loginSnapshot(page)).toEqual(loginBaseline);
});

test("login mostra os links somente dos recursos ligados", async ({ page }) => {
  await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: true },
  });
  await page.goto("/#/login");
  const forgot = page.getByRole("link", { name: "Esqueci minha senha" });
  await expect(forgot).toBeVisible();
  await expect(page.getByRole("link", { name: "Criar conta" })).toBeVisible();
  await expect(page.locator(".login-help")).toHaveText(
    /Entrou por convite e ainda não confirmou seu e-mail\?\s*Fale com o responsável pela sua conta\./,
  );
  await page.getByRole("link", { name: "Criar conta" }).click();
  await expect(page).toHaveURL(/#\/cadastro$/);
  await expect(page.getByLabel("Nome")).toBeVisible();
  await page.goto("/#/login");
  await page.getByRole("link", { name: "Esqueci minha senha" }).click();
  await expect(page).toHaveURL(/#\/esqueci-senha$/);
  await expect(page.getByRole("button", { name: "Enviar link" })).toBeVisible();
});

test("login com só a recuperação ligada não oferece cadastro", async ({
  page,
}) => {
  await installAuthMocks(page, {
    resources: { cadastro: false, recuperacaoSenha: true },
  });
  await page.goto("/#/login");
  await expect(
    page.getByRole("link", { name: "Esqueci minha senha" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Criar conta" })).toHaveCount(0);
});

test("rota de cadastro desligada mostra o login original sem consultar configuração", async ({
  page,
}) => {
  const requests = await installAuthMocks(page);
  await page.goto("/#/cadastro");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  expect(await loginSnapshot(page)).toEqual(loginBaseline);
  expect(
    requests.some(
      (request) => request.path === "/api/acesso/cadastro/configuracao",
    ),
  ).toBe(false);
});

test("login em rota de cadastro desligada entra na agenda", async ({
  page,
}) => {
  await installAuthMocks(page);
  await page.goto("/#/cadastro");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await page.getByLabel("E-mail").fill("admin@synthetic.invalid");
  await page.getByLabel("Senha").fill("SenhaSintetica123!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();

  await expect(page).toHaveURL(/#\/agenda$/);
  await expect(page.locator(".app-shell")).toBeVisible();
  await expect(page.getByRole("link", { name: "Agenda" })).toHaveAttribute(
    "aria-current",
    "page",
  );
  await expect(page.locator("main.login-page")).toHaveCount(0);
});

test("falha ao consultar recursos mantém o login original", async ({
  page,
}) => {
  await installAuthMocks(page, { resourcesStatus: 500 });
  await page.goto("/#/esqueci-senha");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  expect(await loginSnapshot(page)).toEqual(loginBaseline);
});

test("verificação de e-mail exige recuperação de senha", async ({ page }) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: false },
  });
  await page.goto("/#/verificar-email?token=synthetic-verification-token");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Criar conta" })).toBeVisible();
  const snapshot = await loginSnapshot(page);
  expect({ ...snapshot, links: [] }).toEqual(loginBaseline);
  expect(snapshot.links).toEqual([expect.stringMatching(/#\/cadastro$/)]);
  expect(
    requests.some((request) => request.path === "/api/acesso/verificar-email"),
  ).toBe(false);
});

test("cadastro consulta textos legais e envia somente a versão da configuração", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: false },
  });
  await page.goto("/#/cadastro");
  await expect(
    page.getByRole("heading", { name: "Agenda sintética" }),
  ).toBeVisible();
  await page.getByLabel("Nome").fill("Pessoa sintética");
  await page.getByLabel("E-mail").fill("pessoa@synthetic.invalid");
  await page.getByLabel("Senha", { exact: true }).fill("curta");
  await page.getByLabel("Repita a senha").fill("curta");
  await expect(
    page
      .getByRole("list", { name: "Regras da senha" })
      .getByText("12 caracteres ou mais"),
  ).toBeVisible();
  const consent = page.getByRole("checkbox");
  await expect(consent).not.toBeChecked();
  await expect(
    page.getByRole("link", { name: "aviso de privacidade" }),
  ).toHaveAttribute("href", privacyV1);
  await expect(
    page.getByRole("link", { name: "termos de uso" }),
  ).toHaveAttribute("href", termsV1);
  await consent.check();
  await page.getByRole("button", { name: "Criar conta" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "A senha ainda precisa de: 12 caracteres ou mais",
  );
  expect(
    requests.some((request) => request.path === "/api/acesso/cadastro"),
  ).toBe(false);
  await page.getByLabel("Senha", { exact: true }).fill("SenhaNova123!");
  await page.getByLabel("Repita a senha").fill("SenhaNova124!");
  await page.getByRole("button", { name: "Criar conta" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "As duas senhas precisam ser iguais.",
  );
  await page.getByLabel("Repita a senha").fill("SenhaNova123!");
  await page.getByRole("button", { name: "Criar conta" }).click();
  await expect(
    page.getByText(
      "Se esse e-mail puder ser usado, enviaremos um link de confirmação em alguns minutos. Abra o link e digite a senha que você criou. Ele vale 24 horas.",
    ),
  ).toBeVisible();
  expect(
    requests.find((request) => request.path === "/api/acesso/cadastro"),
  ).toMatchObject({
    method: "POST",
    body: {
      nome: "Pessoa sintética",
      email: "pessoa@synthetic.invalid",
      senha: "SenhaNova123!",
      aceiteVersao: "v1",
    },
  });
});

test("confirmação de cadastro pede só a senha criada e avisa quando não confere", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: false },
    wrongFirstPassword: true,
    consultationBody: {
      nome: "Nome provisório",
      aceiteVersao: "v1",
      avisoPrivacidadeUrl: privacyV1,
      termosUrl: termsV1,
      nomeApp: "Agenda sintética",
      senhaDefinida: true,
    },
  });
  await page.goto("/#/ativar?source=signup&token=synthetic-signup-token");
  await expect(
    page.getByRole("heading", { name: "Confirme seu e-mail" }),
  ).toBeVisible();
  await expect(page.getByLabel("Nome")).toHaveCount(0);
  await expect(page.getByLabel("Repita a senha")).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Confirmar e-mail" }),
  ).toBeDisabled();
  await page.getByRole("checkbox").check();
  await page.getByLabel("Senha criada no cadastro").fill("SenhaErrada123!");
  await page.getByRole("button", { name: "Confirmar e-mail" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "Essa não é a senha criada no cadastro.",
  );
  await page.getByLabel("Senha criada no cadastro").fill("SenhaNova123!");
  await page.getByRole("button", { name: "Confirmar e-mail" }).click();
  await expect(
    page.getByRole("heading", { name: "E-mail confirmado" }),
  ).toBeVisible();
  const definitions = requests.filter(
    (request) => request.path === "/api/acesso/definir-senha",
  );
  expect(definitions[1].body).toMatchObject({
    token: "synthetic-signup-token",
    senha: "SenhaNova123!",
    nome: "Nome provisório",
    aceiteVersao: "v1",
  });
});

test("esqueci senha mostra a mesma resposta genérica após o pedido", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: false, recuperacaoSenha: true },
  });
  await page.goto("/#/esqueci-senha");
  await page.getByLabel("E-mail").fill("pessoa@synthetic.invalid");
  await page.getByRole("button", { name: "Enviar link" }).click();
  await expect(
    page.getByText(
      "Se houver uma conta com e-mail confirmado, enviaremos um link em alguns minutos. Ele vale 30 minutos. Contas que entraram por convite e não confirmaram o e-mail recuperam o acesso com o responsável.",
    ),
  ).toBeVisible();
  expect(
    requests.find((request) => request.path === "/api/acesso/recuperar-senha"),
  ).toMatchObject({
    method: "POST",
    body: { email: "pessoa@synthetic.invalid" },
  });
});

test("recuperação informa limite de tentativas recebido como 429", async ({
  page,
}) => {
  await installAuthMocks(page, {
    resources: { cadastro: false, recuperacaoSenha: true },
    recoveryStatus: 429,
  });
  await page.goto("/#/esqueci-senha");
  await page.getByLabel("E-mail").fill("pessoa@synthetic.invalid");
  await page.getByRole("button", { name: "Enviar link" }).click();
  await expect(
    page
      .getByRole("alert")
      .getByText("Muitas tentativas. Tente de novo em alguns minutos."),
  ).toBeVisible();
});

test("ativação de cadastro consulta o token sem consumir e atualiza aceite desatualizado", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: false },
    staleFirstAcceptance: true,
  });
  await page.goto("/#/ativar?source=signup&token=synthetic-signup-token");
  await expect(page.getByLabel("Nome")).toHaveValue("Nome provisório");
  expect(
    requests.find(
      (request) => request.path === "/api/acesso/cadastro/consultar",
    ),
  ).toMatchObject({
    method: "POST",
    body: { token: "synthetic-signup-token" },
  });
  await expect(
    requests.filter((request) => request.path === "/api/acesso/definir-senha"),
  ).toHaveLength(0);
  await page.getByLabel("Nova senha").fill("SenhaNova123!");
  await page.getByLabel("Repita a senha").fill("SenhaNova123!");
  await page.getByRole("checkbox").check();
  await page.getByRole("button", { name: "Definir senha" }).click();
  await expect(page.getByText(/aceite a versão atual/)).toBeVisible();
  await expect(page.getByRole("checkbox")).not.toBeChecked();
  await expect(
    page.getByRole("link", { name: "aviso de privacidade" }),
  ).toHaveAttribute("href", privacyV2);
  await page.getByRole("checkbox").check();
  await page.getByRole("button", { name: "Definir senha" }).click();
  await expect(
    page.getByRole("heading", { name: "E-mail confirmado" }),
  ).toBeVisible();
  const definitions = requests.filter(
    (request) => request.path === "/api/acesso/definir-senha",
  );
  expect(definitions).toHaveLength(2);
  expect(definitions[0].body).toMatchObject({
    token: "synthetic-signup-token",
    senha: "SenhaNova123!",
    nome: "Nome provisório",
    aceiteVersao: "v1",
  });
  expect(definitions[1].body).toMatchObject({
    token: "synthetic-signup-token",
    senha: "SenhaNova123!",
    nome: "Nome provisório",
    aceiteVersao: "v2",
  });
});

test("link de cadastro inválido nunca cai no fluxo administrativo de senha", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: true, recuperacaoSenha: false },
    consultationStatus: 400,
    consultationBody: {
      codigo: "LINK_INVALIDO",
      mensagem: "Este link não é válido ou já expirou.",
    },
  });
  await page.goto("/#/ativar?source=signup&token=synthetic-invalid-token");
  await expect(page.getByRole("alert")).toContainText(
    "Este link não é válido ou já expirou.",
  );
  expect(
    requests.some((request) => request.path === "/api/acesso/definir-senha"),
  ).toBe(false);
});

test("ativação administrativa mantém o fluxo legado sem consulta de cadastro", async ({
  page,
}) => {
  const requests = await installAuthMocks(page);
  await page.goto("/#/ativar?token=synthetic-admin-token");
  await page.getByLabel("Nova senha").fill("SenhaNova123!");
  await page.getByLabel("Repita a senha").fill("SenhaNova123!");
  await page.getByRole("button", { name: "Definir senha" }).click();
  await expect(
    page.getByRole("heading", { name: "Sua senha está pronta" }),
  ).toBeVisible();
  expect(
    requests.some(
      (request) => request.path === "/api/acesso/cadastro/consultar",
    ),
  ).toBe(false);
  expect(
    requests.find((request) => request.path === "/api/acesso/definir-senha"),
  ).toMatchObject({
    body: { token: "synthetic-admin-token", senha: "SenhaNova123!" },
  });
});

test("convite empresarial mantém o fluxo legado com os recursos desligados", async ({
  page,
}) => {
  const requests = await installAuthMocks(page);
  await page.goto("/#/ativar?source=company&token=synthetic-company-token");
  await page.getByLabel("Nova senha").fill("SenhaNova123!");
  await page.getByLabel("Repita a senha").fill("SenhaNova123!");
  await page.getByRole("button", { name: "Definir senha" }).click();
  await expect(
    page.getByText(
      "Depois de entrar, abra Empresas → Convites recebidos para aceitar ou recusar a proposta.",
    ),
  ).toBeVisible();
  expect(
    requests.some((request) => request.path === "/api/acesso/recursos"),
  ).toBe(false);
  expect(
    requests.some(
      (request) => request.path === "/api/acesso/cadastro/consultar",
    ),
  ).toBe(false);
});

test("verificação de e-mail consome somente o token de verificação", async ({
  page,
}) => {
  const requests = await installAuthMocks(page, {
    resources: { cadastro: false, recuperacaoSenha: true },
  });
  await page.goto("/#/verificar-email?token=synthetic-verification-token");
  await expect(page.getByText("E-mail confirmado.")).toBeVisible();
  expect(page.url()).toContain("#/verificar-email");
  expect(page.url()).not.toContain("synthetic-verification-token");
  expect(
    requests.filter(
      (request) => request.path === "/api/acesso/verificar-email",
    ),
  ).toEqual([
    {
      method: "POST",
      path: "/api/acesso/verificar-email",
      body: { token: "synthetic-verification-token" },
    },
  ]);
});
