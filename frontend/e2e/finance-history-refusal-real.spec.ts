import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { randomBytes } from "node:crypto";
import { authenticateQaActor } from "./qa-session";
import { moveDay, today } from "../src/shared/time";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: { staff: { email: string; password: string } };
};
type Term = {
  id: string;
  versionNumber: number;
  status: string;
  canAccept: boolean;
  belongsToCurrentAgreement: boolean;
};
type Agreement = {
  membershipId: string;
  role: string;
  status: string;
  versions: Term[];
};

for (const width of [1440, 390]) {
  test(`recusa histórica após ${width === 1440 ? "saída" : "novo vínculo de atendente"} com API/PostgreSQL reais em ${width}px`, async ({
    browser,
    request,
  }) => {
    test.setTimeout(180000);
    const owner = await authenticateQaActor(env);
    const ownerHeaders = {
      Authorization: `Bearer ${owner.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const suffix = randomBytes(8).toString("hex");
    const email = `finance-history-${suffix}@example.test`;
    const password = `Qa!9${randomBytes(16).toString("hex")}`;
    const account = await request.post(env.apiUrl + "/api/contas/convites", {
      headers: ownerHeaders,
      data: {
        nome: `Profissional histórico ${suffix}`,
        email,
        gerenciaContas: false,
      },
    });
    expect(account.status()).toBe(200);
    const defined = await request.post(
      env.apiUrl + "/api/acesso/definir-senha",
      { data: { token: (await account.json()).token, senha: password } },
    );
    expect(defined.status()).toBe(204);
    const created = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers: ownerHeaders,
      data: { nome: `Empresa histórico ${suffix}` },
    });
    expect(created.status()).toBe(201);
    const company = (await created.json()) as { id: string; nome: string };
    const companyPath = `/api/v2/empresas/${company.id}`;
    const space = await request.post(env.apiUrl + companyPath + "/espacos", {
      headers: ownerHeaders,
      data: { nome: "Sala histórica" },
    });
    expect(space.status()).toBe(201);
    const spaceId = (await space.json()).id as string;
    const professionalContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    try {
      const login = await professionalContext.request.post(
        env.apiUrl + "/api/auth/login",
        {
          headers: { "X-Agenda-Request": "1" },
          data: { email, senha: password },
        },
      );
      expect(login.status()).toBe(200);
      const professionalHeaders = {
        Authorization: `Bearer ${(await login.json()).accessToken}`,
        "X-Agenda-Request": "1",
      };
      const guest = await professionalContext.newPage();
      const invitationsPath = `/api/v2/convites-empresa/empresa/${company.id}`;
      const invitation = await request.post(env.apiUrl + invitationsPath, {
        headers: ownerHeaders,
        data: {
          email,
          role: "Profissional",
          periods: [
            { spaceId, dayOfWeek: 1, startsAt: "08:00", endsAt: "16:00" },
          ],
        },
      });
      expect(invitation.status()).toBe(201);
      const invitationId = (await invitation.json()).id as string;
      expect(
        (
          await request.post(
            env.apiUrl + `/api/v2/convites-empresa/${invitationId}/aceitar`,
            { headers: professionalHeaders },
          )
        ).status(),
      ).toBe(200);
      const members = await request.get(
        env.apiUrl + companyPath + "/termos-financeiros/vinculos",
        { headers: ownerHeaders },
      );
      expect(members.status()).toBe(200);
      const membershipId = ((await members.json()) as { id: string }[])[0].id;
      const termsPath = `${companyPath}/vinculos/${membershipId}/termos-financeiros`;
      const zoneResponse = await request.get(
        env.apiUrl + "/api/v2/fuso-horario",
        { headers: ownerHeaders },
      );
      expect(zoneResponse.status()).toBe(200);
      const officeToday = today((await zoneResponse.json()).timeZoneId);
      const previous = await request.post(env.apiUrl + termsPath, {
        headers: ownerHeaders,
        data: {
          effectiveFrom: moveDay(officeToday, 2),
          requiresAbsenceApproval: true,
        },
      });
      expect(previous.status()).toBe(201);
      const accepted = (await previous.json()) as Term;
      expect(
        (
          await request.post(
            env.apiUrl + termsPath + `/${accepted.id}/aceitar`,
            { headers: professionalHeaders },
          )
        ).status(),
      ).toBe(200);
      const proposed = await request.post(env.apiUrl + termsPath, {
        headers: ownerHeaders,
        data: {
          effectiveFrom: moveDay(officeToday, 3),
          requiresAbsenceApproval: false,
        },
      });
      expect(proposed.status()).toBe(201);
      let pending = (await proposed.json()) as Term;
      if (width === 1440) {
        await guest.goto(env.uiUrl + "/#/financeiro");
        const currentHistory = guest.getByRole("region", {
          name: "Histórico dos meus acordos",
          exact: true,
        });
        const currentAgreement = currentHistory.getByRole("article", {
          name: `Meu acordo em ${company.nome}`,
          exact: true,
        });
        await currentAgreement
          .getByRole("button", { name: "Recusar condição", exact: true })
          .click();
        expect(
          (
            await request.post(
              env.apiUrl + termsPath + `/${pending.id}/revogar`,
              { headers: ownerHeaders },
            )
          ).status(),
        ).toBe(200);
        const staleResponse = guest.waitForResponse(
          (response) =>
            new URL(response.url()).pathname ===
            termsPath + `/${pending.id}/recusar`,
        );
        await guest
          .getByRole("dialog", { name: "Recusar condição", exact: true })
          .getByRole("button", {
            name: "Confirmar recusa da condição",
            exact: true,
          })
          .click();
        expect((await staleResponse).status()).toBe(409);
        await expect(guest.getByRole("dialog")).toHaveCount(0);
        await expect(currentHistory).toContainText(
          "A proposta de condições já foi respondida ou revogada.",
        );
        await expect(currentAgreement).toContainText(
          `Versão ${pending.versionNumber} · Revogada`,
        );
        await expect(
          currentAgreement.getByRole("button", {
            name: "Recusar condição",
            exact: true,
          }),
        ).toHaveCount(0);
        const replacement = await request.post(env.apiUrl + termsPath, {
          headers: ownerHeaders,
          data: {
            effectiveFrom: moveDay(officeToday, 3),
            requiresAbsenceApproval: false,
          },
        });
        expect(replacement.status()).toBe(201);
        pending = (await replacement.json()) as Term;
      }
      const exitsPath = companyPath + "/saidas-vinculo";
      const exit = await request.post(env.apiUrl + exitsPath + "/minha", {
        headers: professionalHeaders,
        data: { desiredExitDate: officeToday },
      });
      expect(exit.status()).toBe(201);
      const exitId = (await exit.json()).id as string;
      expect(
        (
          await request.post(env.apiUrl + exitsPath + `/${exitId}/aprovar`, {
            headers: ownerHeaders,
          })
        ).status(),
      ).toBe(200);
      await expect
        .poll(
          async () => {
            const response = await request.get(env.apiUrl + exitsPath, {
              headers: ownerHeaders,
            });
            expect(response.status()).toBe(200);
            return (
              (await response.json()) as { id: string; status: string }[]
            ).find((item) => item.id === exitId)?.status;
          },
          { timeout: 90000 },
        )
        .toBe("Completed");
      if (width === 390) {
        const attendant = await request.post(env.apiUrl + invitationsPath, {
          headers: ownerHeaders,
          data: { email, role: "Atendente", periods: [] },
        });
        expect(attendant.status()).toBe(201);
        const attendantId = (await attendant.json()).id as string;
        expect(
          (
            await request.post(
              env.apiUrl + `/api/v2/convites-empresa/${attendantId}/aceitar`,
              { headers: professionalHeaders },
            )
          ).status(),
        ).toBe(200);
      }
      const historyPath = "/api/v2/financeiro/meus-acordos";
      const ownHistory = await request.get(env.apiUrl + historyPath, {
        headers: professionalHeaders,
      });
      expect(ownHistory.status()).toBe(200);
      const ownAgreement = ((await ownHistory.json()) as Agreement[]).find(
        (agreement) => agreement.membershipId === membershipId,
      );
      expect(ownAgreement).toMatchObject(
        width === 1440
          ? { role: "Profissional", status: "Encerrado" }
          : { role: "Atendente", status: "Ativo" },
      );
      expect(
        ownAgreement?.versions.find((term) => term.id === pending.id),
      ).toMatchObject({
        status: "Pending",
        belongsToCurrentAgreement: false,
        canAccept: false,
      });
      expect(
        (
          await request.post(
            env.apiUrl + termsPath + `/${pending.id}/aceitar`,
            { headers: professionalHeaders },
          )
        ).status(),
      ).toBe(404);
      await guest.goto(env.uiUrl + "/#/empresas");
      if (width === 1440) {
        await expect(
          guest.getByText("Você ainda não tem empresas nesta conta.", {
            exact: true,
          }),
        ).toBeVisible();
        expect(
          (
            await request.get(env.apiUrl + companyPath, {
              headers: professionalHeaders,
            })
          ).status(),
        ).toBe(404);
        await expect(
          guest
            .getByRole("combobox", { name: "Empresa", exact: true })
            .locator(`option[value="${company.id}"]`),
        ).toHaveCount(0);
      } else {
        await guest
          .getByRole("combobox", { name: "Empresa", exact: true })
          .selectOption(company.id);
        await expect(
          guest.getByRole("heading", {
            name: company.nome,
            level: 2,
            exact: true,
          }),
        ).toBeVisible();
      }
      await expect(
        guest.getByRole("region", {
          name: "Condições do vínculo",
          exact: true,
        }),
      ).toHaveCount(0);
      await guest.goto(env.uiUrl + "/#/financeiro");
      const historyPanel = guest.getByRole("region", {
        name: "Histórico dos meus acordos",
        exact: true,
      });
      const agreementCard = historyPanel.getByRole("article", {
        name: `Meu acordo em ${company.nome}`,
        exact: true,
      });
      const pendingCard = agreementCard.locator(".invitation-period").filter({
        has: guest.getByRole("heading", {
          name: `Versão ${pending.versionNumber} · Aguardando resposta`,
          exact: true,
        }),
      });
      await expect(pendingCard).toContainText("Versão histórica");
      await expect(
        historyPanel.getByRole("button", {
          name: "Aceitar condição",
          exact: true,
        }),
      ).toHaveCount(0);
      await pendingCard
        .getByRole("button", {
          name: "Recusar condição",
          exact: true,
        })
        .click();
      const dialog = guest.getByRole("dialog", {
        name: "Recusar condição",
        exact: true,
      });
      await expect(dialog).toContainText(company.nome);
      await expect(dialog).toContainText(
        "não calcula cobrança, comissão ou aluguel",
      );
      await dialog.getByRole("button", { name: "Voltar", exact: true }).click();
      const unchanged = await request.get(env.apiUrl + termsPath, {
        headers: professionalHeaders,
      });
      expect(unchanged.status()).toBe(200);
      expect(
        ((await unchanged.json()) as Term[]).find(
          (term) => term.id === pending.id,
        )?.status,
      ).toBe("Pending");
      await pendingCard
        .getByRole("button", {
          name: "Recusar condição",
          exact: true,
        })
        .click();
      const declinePath = termsPath + `/${pending.id}/recusar`;
      if (width === 1440) {
        let forwardedStatus = 0;
        let posts = 0;
        await guest.route(`**${declinePath}`, async (route) => {
          posts += 1;
          const actual = await route.fetch();
          forwardedStatus = actual.status();
          await route.abort("failed");
        });
        const dropped = guest.waitForEvent("requestfailed", {
          predicate: (pendingRequest) =>
            new URL(pendingRequest.url()).pathname === declinePath,
        });
        await dialog
          .getByRole("button", {
            name: "Confirmar recusa da condição",
            exact: true,
          })
          .evaluate((button: HTMLButtonElement) => {
            button.click();
            button.click();
          });
        await dropped;
        expect(forwardedStatus).toBe(200);
        expect(posts).toBe(1);
        await expect(dialog).toContainText(
          "Não conseguimos confirmar o resultado",
        );
        await expect(
          dialog.getByRole("button", {
            name: "Confirmar recusa da condição",
            exact: true,
          }),
        ).toBeDisabled();
        await guest.route(`**${historyPath}`, (route) => route.abort("failed"));
        const failedHistory = guest.waitForEvent("requestfailed", {
          predicate: (pendingRequest) =>
            new URL(pendingRequest.url()).pathname === historyPath,
        });
        await dialog
          .getByRole("button", {
            name: "Conferir resultado antes de repetir",
            exact: true,
          })
          .click();
        await failedHistory;
        await expect(
          dialog.getByRole("button", {
            name: "Conferir resultado antes de repetir",
            exact: true,
          }),
        ).toBeEnabled();
        await expect(
          dialog.getByRole("button", {
            name: "Confirmar recusa da condição",
            exact: true,
          }),
        ).toBeDisabled();
        await guest.unroute(`**${historyPath}`);
        await dialog
          .getByRole("button", {
            name: "Conferir resultado antes de repetir",
            exact: true,
          })
          .click();
        await expect(dialog).toHaveCount(0);
        expect(posts).toBe(1);
      } else {
        const response = guest.waitForResponse(
          (item) => new URL(item.url()).pathname === declinePath,
        );
        await dialog
          .getByRole("button", {
            name: "Confirmar recusa da condição",
            exact: true,
          })
          .click();
        expect((await response).status()).toBe(200);
      }
      await expect(agreementCard).toContainText(
        `Versão ${pending.versionNumber} · Recusada`,
      );
      await expect(
        agreementCard.getByRole("button", {
          name: "Recusar condição",
          exact: true,
        }),
      ).toHaveCount(0);
      await guest.reload();
      await expect(agreementCard).toContainText(
        `Versão ${pending.versionNumber} · Recusada`,
      );
      await expect(agreementCard).toContainText(
        `Versão ${accepted.versionNumber} · Aceita`,
      );
      const durable = await request.get(env.apiUrl + termsPath, {
        headers: professionalHeaders,
      });
      expect(durable.status()).toBe(200);
      const versions = (await durable.json()) as Term[];
      expect(versions.find((term) => term.id === pending.id)?.status).toBe(
        "Declined",
      );
      expect(versions.find((term) => term.id === accepted.id)?.status).toBe(
        "Accepted",
      );
      const audit = await request.get(
        env.apiUrl + companyPath + "/auditoria?limit=100",
        {
          headers: ownerHeaders,
        },
      );
      expect(audit.status()).toBe(200);
      expect(
        (await audit.json()).items.filter(
          (item: { recursoId: string; acao: string }) =>
            item.recursoId === pending.id &&
            item.acao === "TermosFinanceiros.Recusados",
        ),
      ).toHaveLength(1);
      const notices = await request.get(
        env.apiUrl + "/api/v2/financeiro/avisos",
        {
          headers: ownerHeaders,
        },
      );
      expect(notices.status()).toBe(200);
      expect(
        (
          (await notices.json()) as { versionId: string; kind: string }[]
        ).filter(
          (notice) =>
            notice.versionId === pending.id && notice.kind === "Declined",
        ),
      ).toHaveLength(1);
      expect(
        await guest.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
    } finally {
      await professionalContext.close();
    }
  });
}
