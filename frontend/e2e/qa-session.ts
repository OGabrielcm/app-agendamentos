import {
  expect,
  request as sessionRequests,
  type APIRequestContext,
  type Page,
} from "@playwright/test";

type Actor = "staff" | "provider";
type QaEnvironment = {
  apiUrl: string;
  uiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: {
    staff: { email: string; password: string };
    provider?: { email: string; password: string };
  };
};
type QaSession = {
  accessToken: string;
  usuario: { id: string; nome: string };
  cookies: Awaited<ReturnType<APIRequestContext["storageState"]>>["cookies"];
};

const sessions = new Map<string, QaSession>();

export async function authenticateQaActor(
  env: QaEnvironment,
  actor: Actor = "staff",
) {
  for (const address of [env.apiUrl, env.uiUrl]) {
    const url = new URL(address);
    if (
      !["127.0.0.1", "localhost", "[::1]"].includes(url.hostname) ||
      !["http:", "https:"].includes(url.protocol) ||
      url.username ||
      url.password
    )
      throw new Error("A sessão aceita somente API e UI loopback de QA.");
  }
  if (
    !env.container.startsWith("agendamentos-ui-qa-") ||
    env.agendaAiEnabled !== false
  )
    throw new Error("Use somente o banco descartável de QA com IA desligada.");
  const account = env.accounts[actor];
  if (!account) throw new Error("O manifesto não contém o ator de QA.");
  const key = `${env.container}|${env.apiUrl}|${account.email}`;
  const cached = sessions.get(key);
  if (cached) return cached;
  const loginContext = await sessionRequests.newContext();
  try {
    const response = await loginContext.post(env.apiUrl + "/api/auth/login", {
      headers: { "X-Agenda-Request": "1" },
      data: { email: account.email, senha: account.password },
    });
    expect(response.status()).toBe(200);
    const result = (await response.json()) as {
      accessToken: string;
      usuario: { id: string; nome: string };
    };
    expect(typeof result.accessToken).toBe("string");
    expect(result.accessToken.length > 0).toBe(true);
    const cookies = (await loginContext.storageState()).cookies.filter(
      (cookie) => cookie.name === "AgendaSession",
    );
    expect(cookies.length).toBe(1);
    const session = {
      accessToken: result.accessToken,
      usuario: result.usuario,
      cookies,
    };
    sessions.set(key, session);
    return session;
  } finally {
    await loginContext.dispose();
  }
}

export async function openQaSession(
  page: Page,
  env: QaEnvironment,
  route: "/agenda" | "/atuacao",
) {
  const session = await authenticateQaActor(env);
  await page.context().addCookies(session.cookies);
  await page.goto(`${env.uiUrl}/#${route}`);
  return session;
}
