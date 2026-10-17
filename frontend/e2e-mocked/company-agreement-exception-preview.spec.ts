import { expect, test, type Page, type Route } from "@playwright/test";

const ids = Array.from(
  { length: 13 },
  (_, index) =>
    `00000000-0000-0000-0000-${String(index + 710).padStart(12, "0")}`,
);
const companies = [ids[0], ids[1]].map((id, index) => ({
  id,
  nome: `Empresa sintética M2 ${index + 1}`,
  acesso: "Proprietario",
  modoCatalogo: "PorProfissional",
  podeGerirAgenda: true,
}));
const date = "2099-10-07";
const options = {
  contractVersion: "m2-preview-v0.1",
  companyId: ids[0],
  canPreview: true,
  operationEnabled: true,
  timeZoneId: "America/Fortaleza",
  professionals: [ids[2], ids[3]].map((id, index) => ({
    id,
    name: `Profissional sintético ${index + 1}`,
    membershipId: ids[4 + index],
    currentInvitationId: ids[6],
    rootInvitationId: ids[7],
  })),
  spaces: [ids[8], ids[9]].map((id, index) => ({
    id,
    name: `Espaço sintético ${index + 1}`,
  })),
  services: [ids[10], ids[11]].map((id, index) => ({
    id,
    name: `Serviço sintético ${index + 1}`,
    professionalId: ids[2 + index],
    durationMinutes: 30,
    price: 75 + index,
  })),
};
type Input = {
  professionalId: string;
  spaceId: string;
  serviceId: string;
  date: string;
  startTime: string;
};
function preview(input: Input) {
  return {
    contractVersion: "m2-preview-v0.2",
    previewDigest: "A".repeat(64),
    companyId: ids[0],
    ...input,
    professionalName: "Profissional sintético 1",
    spaceName: "Espaço sintético 1",
    serviceName: "Serviço sintético 1",
    durationMinutes: 30,
    price: 75,
    endTime: "19:30:00",
    timeZoneId: "America/Fortaleza",
    previewedAtUtc: "2026-10-07T15:30:00Z",
    agreement: {
      membershipId: ids[4],
      currentInvitationId: ids[6],
      rootInvitationId: ids[7],
      periods: [
        {
          spaceId: ids[8],
          spaceName: "Espaço sintético 1",
          dayOfWeek: 3,
          startsAt: "08:00:00",
          endsAt: "18:00:00",
        },
      ],
    },
    withinAgreement: false,
    canPrepareException: true,
    financialTermsState: "Unknown",
    conflicts: [],
    approvals: {
      professional: { required: true, accepted: false },
      company: { required: true, accepted: false },
    },
    reservationCreated: false,
  };
}
type Handlers = {
  options?: (route: Route) => Promise<void>;
  preview?: (route: Route, input: Input) => Promise<void>;
};
function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}
function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Prévia de exceção pontual ao acordo",
    exact: true,
  });
const result = (page: Page) =>
  panel(page).getByRole("region", {
    name: "Resultado da prévia de exceção",
    exact: true,
  });
const query = (page: Page) =>
  panel(page).getByRole("button", {
    name: "Consultar prévia da exceção",
    exact: true,
  });
async function app(page: Page, handlers: Handlers = {}) {
  const records: { method: string; path: string; body: unknown }[] = [];
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    records.push({
      method: request.method(),
      path,
      body: request.postData() ? request.postDataJSON() : null,
    });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-m2-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: { id: ids[0], nome: "Pessoa sintética M2" },
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas") return respond(route, companies);
    if (
      path === `/api/v2/empresas/${ids[0]}/clientes` ||
      path === `/api/v2/empresas/${ids[1]}/clientes`
    )
      return respond(route, [
        { id: ids[12], name: "Cliente sintético M2", active: true },
      ]);
    if (path === "/api/v2/fuso-horario")
      return respond(route, {
        timeZoneId: "America/Fortaleza",
      });
    if (path === "/api/v2/minha-agenda")
      return respond(route, {
        bookings: [],
        contractedBlocks: [],
      });
    if (path.endsWith("/agendamentos/excecoes/opcoes")) {
      expect(request.method()).toBe("GET");
      return handlers.options
        ? handlers.options(route)
        : respond(route, {
            ...options,
            companyId: path.split("/")[4],
          });
    }
    if (path.endsWith("/agendamentos/excecoes/previa")) {
      expect(request.method()).toBe("POST");
      const input = request.postDataJSON() as Input;
      return handlers.preview
        ? handlers.preview(route, input)
        : respond(route, preview(input));
    }
    expect(request.method()).toBe("GET");
    if (path.endsWith("/agendamentos/excecoes/propostas"))
      return respond(route, {
        companyId: path.split("/")[4],
        items: [],
        nextCursor: null,
      });
    if (path.endsWith("/agendamentos/opcoes"))
      return respond(route, {
        canCreate: false,
        operationEnabled: true,
        professionals: [],
      });
    if (path.endsWith("/agenda/configuracao"))
      return respond(route, {
        allowCustomerOverlap: false,
      });
    return respond(route, []);
  });
  await page.goto("/#/agenda");
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(ids[0]);
  await expect(panel(page)).toBeVisible();
  await panel(page)
    .getByLabel("Data da exceção pontual", { exact: true })
    .fill(date);
  return {
    previews: () =>
      records.filter((item) => item.path.endsWith("/excecoes/previa")),
    writes: () =>
      records.filter(
        (item) =>
          item.method !== "GET" &&
          !item.path.startsWith("/api/auth/") &&
          !item.path.endsWith("/excecoes/previa"),
      ),
  };
}
async function choose(page: Page) {
  await panel(page)
    .getByRole("combobox", { name: "Cliente da exceção", exact: true })
    .selectOption(ids[12]);
  await panel(page)
    .getByRole("combobox", { name: "Profissional da exceção", exact: true })
    .selectOption(ids[2]);
  await panel(page)
    .getByRole("combobox", { name: "Espaço da exceção", exact: true })
    .selectOption(ids[8]);
  await panel(page)
    .getByRole("combobox", { name: "Serviço da exceção", exact: true })
    .selectOption(ids[10]);
  await panel(page)
    .getByLabel("Hora de início da exceção", { exact: true })
    .fill("19:00");
}

for (const width of [1440, 390]) {
  test(`prévia readonly, acordo e dois aceites pendentes em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const audit = await app(page);
    await expect(query(page)).toBeDisabled();
    await choose(page);
    await expect(
      panel(page)
        .getByRole("combobox", { name: "Serviço da exceção", exact: true })
        .getByRole("option"),
    ).toHaveCount(2);
    await query(page).click();
    await expect(result(page)).toContainText("19:00–19:30");
    await expect(result(page)).toContainText("America/Fortaleza");
    await expect(result(page)).toContainText(
      "Quarta-feira · 08:00–18:00 · Espaço sintético 1",
    );
    await result(page)
      .getByText("Identificação do acordo consultado", { exact: true })
      .click();
    await expect(result(page)).toContainText(ids[6]);
    await expect(result(page)).toContainText(ids[7]);
    await expect(result(page)).toContainText("Desconhecidas para essa data");
    await expect(result(page)).toContainText(
      "não significa valor zero nem aprovação de ausência",
    );
    await expect(
      result(page).getByText("Obrigatório · ainda não recebido", {
        exact: true,
      }),
    ).toHaveCount(2);
    await expect(result(page)).toContainText("Nenhuma reserva foi criada");
    await expect(result(page)).toContainText(
      "dois aceites continuam pendentes",
    );
    expect(audit.previews()).toEqual([
      {
        method: "POST",
        path: `/api/v2/empresas/${ids[0]}/agendamentos/excecoes/previa`,
        body: {
          professionalId: ids[2],
          spaceId: ids[8],
          serviceId: ids[10],
          date,
          startTime: "19:00",
        },
      },
    ]);
    expect(audit.writes()).toEqual([]);
    await expect(
      page
        .getByRole("region", {
          name: "Propostas de exceção pontual",
          exact: true,
        })
        .getByRole("button", {
          name: "Propor exceção",
          exact: true,
        }),
    ).toBeEnabled();
    await expect(
      panel(page).getByRole("button", {
        name: /confirmar|aceitar|criar|propor/i,
      }),
    ).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("financeiro conhecido não expõe valores ou versão; horário coberto não prepara exceção", async ({
  page,
}) => {
  await app(page, {
    preview: (route, input) =>
      respond(route, {
        ...preview(input),
        financialTermsState: "Known",
        withinAgreement: true,
        canPrepareException: false,
      }),
  });
  await choose(page);
  await query(page).click();
  await expect(result(page)).toContainText("Conhecidas para essa data");
  await expect(result(page)).toContainText(
    "Valores e versão financeira não são apresentados",
  );
  await expect(result(page)).toContainText(
    "já está coberto pelo acordo vigente",
  );
  await expect(result(page)).toContainText("não permite preparar uma proposta");
});

test("conflitos impedem preparar a exceção sem exibir origem privada", async ({
  page,
}) => {
  await app(page, {
    preview: (route, input) =>
      respond(route, {
        ...preview(input),
        canPrepareException: false,
        conflicts: [
          {
            code: "PROFISSIONAL_INDISPONIVEL",
            message: "O profissional possui conflito no intervalo consultado.",
          },
        ],
      }),
  });
  await choose(page);
  await query(page).click();
  await expect(result(page)).toContainText(
    "O profissional possui conflito no intervalo consultado",
  );
  await expect(result(page)).toContainText("não permite preparar uma proposta");
});

for (const field of [
  "Profissional da exceção",
  "Cliente da exceção",
  "Espaço da exceção",
  "Serviço da exceção",
  "Data da exceção pontual",
  "Hora de início da exceção",
]) {
  test(`edição de ${field} descarta prévia e resposta tardia`, async ({
    page,
  }) => {
    const pending = gate();
    const ready = gate();
    let calls = 0;
    await app(page, {
      preview: async (route, input) => {
        calls++;
        if (calls === 2) {
          ready.resolve();
          await pending.promise;
        }
        await respond(route, preview(input)).catch(() => {});
      },
    });
    await choose(page);
    await query(page).click();
    await expect(result(page)).toBeVisible();
    await query(page).click();
    await ready.promise;
    const control = [
      "Cliente da exceção",
      "Profissional da exceção",
      "Espaço da exceção",
      "Serviço da exceção",
    ].includes(field)
      ? panel(page).getByRole("combobox", { name: field, exact: true })
      : panel(page).getByLabel(field, { exact: true });
    if (field === "Cliente da exceção") await control.selectOption("");
    else if (field === "Profissional da exceção")
      await control.selectOption(ids[3]);
    else if (field === "Espaço da exceção") await control.selectOption(ids[9]);
    else if (field === "Serviço da exceção") await control.selectOption("");
    else
      await control.fill(
        field === "Data da exceção pontual" ? "2099-10-08" : "20:00",
      );
    pending.resolve();
    await expect(result(page)).toHaveCount(0);
    await expect(
      panel(page).getByText("Consultando sem alterar dados…", { exact: true }),
    ).toHaveCount(0);
    if (field === "Profissional da exceção") {
      await expect(
        panel(page).getByRole("combobox", {
          name: "Serviço da exceção",
          exact: true,
        }),
      ).toHaveValue("");
      await expect(
        panel(page)
          .getByRole("combobox", { name: "Serviço da exceção", exact: true })
          .getByRole("option")
          .last(),
      ).toHaveAttribute("value", ids[11]);
    }
  });
}

test("troca de contexto aborta resposta e descarta escolhas", async ({
  page,
}) => {
  const pending = gate();
  const ready = gate();
  await app(page, {
    preview: async (route, input) => {
      ready.resolve();
      await pending.promise;
      await respond(route, preview(input)).catch(() => {});
    },
  });
  await choose(page);
  await query(page).click();
  await ready.promise;
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(ids[1]);
  pending.resolve();
  await expect(
    panel(page).getByRole("heading", {
      name: `Prévia de exceção pontual · ${companies[1].nome}`,
    }),
  ).toBeVisible();
  await expect(
    panel(page).getByRole("combobox", {
      name: "Profissional da exceção",
      exact: true,
    }),
  ).toHaveValue("");
  await expect(result(page)).toHaveCount(0);
});

test("logout durante consulta não repõe resultado na nova sessão", async ({
  page,
}) => {
  const pending = gate();
  const ready = gate();
  await app(page, {
    preview: async (route, input) => {
      ready.resolve();
      await pending.promise;
      await respond(route, preview(input)).catch(() => {});
    },
  });
  await choose(page);
  await query(page).click();
  await ready.promise;
  await page.getByRole("button", { name: "Sair", exact: true }).click();
  pending.resolve();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda", exact: true }),
  ).toBeVisible();
  await expect(panel(page)).toHaveCount(0);
});

test("acesso revogado remove resultado e recusa opções antigas", async ({
  page,
}) => {
  let revoked = false;
  await app(page, {
    options: (route) =>
      revoked
        ? respond(
            route,
            { codigo: "SEM_ACESSO", mensagem: "Acesso indisponível." },
            404,
          )
        : respond(route, options),
    preview: (route, input) => {
      if (!revoked) {
        revoked = true;
        return respond(route, preview(input));
      }
      return respond(
        route,
        { codigo: "SEM_ACESSO", mensagem: "Acesso indisponível." },
        404,
      );
    },
  });
  await choose(page);
  await query(page).click();
  await expect(result(page)).toBeVisible();
  await query(page).click();
  await expect(result(page)).toHaveCount(0);
  await expect(panel(page).getByRole("alert").first()).toContainText(
    "Acesso indisponível",
  );
  await expect(query(page)).toBeDisabled();
  await expect(
    panel(page).getByRole("combobox", {
      name: "Profissional da exceção",
      exact: true,
    }),
  ).toHaveCount(0);
});

test("fatos alterados retornam 409 e nova consulta usa opções atualizadas", async ({
  page,
}) => {
  let calls = 0;
  await app(page, {
    preview: (route, input) =>
      ++calls === 1
        ? respond(
            route,
            {
              codigo: "PREVIA_EXCECAO_DESATUALIZADA",
              mensagem: "Os fatos mudaram. Consulte novamente.",
            },
            409,
          )
        : respond(route, preview(input)),
  });
  await choose(page);
  await query(page).click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Os fatos mudaram",
  );
  await expect(result(page)).toHaveCount(0);
  await expect(query(page)).toBeEnabled();
  await query(page).click();
  await expect(result(page)).toBeVisible();
});

for (const operationEnabled of [false, true]) {
  test(`opções sem autorização operacional (${operationEnabled}) não enviam prévia`, async ({
    page,
  }) => {
    const audit = await app(page, {
      options: (route) =>
        respond(route, {
          ...options,
          canPreview: false,
          operationEnabled,
          professionals: [],
          spaces: [],
          services: [],
        }),
    });
    await expect(panel(page)).toContainText(
      operationEnabled
        ? "A prévia de exceção não está disponível neste contexto"
        : "Os direitos operacionais da empresa não habilitam esta prévia",
    );
    await expect(query(page)).toBeDisabled();
    expect(audit.previews()).toEqual([]);
    expect(audit.writes()).toEqual([]);
  });
}

test("opções incompatíveis não concedem acesso nem derrubam o calendário", async ({
  page,
}) => {
  const audit = await app(page, { options: (route) => respond(route, []) });
  await expect(panel(page).getByRole("alert")).toContainText(
    "As opções da exceção não puderam ser confirmadas",
  );
  await expect(query(page)).toBeDisabled();
  await expect(
    page.getByRole("heading", {
      name: "Calendário de atendimentos",
      exact: true,
    }),
  ).toBeVisible();
  expect(audit.previews()).toEqual([]);
});

for (const digest of [undefined, "abc", "a".repeat(64)]) {
  test(`prévia com digest incompatível é recusada (${digest ?? "ausente"})`, async ({
    page,
  }) => {
    const audit = await app(page, {
      preview: (route, input) =>
        respond(route, { ...preview(input), previewDigest: digest }),
    });
    await choose(page);
    await query(page).click();
    await expect(panel(page).getByRole("alert")).toContainText(
      "O resultado da prévia não corresponde aos dados consultados",
    );
    await expect(result(page)).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
  });
}
