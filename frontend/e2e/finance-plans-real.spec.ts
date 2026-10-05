import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";
import { moveDay, today } from "../src/time";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  companyId: string;
  professionalId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
type Term = {
  id: string;
  agreementInvitationId: string;
  versionNumber: number;
  effectiveFrom: string;
  status: string;
  requiresAbsenceApproval: boolean;
  monetaryTermsState: string;
};
type Notice = {
  id: string;
  versionId: string;
  kind: string;
  readAtUtc: string | null;
};

for (const width of [1440, 390]) {
  test(`direitos e aceite de condição futura com API/PostgreSQL reais em ${width}px`, async ({
    page,
    browser,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const owner = await authenticateQaActor(env);
    const professional = await authenticateQaActor(env, "provider");
    const ownerHeaders = {
      Authorization: `Bearer ${owner.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const professionalHeaders = {
      Authorization: `Bearer ${professional.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const companyPath = `/api/v2/empresas/${env.companyId}`;
    const membersResponse = await request.get(
      env.apiUrl + companyPath + "/termos-financeiros/vinculos",
      { headers: ownerHeaders },
    );
    expect(membersResponse.status()).toBe(200);
    const members = (await membersResponse.json()) as {
      id: string;
      userId: string;
    }[];
    const membership = members.find(
      (member) => member.userId === env.professionalId,
    );
    expect(membership).toBeDefined();
    const termsPath = `${companyPath}/vinculos/${membership!.id}/termos-financeiros`;
    const beforeResponse = await request.get(env.apiUrl + termsPath, {
      headers: ownerHeaders,
    });
    expect(beforeResponse.status()).toBe(200);
    const before = (await beforeResponse.json()) as Term[];
    const nextVersion =
      Math.max(0, ...before.map((term) => term.versionNumber)) + 1;
    const zoneResponse = await request.get(
      env.apiUrl + "/api/v2/fuso-horario",
      { headers: ownerHeaders },
    );
    expect(zoneResponse.status()).toBe(200);
    const zone = (await zoneResponse.json()).timeZoneId as string;
    const lastFutureDate = [
      moveDay(today(zone), 2),
      ...before
        .filter((term) => term.status === "Accepted")
        .map((term) => term.effectiveFrom),
    ]
      .sort()
      .at(-1)!;
    const effectiveFrom = moveDay(lastFutureDate, 1);
    const requiresAbsenceApproval = width === 1440;

    await page.context().addCookies(owner.cookies);
    await page.goto(env.uiUrl + "/#/financeiro");
    await expect(
      page.getByRole("heading", { name: "Planos e financeiro", exact: true }),
    ).toBeVisible();
    const rights = page.locator(".panel").filter({
      has: page.getByRole("heading", {
        name: "Direitos do plano neste contexto",
        exact: true,
      }),
    });
    await expect(rights.getByText("Gratuito", { exact: true })).toBeVisible();
    await expect(rights).toContainText(
      "30 reservas particulares por mês do atendimento",
    );
    await expect(
      rights.locator("li").filter({ hasText: "Criar lançamentos financeiros" }),
    ).toContainText("Direito bloqueado");
    await page
      .getByRole("combobox", { name: "Atuação", exact: true })
      .selectOption(env.companyId);
    await expect(
      rights.getByText("Piloto administrativo", { exact: true }),
    ).toBeVisible();
    await expect(rights).toContainText("não comprova uma assinatura paga");
    await expect(rights).toContainText("Situação de dívida: desconhecida");
    await page
      .getByRole("combobox", { name: "Atuação", exact: true })
      .selectOption("personal");
    await expect(rights.getByText("Gratuito", { exact: true })).toBeVisible();
    await expect(
      rights.getByText("Piloto administrativo", { exact: true }),
    ).toHaveCount(0);

    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(env.companyId);
    const termsPanel = page.getByRole("region", {
      name: "Condições do vínculo",
      exact: true,
    });
    await termsPanel
      .getByRole("combobox", { name: "Profissional do acordo", exact: true })
      .selectOption(membership!.id);
    await termsPanel.getByLabel("Data futura de vigência").fill(effectiveFrom);
    await termsPanel
      .getByRole("combobox", {
        name: "Ausência exige aprovação da empresa?",
        exact: true,
      })
      .selectOption(requiresAbsenceApproval ? "yes" : "no");
    const proposedResponse = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === termsPath &&
        response.request().method() === "POST",
    );
    await termsPanel
      .getByRole("button", { name: "Propor condição de ausência", exact: true })
      .click();
    const proposedHttp = await proposedResponse;
    expect(proposedHttp.status()).toBe(201);
    const proposed = (await proposedHttp.json()) as Term;
    expect(proposed).toMatchObject({
      versionNumber: nextVersion,
      effectiveFrom,
      requiresAbsenceApproval,
      monetaryTermsState: "PendingDecision",
      status: "Pending",
    });
    await expect(
      termsPanel.getByRole("article", {
        name: `Versão ${nextVersion} do acordo`,
      }),
    ).toContainText("Aguardando resposta");
    expect(
      (
        await request.post(env.apiUrl + termsPath + `/${proposed.id}/aceitar`, {
          headers: ownerHeaders,
        })
      ).status(),
    ).toBe(404);
    expect(
      (
        await request.post(env.apiUrl + termsPath, {
          headers: professionalHeaders,
          data: { effectiveFrom, requiresAbsenceApproval },
        })
      ).status(),
    ).toBe(404);

    const professionalContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    try {
      await professionalContext.addCookies(professional.cookies);
      const guest = await professionalContext.newPage();
      await guest.goto(env.uiUrl + "/#/financeiro");
      const notices = guest.getByRole("region", {
        name: "Avisos dos acordos",
        exact: true,
      });
      const proposedNotice = notices.getByRole("article", {
        name: `Nova condição proposta · versão ${nextVersion}`,
        exact: true,
      });
      await expect(proposedNotice).toContainText("Aviso não lido");
      await proposedNotice
        .getByRole("button", { name: "Marcar aviso como lido", exact: true })
        .click();
      await expect(proposedNotice).toContainText("Aviso lido");
      const recordedNotices = await request.get(
        env.apiUrl + "/api/v2/financeiro/avisos",
        { headers: professionalHeaders },
      );
      expect(recordedNotices.status()).toBe(200);
      const recordedNotice = ((await recordedNotices.json()) as Notice[]).find(
        (notice) =>
          notice.versionId === proposed.id && notice.kind === "Proposed",
      );
      expect(recordedNotice?.readAtUtc).toBeTruthy();
      expect(
        (
          await request.put(
            env.apiUrl + `/api/v2/financeiro/avisos/${recordedNotice!.id}/lido`,
            { headers: ownerHeaders },
          )
        ).status(),
      ).toBe(404);

      await guest.getByRole("link", { name: "Empresas", exact: true }).click();
      await guest
        .getByRole("combobox", { name: "Empresa", exact: true })
        .selectOption(env.companyId);
      const guestTerms = guest.getByRole("region", {
        name: "Condições do vínculo",
        exact: true,
      });
      await guestTerms
        .getByRole("combobox", { name: "Profissional do acordo", exact: true })
        .selectOption(membership!.id);
      await expect(
        guestTerms.getByRole("button", {
          name: "Propor condição de ausência",
          exact: true,
        }),
      ).toHaveCount(0);
      const proposedCard = guestTerms.getByRole("article", {
        name: `Versão ${nextVersion} do acordo`,
        exact: true,
      });
      await proposedCard
        .getByRole("button", { name: "Aceitar condição", exact: true })
        .click();
      const dialog = guest.getByRole("dialog", {
        name: "Aceitar condição",
        exact: true,
      });
      await expect(dialog).toContainText(
        "não calcula cobrança, comissão ou aluguel",
      );
      await dialog.getByRole("button", { name: "Voltar", exact: true }).click();
      const unchanged = await request.get(env.apiUrl + termsPath, {
        headers: professionalHeaders,
      });
      expect(
        ((await unchanged.json()) as Term[]).find(
          (term) => term.id === proposed.id,
        )?.status,
      ).toBe("Pending");
      await proposedCard
        .getByRole("button", { name: "Aceitar condição", exact: true })
        .click();
      const acceptPath = termsPath + `/${proposed.id}/aceitar`;
      if (width === 1440) {
        let forwardedStatus = 0;
        await guest.route(`**${acceptPath}`, async (route) => {
          const actual = await route.fetch();
          forwardedStatus = actual.status();
          await route.abort("failed");
        });
        const dropped = guest.waitForEvent("requestfailed", {
          predicate: (pending) =>
            new URL(pending.url()).pathname === acceptPath,
        });
        await guest
          .getByRole("dialog")
          .getByRole("button", {
            name: "Confirmar aceite da condição",
            exact: true,
          })
          .click();
        await dropped;
        expect(forwardedStatus).toBe(200);
        await expect(guest.getByRole("dialog")).toContainText(
          "Não conseguimos confirmar o resultado",
        );
        await expect(
          guest.getByRole("dialog").getByRole("button", {
            name: "Confirmar aceite da condição",
            exact: true,
          }),
        ).toBeDisabled();
        const actualAccepted = await request.get(env.apiUrl + termsPath, {
          headers: professionalHeaders,
        });
        expect(
          ((await actualAccepted.json()) as Term[]).find(
            (term) => term.id === proposed.id,
          )?.status,
        ).toBe("Accepted");
        await guest
          .getByRole("dialog")
          .getByRole("button", {
            name: "Conferir resultado antes de repetir",
            exact: true,
          })
          .click();
        await expect(guest.getByRole("dialog")).toHaveCount(0);
      } else {
        const acceptedResponse = guest.waitForResponse(
          (response) => new URL(response.url()).pathname === acceptPath,
        );
        await guest
          .getByRole("dialog")
          .getByRole("button", {
            name: "Confirmar aceite da condição",
            exact: true,
          })
          .click();
        const acceptedHttp = await acceptedResponse;
        expect(acceptedHttp.status()).toBe(200);
        expect((await acceptedHttp.json()).status).toBe("Accepted");
      }
      await expect(proposedCard).toContainText("Aceita para vigência futura");
      await guest.reload();
      await guest
        .getByRole("combobox", { name: "Empresa", exact: true })
        .selectOption(env.companyId);
      await guest
        .getByRole("region", { name: "Condições do vínculo" })
        .getByRole("combobox", { name: "Profissional do acordo", exact: true })
        .selectOption(membership!.id);
      await expect(
        guest.getByRole("article", {
          name: `Versão ${nextVersion} do acordo`,
          exact: true,
        }),
      ).toContainText("Aceita para vigência futura");
      const ownHistoryResponse = await request.get(
        env.apiUrl + "/api/v2/financeiro/meus-acordos",
        { headers: professionalHeaders },
      );
      expect(ownHistoryResponse.status()).toBe(200);
      const ownHistory = (await ownHistoryResponse.json()) as {
        membershipId: string;
        companyName: string;
        versions: Term[];
      }[];
      const ownAgreement = ownHistory.find(
        (agreement) => agreement.membershipId === membership!.id,
      );
      expect(
        ownAgreement?.versions.find((term) => term.id === proposed.id)?.status,
      ).toBe("Accepted");
      await guest.goto(env.uiUrl + "/#/financeiro");
      const historyPanel = guest.getByRole("region", {
        name: "Histórico dos meus acordos",
        exact: true,
      });
      const agreementHistory = historyPanel.getByRole("article", {
        name: `Meu acordo em ${ownAgreement!.companyName}`,
        exact: true,
      });
      await expect(agreementHistory).toContainText(
        `Versão ${nextVersion} · Aceita`,
      );
      await expect(agreementHistory).toContainText(
        "Condições monetárias não incluídas nesta versão",
      );
      expect(
        await guest.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
    } finally {
      await professionalContext.close();
    }

    const effectiveToday = await request.get(
      env.apiUrl + termsPath + `/vigente?date=${today(zone)}`,
      { headers: ownerHeaders },
    );
    const existingCurrent = before
      .filter(
        (term) =>
          term.agreementInvitationId === proposed.agreementInvitationId &&
          term.status === "Accepted" &&
          term.effectiveFrom <= today(zone),
      )
      .sort((left, right) =>
        right.effectiveFrom.localeCompare(left.effectiveFrom),
      )[0];
    expect(effectiveToday.status()).toBe(existingCurrent ? 200 : 404);
    if (existingCurrent)
      expect((await effectiveToday.json()).id).toBe(existingCurrent.id);
    const effectiveFuture = await request.get(
      env.apiUrl + termsPath + `/vigente?date=${effectiveFrom}`,
      { headers: ownerHeaders },
    );
    expect(effectiveFuture.status()).toBe(200);
    expect((await effectiveFuture.json()).id).toBe(proposed.id);
    const durable = await request.get(env.apiUrl + termsPath, {
      headers: ownerHeaders,
    });
    expect(
      ((await durable.json()) as Term[]).find(
        (term) => term.id === proposed.id,
      ),
    ).toMatchObject({
      status: "Accepted",
      requiresAbsenceApproval,
      monetaryTermsState: "PendingDecision",
    });
    const ownerNoticesResponse = await request.get(
      env.apiUrl + "/api/v2/financeiro/avisos",
      { headers: ownerHeaders },
    );
    expect(
      ((await ownerNoticesResponse.json()) as Notice[]).filter(
        (notice) =>
          notice.versionId === proposed.id && notice.kind === "Accepted",
      ),
    ).toHaveLength(1);
    const auditResponse = await request.get(
      env.apiUrl + companyPath + "/auditoria?limit=100",
      { headers: ownerHeaders },
    );
    expect(auditResponse.status()).toBe(200);
    const actions = (await auditResponse.json()).items
      .filter((item: { recursoId: string }) => item.recursoId === proposed.id)
      .map((item: { acao: string }) => item.acao);
    expect(actions.sort()).toEqual([
      "TermosFinanceiros.Aceitos",
      "TermosFinanceiros.Propostos",
    ]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await termsPanel
      .getByRole("button", { name: "Atualizar condições", exact: true })
      .click();
    const acceptedCard = termsPanel.getByRole("article", {
      name: `Versão ${nextVersion} do acordo`,
      exact: true,
    });
    await expect(acceptedCard).toContainText("Aceita para vigência futura");
    await termsPanel.screenshot({
      path: testInfo.outputPath(`finance-plans-real-${width}.png`),
      animations: "disabled",
    });
    await acceptedCard.screenshot({
      path: testInfo.outputPath(`finance-accepted-condition-${width}.png`),
      animations: "disabled",
    });
  });
}
