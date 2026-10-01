import { test, expect, type APIRequestContext } from "@playwright/test";
import { readFileSync, writeFileSync, mkdtempSync, rmSync } from "node:fs";
import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import path from "node:path";

type CompanySeed = {
  id: string;
  name: string;
  ownerId: string;
  customerId: string;
  serviceId: string;
  bookingId: string;
  spaceId: string;
};
type Demo = {
  schemaVersion: number;
  environment: string;
  seedDate: string;
  companies: { alfa: CompanySeed; beta: CompanySeed };
  personas: { a: { userId: string }; b: { userId: string } };
  personal: { bookingId: string };
};
type Manifest = {
  apiUrl: string;
  uiUrl: string;
  repoPath: string;
  dotnetPath: string;
  nodePath: string;
  demo?: Demo;
  accounts: Record<"staff" | "provider", { email: string; password: string }>;
};
const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("Informe o manifesto sintético QA_ENV_FILE.");
const manifestBytes = readFileSync(manifestPath);
const env = JSON.parse(manifestBytes.toString("utf8")) as Manifest;
const repo = path.resolve("..");
const sessionDir = path.dirname(path.resolve(manifestPath));
let headersA: Record<string, string>;
let headersB: Record<string, string>;

function runGuard(file: string) {
  return spawnSync(
    "pwsh",
    [
      "-NoProfile",
      "-File",
      path.join(repo, "scripts/assert-ui-qa-session.ps1"),
      "-RepoPath",
      repo,
      "-ManifestPath",
      file,
    ],
    { encoding: "utf8", timeout: 45000 },
  );
}

test.skip(!env.demo, "Use o bootstrap Windows -Demo e sessão sintética nova.");
test.beforeAll(async ({ request }) => {
  if (!env.demo) return;
  const guarded = runGuard(path.resolve(manifestPath));
  expect(guarded.error).toBeUndefined();
  expect(guarded.status).toBe(0);
  expect(JSON.parse(guarded.stdout).environment).toBe("local-synthetic");
  expect(JSON.parse(guarded.stdout).manifestHash).toBe(
    createHash("sha256").update(manifestBytes).digest("hex"),
  );
  for (const accountKey of ["staff", "provider"] as const) {
    const account = env.accounts[accountKey];
    const response = await request.post(env.apiUrl + "/api/auth/login", {
      maxRedirects: 0,
      data: { email: account.email, senha: account.password },
    });
    expect(response.status()).toBe(200);
    const session = (await response.json()) as { accessToken: string };
    const headers = { Authorization: `Bearer ${session.accessToken}` };
    if (accountKey === "staff") headersA = headers;
    else headersB = headers;
  }
});

async function get(
  request: APIRequestContext,
  route: string,
  headers: Record<string, string>,
) {
  return request.get(env.apiUrl + route, { headers, maxRedirects: 0 });
}
async function json<T>(
  request: APIRequestContext,
  route: string,
  headers: Record<string, string>,
): Promise<T> {
  const response = await get(request, route, headers);
  expect(response.status()).toBe(200);
  return response.json() as Promise<T>;
}
async function inventory(request: APIRequestContext) {
  const demo = env.demo!;
  const items: Record<string, string[]> = {};
  for (const key of ["alfa", "beta"] as const) {
    const company = demo.companies[key];
    const headers = key === "alfa" ? headersA : headersB;
    for (const resource of [
      "clientes",
      "servicos",
      "agendamentos",
      "espacos",
      "vinculos",
    ]) {
      const range =
        resource === "agendamentos"
          ? `?from=${demo.seedDate}&to=${demo.seedDate}`
          : "";
      const rows = await json<{ id: string }[]>(
        request,
        `/api/v2/empresas/${company.id}/${resource}${range}`,
        headers,
      );
      items[key + "/" + resource] = rows.map((row) => row.id).sort();
    }
    const invitations = await json<{ id: string }[]>(
      request,
      `/api/v2/convites-empresa/empresa/${company.id}`,
      headers,
    );
    items[key + "/convites"] = invitations.map((item) => item.id).sort();
  }
  const companies = await json<{ id: string }[]>(
    request,
    "/api/v2/empresas",
    headersA,
  );
  items.empresas = companies.map((item) => item.id).sort();
  return items;
}

test("massa real: papéis, isolamento e repetição sem duplicar entidades", async ({
  request,
}) => {
  const demo = env.demo!;
  expect(demo.environment).toBe("local-synthetic");
  const { alfa, beta } = demo.companies;
  const before = await inventory(request);
  for (const key of ["alfa", "beta"] as const) {
    const company = demo.companies[key];
    expect(before[key + "/clientes"]).toEqual([company.customerId]);
    expect(before[key + "/servicos"]).toEqual([company.serviceId]);
    expect(before[key + "/agendamentos"]).toEqual([company.bookingId]);
  }
  type Company = {
    id: string;
    acesso: string;
    proprietarioId: string;
    assinaturaAtiva: boolean;
    pilotoAtivo: boolean;
  };
  const companiesA = await json<Company[]>(
    request,
    "/api/v2/empresas",
    headersA,
  );
  const companiesB = await json<Company[]>(
    request,
    "/api/v2/empresas",
    headersB,
  );
  expect(companiesA).toHaveLength(2);
  expect(companiesB).toHaveLength(2);
  for (const [companies, roles] of [
    [companiesA, ["Proprietario", "Atendente"]],
    [companiesB, ["Profissional", "Proprietario"]],
  ] as const) {
    for (const [index, company] of [alfa, beta].entries()) {
      expect(companies.find((entry) => entry.id === company.id)).toMatchObject({
        acesso: roles[index],
        proprietarioId: company.ownerId,
        assinaturaAtiva: false,
        pilotoAtivo: true,
      });
    }
  }
  type Member = {
    usuarioId: string;
    papel: string;
    estado: string;
    funcoes: string[];
  };
  const membersAlfa = await json<Member[]>(
    request,
    `/api/v2/empresas/${alfa.id}/vinculos`,
    headersA,
  );
  const membersBeta = await json<Member[]>(
    request,
    `/api/v2/empresas/${beta.id}/vinculos`,
    headersB,
  );
  expect(membersAlfa).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        usuarioId: demo.personas.b.userId,
        papel: "Profissional",
        estado: "Ativo",
      }),
    ]),
  );
  expect(membersBeta).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        usuarioId: demo.personas.b.userId,
        papel: "Profissional",
        estado: "Ativo",
      }),
      expect.objectContaining({
        usuarioId: demo.personas.a.userId,
        papel: "Atendente",
        estado: "Ativo",
        funcoes: expect.arrayContaining(["AgendaGerir", "ClientesGerir"]),
      }),
    ]),
  );
  expect(
    membersBeta
      .find(
        (member) =>
          member.usuarioId === demo.personas.a.userId &&
          member.papel === "Atendente",
      )!
      .funcoes.slice()
      .sort(),
  ).toEqual(["AgendaCompletaLer", "AgendaGerir", "ClientesGerir"].sort());
  for (const [company, owner, member] of [
    [alfa, headersA, headersB],
    [beta, headersB, headersA],
  ] as const) {
    for (const route of [
      "auditoria",
      `fechamentos/previa?date=${demo.seedDate}`,
    ]) {
      expect(
        (
          await get(request, `/api/v2/empresas/${company.id}/${route}`, owner)
        ).status(),
      ).toBe(200);
      expect(
        (
          await get(request, `/api/v2/empresas/${company.id}/${route}`, member)
        ).status(),
      ).toBe(404);
    }
  }
  expect(
    (await get(request, "/api/operacao/auditoria", headersB)).status(),
  ).toBe(403);
  for (const [source, target, owner] of [
    [alfa, beta, headersB],
    [beta, alfa, headersA],
  ] as const) {
    for (const [resource, id] of [
      ["clientes", source.customerId],
      ["servicos", source.serviceId],
      ["agendamentos", source.bookingId],
    ]) {
      expect(
        (
          await get(
            request,
            `/api/v2/empresas/${target.id}/${resource}/${id}`,
            owner,
          )
        ).status(),
      ).toBe(404);
    }
  }
  expect(
    (
      await get(
        request,
        `/api/v2/particular/agendamentos/${demo.personal.bookingId}`,
        headersB,
      )
    ).status(),
  ).toBe(404);
  const result = runGuard(path.resolve(manifestPath));
  expect(result.status).toBe(0);
  expect(await inventory(request)).toEqual(before);
});

test("guardas reais recusam destino externo, identidade divergente e reuso", async ({
  request,
}) => {
  const before = await inventory(request);
  const folder = mkdtempSync(path.join(sessionDir, "guard-test-"));
  const temporary = path.join(folder, "environment.json");
  try {
    for (const variant of [
      { ...env, apiUrl: "https://example.invalid" },
      { ...env, containerId: "0".repeat(64) },
      { ...env, status: "stopped" },
    ]) {
      writeFileSync(temporary, JSON.stringify(variant));
      expect(runGuard(temporary).status).toBe(1);
    }
    expect(runGuard(path.join(repo, "environment.json")).status).toBe(1);
    const reused = spawnSync(
      "pwsh",
      [
        "-NoProfile",
        "-File",
        path.join(repo, "scripts/start-ui-qa.ps1"),
        "-RepoPath",
        repo,
        "-PortableDotnet",
        env.dotnetPath,
        "-PortableNode",
        env.nodePath,
        "-WorkDir",
        sessionDir,
        "-Demo",
      ],
      { encoding: "utf8", timeout: 20000 },
    );
    expect(reused.error).toBeUndefined();
    expect(reused.status).toBe(1);
    expect(await inventory(request)).toEqual(before);
  } finally {
    // Only the mkdtemp directory under this exact QA session is eligible for removal.
    if (
      path.dirname(folder) !== sessionDir ||
      !path.basename(folder).startsWith("guard-test-")
    )
      throw new Error("Diretório temporário fora da sessão.");
    rmSync(folder, { recursive: true });
  }
});

for (const width of [1440, 390]) {
  test(`demo real identifica teste e troca contexto em ${width}px`, async ({
    page,
  }, testInfo) => {
    const demo = env.demo!;
    await page.setViewportSize({ width, height: 1000 });
    await page.goto(env.uiUrl + "/#/empresas");
    await expect(page.getByTestId("qa-demo-environment")).toContainText(
      "AMBIENTE LOCAL DE TESTE",
    );
    await expect(page.getByTestId("qa-demo-environment")).toContainText(
      "IA desligada",
    );
    await page
      .getByLabel("E-mail", { exact: true })
      .fill(env.accounts.staff.email);
    await page
      .getByLabel("Senha", { exact: true })
      .fill(env.accounts.staff.password);
    await page
      .getByRole("button", { name: "Entrar na agenda", exact: true })
      .click();
    const companySelect = page.getByRole("combobox", {
      name: "Empresa",
      exact: true,
    });
    await expect(companySelect).toBeVisible();
    await companySelect.selectOption(demo.companies.alfa.id);
    const audit = page.getByRole("region", { name: "Auditoria da empresa" });
    await expect(audit).toBeVisible();
    await audit
      .getByRole("button", { name: "Consultar auditoria", exact: true })
      .click();
    await expect(audit).toContainText(demo.companies.alfa.name);
    await companySelect.selectOption(demo.companies.beta.id);
    await expect(audit).toHaveCount(0);
    await expect(companySelect).toHaveValue(demo.companies.beta.id);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: path.join(sessionDir, `demo-${width}.png`),
      fullPage: true,
    });
    testInfo.annotations.push({
      type: "environment",
      description: "API/PostgreSQL reais; dados fictícios; IA desligada",
    });
  });
}
