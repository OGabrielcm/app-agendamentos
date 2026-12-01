import { test, expect } from "@playwright/test";
import type { Route } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

type Sent = { method: string; path: string; body: unknown };

const strongPassword = "Senha-Forte-123";

const session = {
  accessToken: "synthetic-login-session",
  expiresAt: new Date(Date.now() + 3600000).toISOString(),
  usuario: {
    id: "00000000-0000-0000-0000-000000000002",
    nome: "Bia Profissional",
  },
};

const signupConfiguration = {
  nomeApp: "Atendaly",
  aceiteVersao: "2026-10",
  avisoPrivacidadeUrl: "https://synthetic.invalid/privacidade",
  termosUrl: "https://synthetic.invalid/termos",
};

function loggedOut(route: Route, url: URL) {
  return url.pathname === "/api/auth/session"
    ? respond(route, { codigo: "NAO_AUTENTICADO" }, 401)
    : undefined;
}

function record(sent: Sent[], route: Route, url: URL) {
  const request = route.request();
  sent.push({
    method: request.method(),
    path: url.pathname,
    body: request.postData() ? request.postDataJSON() : null,
  });
}

test("login com sucesso envia e-mail e senha e abre a agenda", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/login") {
      record(sent, route, url);
      return respond(route, session);
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/login");
  await page.getByLabel("E-mail").fill("  bia@synthetic.invalid  ");
  await page.getByLabel("Senha").fill("Senha-Secreta-1!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();

  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await expect(
    page
      .getByRole("navigation", { name: "Navegação principal" })
      .getByRole("link", { name: "Agenda" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/auth/login",
      body: { email: "bia@synthetic.invalid", senha: "Senha-Secreta-1!" },
    },
  ]);
});

test("login com credenciais inválidas mostra o erro e continua na tela", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/login") {
      record(sent, route, url);
      return respond(
        route,
        {
          codigo: "CREDENCIAIS_INVALIDAS",
          mensagem: "E-mail ou senha incorretos.",
        },
        401,
      );
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/login");
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByLabel("Senha").fill("senha-errada");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();

  await expect(page.getByRole("alert")).toHaveText(
    "E-mail ou senha incorretos.",
  );
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeEnabled();
  await expect(page.getByLabel("E-mail")).toHaveValue("bia@synthetic.invalid");
  expect(sent).toHaveLength(1);
  expect(sent[0]).toMatchObject({
    method: "POST",
    path: "/api/auth/login",
    body: { email: "bia@synthetic.invalid", senha: "senha-errada" },
  });
});

test("login recusa resposta sem sessão válida", async ({ page }) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/auth/login"
      ? respond(route, { accessToken: "", usuario: null })
      : loggedOut(route, url),
  );
  await page.goto("/#/login");
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByLabel("Senha").fill("Senha-Secreta-1!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Não foi possível iniciar a sessão.",
  );
  await expect(page).toHaveURL(/#\/login$/);
});

test("sair encerra a sessão e volta ao login com aviso", async ({ page }) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/logout") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page.getByRole("button", { name: "Sair" }).click();

  await expect(page.getByRole("status")).toHaveText("Você saiu com segurança.");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  expect(sent).toEqual([
    { method: "POST", path: "/api/auth/logout", body: null },
  ]);
});

test("resposta 401 da API expira a sessão e avisa no login", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/logout") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    if (url.pathname === "/api/v2/particular/servicos")
      return respond(route, { codigo: "NAO_AUTENTICADO" }, 401);
    return undefined;
  });
  await page.goto("/#/servicos");

  await expect(page.getByRole("status")).toHaveText(
    "Sua sessão expirou. Entre novamente para continuar.",
  );
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ method: "POST", path: "/api/auth/logout" });
});

test("sessão que chega ao vencimento volta ao login sozinha", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/session")
      return respond(route, {
        ...session,
        expiresAt: new Date(Date.now() + 1500).toISOString(),
      });
    if (url.pathname === "/api/auth/logout") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await expect(page.getByRole("status")).toHaveText(
    "Sua sessão expirou. Entre novamente para continuar.",
  );
  await expect.poll(() => sent.length).toBe(1);
});

test("cadastro mostra os textos vigentes, valida e envia o aceite", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/cadastro/configuracao")
      return respond(route, signupConfiguration);
    if (url.pathname === "/api/acesso/cadastro") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/cadastro");
  await expect(page.getByRole("heading", { name: "Atendaly" })).toBeVisible();
  const submit = page.getByRole("button", { name: "Criar conta" });
  await expect(submit).toBeDisabled();
  await expect(
    page.getByRole("link", { name: "aviso de privacidade" }),
  ).toHaveAttribute("href", signupConfiguration.avisoPrivacidadeUrl);
  await expect(
    page.getByRole("link", { name: "termos de uso" }),
  ).toHaveAttribute("href", signupConfiguration.termosUrl);

  await page.getByLabel("Nome").fill("B");
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByLabel("Senha", { exact: true }).fill(strongPassword);
  await page.getByLabel("Repita a senha").fill(strongPassword);
  await page.getByLabel(/Li e aceito/).check();
  await submit.click();
  await expect(page.getByRole("alert")).toHaveText(
    "Informe um nome com pelo menos 2 caracteres.",
  );

  await page.getByLabel("Nome").fill("Bia Lima");
  await page.getByLabel("E-mail").fill("bia-sem-arroba");
  await submit.click();
  await expect(page.getByRole("alert")).toHaveText(
    "Informe um e-mail válido, como seu@email.com.",
  );

  await page.getByLabel("E-mail").fill("  bia@synthetic.invalid ");
  await page.getByLabel("Repita a senha").fill("Outra-Senha-123");
  await submit.click();
  await expect(page.getByRole("alert")).toHaveText(
    "As duas senhas precisam ser iguais.",
  );
  expect(sent).toHaveLength(0);

  await page.getByLabel("Repita a senha").fill(strongPassword);
  await submit.click();
  await expect(page.getByRole("status")).toContainText(
    "Se esse e-mail puder ser usado, enviaremos um link de confirmação",
  );
  await expect(page.getByLabel("Nome")).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/acesso/cadastro",
      body: {
        nome: "Bia Lima",
        email: "bia@synthetic.invalid",
        senha: strongPassword,
        aceiteVersao: "2026-10",
      },
    },
  ]);
});

test("cadastro com aviso desatualizado recarrega os textos e pede novo aceite", async ({
  page,
}) => {
  const sent: Sent[] = [];
  let outdated = false;
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/cadastro/configuracao")
      return respond(route, {
        ...signupConfiguration,
        aceiteVersao: outdated ? "2026-11" : "2026-10",
      });
    if (url.pathname === "/api/acesso/cadastro") {
      record(sent, route, url);
      if (sent.length === 2) return route.fulfill({ status: 204 });
      outdated = true;
      return respond(
        route,
        { codigo: "AVISO_DESATUALIZADO", mensagem: "Aviso desatualizado." },
        409,
      );
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/cadastro");
  await page.getByLabel("Nome").fill("Bia Lima");
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByLabel("Senha", { exact: true }).fill(strongPassword);
  await page.getByLabel("Repita a senha").fill(strongPassword);
  await page.getByLabel(/Li e aceito/).check();
  await page.getByRole("button", { name: "Criar conta" }).click();

  await expect(page.getByRole("alert")).toHaveText(
    "O aviso de privacidade e os termos foram atualizados. Revise os textos e aceite a versão atual.",
  );
  await expect(page.getByLabel(/Li e aceito/)).not.toBeChecked();
  await expect(
    page.getByRole("button", { name: "Criar conta" }),
  ).toBeDisabled();

  await page.getByLabel(/Li e aceito/).check();
  await page.getByRole("button", { name: "Criar conta" }).click();
  await expect(page.getByRole("status")).toContainText(
    "Se esse e-mail puder ser usado",
  );
  expect(sent.map((item) => item.body)).toEqual([
    {
      nome: "Bia Lima",
      email: "bia@synthetic.invalid",
      senha: strongPassword,
      aceiteVersao: "2026-10",
    },
    {
      nome: "Bia Lima",
      email: "bia@synthetic.invalid",
      senha: strongPassword,
      aceiteVersao: "2026-11",
    },
  ]);
});

test("cadastro desligado cai no login sem o link de criar conta", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/acesso/recursos"
      ? respond(route, { cadastro: false, recuperacaoSenha: true })
      : loggedOut(route, url),
  );
  await page.goto("/#/cadastro");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Criar conta" })).toHaveCount(0);
  await expect(
    page.getByRole("link", { name: "Esqueci minha senha" }),
  ).toBeVisible();
});

test("esqueci minha senha envia o e-mail e mostra a resposta genérica", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/recuperar-senha") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/login");
  await page.getByRole("link", { name: "Esqueci minha senha" }).click();
  await expect(page).toHaveURL(/#\/esqueci-senha$/);
  await expect(
    page.getByRole("heading", { name: "Esqueci minha senha" }),
  ).toBeVisible();
  await page.getByLabel("E-mail").fill(" bia@synthetic.invalid ");
  await page.getByRole("button", { name: "Enviar link" }).click();

  await expect(page.getByRole("status")).toContainText(
    "Se houver uma conta com e-mail confirmado, enviaremos um link",
  );
  await expect(page.getByLabel("E-mail")).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/acesso/recuperar-senha",
      body: { email: "bia@synthetic.invalid" },
    },
  ]);

  await page.getByRole("button", { name: "Voltar para entrar" }).click();
  await expect(page).toHaveURL(/#\/login$/);
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
});

test("esqueci minha senha avisa quando há excesso de tentativas", async ({
  page,
}) => {
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/recuperar-senha")
      return respond(route, { codigo: "LIMITE", mensagem: "Limite." }, 429);
    return loggedOut(route, url);
  });
  await page.goto("/#/esqueci-senha");
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByRole("button", { name: "Enviar link" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Muitas tentativas. Tente de novo em alguns minutos.",
  );
  await expect(page.getByLabel("E-mail")).toBeVisible();
});

test("recuperação desligada não oferece a tela de esqueci minha senha", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/acesso/recursos"
      ? respond(route, { cadastro: true, recuperacaoSenha: false })
      : loggedOut(route, url),
  );
  await page.goto("/#/esqueci-senha");
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Esqueci minha senha" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("link", { name: "Esqueci minha senha" }),
  ).toHaveCount(0);
});

test("verificar e-mail confirma o token e limpa o link", async ({ page }) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/verificar-email") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/verificar-email?token=tok-verificacao-1");

  await expect(page.getByRole("status")).toHaveText("E-mail confirmado.");
  await expect(page).toHaveURL(/#\/verificar-email$/);
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/acesso/verificar-email",
      body: { token: "tok-verificacao-1" },
    },
  ]);

  await page.getByRole("button", { name: "Ir para entrar" }).click();
  await expect(page).toHaveURL(/#\/login$/);
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
});

test("verificar e-mail com link inválido mostra o alerta", async ({ page }) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/verificar-email") {
      record(sent, route, url);
      return respond(route, { codigo: "LINK_INVALIDO" }, 400);
    }
    return loggedOut(route, url);
  });
  const invalid =
    "Este link não é válido ou já expirou. Solicite um novo link ao responsável pela sua conta.";
  await page.goto("/#/verificar-email?token=expirado");
  await expect(page.getByRole("alert")).toHaveText(invalid);
  expect(sent).toHaveLength(1);
  expect(sent[0].body).toEqual({ token: "expirado" });
});

test("verificar e-mail sem token mostra o alerta sem chamar a API", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/verificar-email") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/verificar-email");
  await expect(
    page.getByRole("heading", { name: "Verificar e-mail" }),
  ).toBeVisible();
  await expect(page.getByRole("alert")).toHaveText(
    "Este link não é válido ou já expirou. Solicite um novo link ao responsável pela sua conta.",
  );
  await expect(
    page.getByRole("button", { name: "Ir para entrar" }),
  ).toBeVisible();
  await expect(page.getByText("E-mail confirmado.")).toHaveCount(0);
  await expect
    .poll(() => sent.length, { timeout: 1000, intervals: [100] })
    .toBe(0);
});

test("convite define a senha, avisa e leva ao login", async ({ page }) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/definir-senha") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    if (url.pathname === "/api/auth/logout") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/ativar?token=tok-convite-1");
  await expect(
    page.getByRole("heading", { name: "Defina sua senha" }),
  ).toBeVisible();
  const submit = page.getByRole("button", { name: "Definir senha" });

  await page.getByLabel("Nova senha").fill("curta");
  await page.getByLabel("Repita a senha").fill("curta");
  await submit.click();
  await expect(page.getByRole("alert")).toContainText(
    "A senha ainda precisa de:",
  );
  expect(sent).toHaveLength(0);

  await page.getByLabel("Nova senha").fill(strongPassword);
  await page.getByLabel("Repita a senha").fill("Diferente-123-x");
  await submit.click();
  await expect(page.getByRole("alert")).toHaveText(
    "As duas senhas precisam ser iguais.",
  );
  expect(sent).toHaveLength(0);

  await page.getByLabel("Repita a senha").fill(strongPassword);
  await submit.click();
  await expect(
    page.getByRole("heading", { name: "Sua senha está pronta" }),
  ).toBeVisible();
  await expect(page).toHaveURL(/#\/ativar$/);
  await expect(page.getByLabel("Nova senha")).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/acesso/definir-senha",
      body: { token: "tok-convite-1", senha: strongPassword },
    },
  ]);

  await page.getByRole("button", { name: "Ir para o login" }).click();
  await expect(page.getByRole("status")).toHaveText(
    "Entre com seu e-mail e a senha escolhida.",
  );
  await expect(page).toHaveURL(/#\/login$/);
  expect(sent[1]).toEqual({
    method: "POST",
    path: "/api/auth/logout",
    body: null,
  });
});

test("convite com link inválido mostra o erro da API e não ativa", async ({
  page,
}) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/definir-senha") {
      record(sent, route, url);
      return respond(
        route,
        { codigo: "LINK_INVALIDO", mensagem: "Este link expirou." },
        400,
      );
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/ativar?token=tok-expirado");
  await page.getByLabel("Nova senha").fill(strongPassword);
  await page.getByLabel("Repita a senha").fill(strongPassword);
  await page.getByRole("button", { name: "Definir senha" }).click();

  await expect(page.getByRole("alert")).toHaveText("Este link expirou.");
  await expect(
    page.getByRole("heading", { name: "Sua senha está pronta" }),
  ).toHaveCount(0);
  await expect(page.getByLabel("Nova senha")).toBeVisible();
  expect(sent).toHaveLength(1);
  expect(sent[0].body).toEqual({
    token: "tok-expirado",
    senha: strongPassword,
  });
});

test("convite sem token avisa que o link está incompleto", async ({ page }) => {
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/definir-senha") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/ativar");
  await expect(
    page.getByText("O link está incompleto. Solicite um novo ao responsável"),
  ).toBeVisible();
  await expect(page.getByLabel("Nova senha")).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Definir senha" })).toHaveCount(
    0,
  );
  await expect
    .poll(() => sent.length, { timeout: 1000, intervals: [100] })
    .toBe(0);
});

test("ativação de cadastro confirma o nome, o aceite e a senha", async ({
  page,
}) => {
  const sent: Sent[] = [];
  const lookups: Sent[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/cadastro/consultar") {
      record(lookups, route, url);
      return respond(route, { ...signupConfiguration, nome: "Bia Lima" });
    }
    if (url.pathname === "/api/acesso/definir-senha") {
      record(sent, route, url);
      return route.fulfill({ status: 204 });
    }
    return loggedOut(route, url);
  });
  await page.goto("/#/ativar?source=signup&token=tok-cadastro-1");
  await expect(page.getByRole("heading", { name: "Atendaly" })).toBeVisible();
  await expect(page.getByLabel("Nome")).toHaveValue("Bia Lima");
  const submit = page.getByRole("button", { name: "Definir senha" });
  await expect(submit).toBeDisabled();

  await page.getByLabel("Nome").fill("Bia Souza Lima");
  await page.getByLabel(/Li e aceito/).check();
  await page.getByLabel("Nova senha").fill(strongPassword);
  await page.getByLabel("Repita a senha").fill(strongPassword);
  await submit.click();

  await expect(
    page.getByRole("heading", { name: "E-mail confirmado" }),
  ).toBeVisible();
  expect(lookups.length).toBeGreaterThan(0);
  for (const lookup of lookups)
    expect(lookup).toEqual({
      method: "POST",
      path: "/api/acesso/cadastro/consultar",
      body: { token: "tok-cadastro-1" },
    });
  expect(sent).toEqual([
    {
      method: "POST",
      path: "/api/acesso/definir-senha",
      body: {
        token: "tok-cadastro-1",
        senha: strongPassword,
        nome: "Bia Souza Lima",
        aceiteVersao: "2026-10",
      },
    },
  ]);
});

test("ativação de cadastro com link inválido mostra o alerta", async ({
  page,
}) => {
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/acesso/recursos")
      return respond(route, { cadastro: true, recuperacaoSenha: true });
    if (url.pathname === "/api/acesso/cadastro/consultar")
      return respond(
        route,
        { codigo: "LINK_INVALIDO", mensagem: "Link de cadastro expirado." },
        400,
      );
    return loggedOut(route, url);
  });
  await page.goto("/#/ativar?source=signup&token=tok-velho");
  await expect(page.getByRole("alert")).toHaveText(
    "Link de cadastro expirado.",
  );
  await expect(page.getByLabel("Nova senha")).toHaveCount(0);
});
