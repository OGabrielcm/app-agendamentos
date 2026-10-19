import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { dateLabel, moveDay, today } from "../../shared/time";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";
import MonetaryTermsEditor from "./MonetaryTermsEditor";
import MonetaryTermsSummary from "./MonetaryTermsSummary";
import {
  emptyMonetaryTermsForm,
  readMonetaryTermsForm,
} from "./financialTerms";
import type { MonetaryTerms } from "./financialTerms";

type Membership = {
  id: string;
  userId: string;
  name: string;
  role: string;
  status: string;
};
export type FinancialTerm = {
  id: string;
  membershipId: string;
  agreementInvitationId: string;
  versionNumber: number;
  effectiveFrom: string;
  requiresAbsenceApproval: boolean;
  status: string;
  proposedAtUtc: string;
  decidedAtUtc: string | null;
  monetaryTermsState: string;
  monetaryTerms: MonetaryTerms | null;
  canAccept: boolean;
  belongsToCurrentAgreement: boolean;
};
type Decision = "aceitar" | "recusar" | "revogar";
const decisions: Record<Decision, string> = {
  aceitar: "Aceitar condição",
  recusar: "Recusar condição",
  revogar: "Revogar proposta",
};
export const financialTermStatusLabels: Record<string, string> = {
  Pending: "Aguardando resposta",
  Accepted: "Aceita",
  Declined: "Recusada",
  Revoked: "Revogada",
};
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

export default function CompanyFinancialTerms({
  api,
  companyId,
  owner,
  userId,
  zone,
}: {
  api: Api;
  companyId: string;
  owner: boolean;
  userId: string;
  zone?: string;
}) {
  const memberships = useQuery<Membership[]>(
    `financial-term-memberships:${companyId}`,
    (signal) =>
      api(`/api/v2/empresas/${companyId}/termos-financeiros/vinculos`, {
        signal,
      }),
  );
  const [membershipId, setMembershipId] = useState("");
  const selected = memberships.data?.find((item) => item.id === membershipId);
  return (
    <section className="panel access-panel" aria-label="Condições do vínculo">
      <h2>Condições do vínculo</h2>
      <p>
        Aprovação de ausência, aluguel e comissão exigem proposta e aceite do
        profissional. Uma versão aceita entra em vigor na data futura combinada.
      </p>
      <p>
        Confira o conjunto completo de condições antes de aceitar. Valores não
        informados continuam desconhecidos. Dias de corte dos acertos ainda
        aguardam definição; o aceite não gera cobrança ou pagamento automático.
      </p>
      {memberships.loading ? (
        <Spinner />
      ) : memberships.error ? (
        <ErrorBox retry={memberships.reload}>{memberships.error}</ErrorBox>
      ) : memberships.data?.length ? (
        <label>
          Profissional do acordo
          <select
            value={membershipId}
            onChange={(event) => setMembershipId(event.target.value)}
          >
            <option value="">Selecione o vínculo</option>
            {memberships.data.map((membership) => (
              <option key={membership.id} value={membership.id}>
                {membership.name}
              </option>
            ))}
          </select>
        </label>
      ) : (
        <p>Nenhum vínculo profissional ativo disponível para consultar.</p>
      )}
      {selected ? (
        <TermWorkspace
          key={selected.id}
          api={api}
          companyId={companyId}
          membership={selected}
          owner={owner}
          professional={selected.userId === userId}
          zone={zone}
        />
      ) : null}
    </section>
  );
}

export function TermSummary({ term }: { term: FinancialTerm }) {
  return (
    <>
      <p>Vigência a partir de {dateLabel(term.effectiveFrom)}.</p>
      <p>
        {term.requiresAbsenceApproval
          ? "Ausência exige aprovação da empresa."
          : "Ausência não exige aprovação da empresa."}
      </p>
      <MonetaryTermsSummary terms={term.monetaryTerms} />
    </>
  );
}

function TermWorkspace({
  api,
  companyId,
  membership,
  owner,
  professional,
  zone,
}: {
  api: Api;
  companyId: string;
  membership: Membership;
  owner: boolean;
  professional: boolean;
  zone?: string;
}) {
  const basePath = `/api/v2/empresas/${companyId}/vinculos/${membership.id}/termos-financeiros`;
  const terms = useQuery<FinancialTerm[]>(
    `financial-terms:${basePath}`,
    (signal) => api(basePath, { signal }),
  );
  const [effectiveFrom, setEffectiveFrom] = useState("");
  const [absenceApproval, setAbsenceApproval] = useState("");
  const [monetaryForm, setMonetaryForm] = useState(emptyMonetaryTermsForm);
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [decision, setDecision] = useState<{
    action: Decision;
    term: FinancialTerm;
  } | null>(null);
  const alive = useRef(true);
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
    };
  }, []);
  const officeToday = zone ? today(zone) : "";
  const activeProfessional =
    membership.role === "Profissional" && membership.status === "Ativo";
  const effective = useQuery<{ term: FinancialTerm | null }>(
    `financial-terms-effective:${basePath}:${officeToday}:${terms.data?.map((term) => `${term.id}:${term.status}:${term.belongsToCurrentAgreement}`).join("|") || "waiting"}`,
    async (signal) => {
      if (!officeToday || !terms.data || !activeProfessional)
        return { term: null };
      try {
        const term = await api<FinancialTerm>(
          `${basePath}/vigente?date=${officeToday}`,
          { signal },
        );
        return { term };
      } catch (cause) {
        if (
          cause instanceof ApiError &&
          cause.status === 404 &&
          cause.code === "TERMOS_SEM_VERSAO_VIGENTE"
        )
          return { term: null };
        throw cause;
      }
    },
  );
  const pending = terms.data?.some(
    (term) => term.status === "Pending" && term.belongsToCurrentAgreement,
  );
  const previousMonetaryTerms =
    terms.data?.find(
      (term) =>
        term.status === "Accepted" &&
        term.belongsToCurrentAgreement &&
        term.monetaryTerms !== null,
    )?.monetaryTerms || null;
  const monetaryRequired = previousMonetaryTerms !== null;
  const includeMonetaryTerms = monetaryRequired || monetaryForm.included;
  const monetaryTerms = includeMonetaryTerms
    ? readMonetaryTermsForm(monetaryForm)
    : null;
  const unavailable =
    busy || uncertain || terms.loading || Boolean(terms.error);

  async function reconcile() {
    setBusy(true);
    try {
      await api<FinancialTerm[]>(basePath);
      if (!alive.current) return;
      setUncertain(false);
      setDecision(null);
      setError("");
      terms.reload();
      effective.reload();
    } catch (cause) {
      if (alive.current) setError(failure(cause));
    } finally {
      if (alive.current) setBusy(false);
    }
  }

  async function propose(event: FormEvent) {
    event.preventDefault();
    if (
      unavailable ||
      pending ||
      !zone ||
      !effectiveFrom ||
      !absenceApproval ||
      effectiveFrom <= officeToday ||
      (includeMonetaryTerms && !monetaryTerms)
    )
      return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api<FinancialTerm>(
        basePath,
        json("POST", {
          effectiveFrom,
          requiresAbsenceApproval: absenceApproval === "yes",
          ...(includeMonetaryTerms ? { monetaryTerms } : {}),
        }),
      );
      if (!alive.current) return;
      setEffectiveFrom("");
      setAbsenceApproval("");
      setMonetaryForm(emptyMonetaryTermsForm());
      setNotice("Condição proposta. Aguarde o aceite do profissional.");
      terms.reload();
    } catch (cause) {
      if (!alive.current) return;
      setUncertain(cause instanceof ApiError && cause.uncertain);
      setError(failure(cause));
      if (!(cause instanceof ApiError && cause.uncertain)) terms.reload();
    } finally {
      if (alive.current) setBusy(false);
    }
  }

  async function resolve() {
    if (!decision) return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api<FinancialTerm>(
        `${basePath}/${decision.term.id}/${decision.action}`,
        json("POST"),
      );
      if (!alive.current) return;
      setNotice(
        decision.action === "aceitar"
          ? "Condição aceita. Sua vigência começa na data combinada."
          : decision.action === "recusar"
            ? "Condição recusada. As condições aceitas anteriores permanecem."
            : "Proposta revogada. As condições aceitas anteriores permanecem.",
      );
      setDecision(null);
      terms.reload();
    } catch (cause) {
      if (!alive.current) return;
      setUncertain(cause instanceof ApiError && cause.uncertain);
      setError(failure(cause));
      if (!(cause instanceof ApiError && cause.uncertain)) terms.reload();
    } finally {
      if (alive.current) setBusy(false);
    }
  }

  return (
    <div>
      <button
        className="button"
        type="button"
        disabled={busy}
        onClick={() => void reconcile()}
      >
        {uncertain
          ? "Conferir resultado antes de repetir"
          : "Atualizar condições"}
      </button>
      {terms.loading ? (
        <Spinner label="Consultando versões do acordo…" />
      ) : terms.error ? (
        <ErrorBox retry={terms.reload}>{terms.error}</ErrorBox>
      ) : (
        <>
          <div className="invitation-card">
            <h3>Condições vigentes do acordo</h3>
            {!activeProfessional ? (
              <p>
                Este vínculo não é um acordo profissional ativo. Consulte abaixo
                as versões históricas.
              </p>
            ) : zone ? (
              effective.loading ? (
                <Spinner label="Consultando condição vigente…" />
              ) : effective.error ? (
                <ErrorBox retry={effective.reload}>{effective.error}</ErrorBox>
              ) : effective.data?.term ? (
                <>
                  <p>
                    Versão {effective.data.term.versionNumber} · aceita e
                    vigente.
                  </p>
                  <TermSummary term={effective.data.term} />
                </>
              ) : (
                <p>
                  Ainda não há condição aceita em vigor. Não presuma que uma
                  ausência dispensa aprovação.
                </p>
              )
            ) : (
              <p>O fuso da agenda é necessário para confirmar a vigência.</p>
            )}
          </div>
          {owner && activeProfessional ? (
            <form
              className="form-grid"
              onSubmit={(event) => void propose(event)}
            >
              <fieldset disabled={unavailable || pending || !zone}>
                <legend>Propor nova condição</legend>
                <label>
                  Data futura de vigência
                  <input
                    type="date"
                    required
                    min={officeToday ? moveDay(officeToday, 1) : undefined}
                    value={effectiveFrom}
                    onChange={(event) => setEffectiveFrom(event.target.value)}
                  />
                </label>
                <label>
                  Ausência exige aprovação da empresa?
                  <select
                    required
                    value={absenceApproval}
                    onChange={(event) => setAbsenceApproval(event.target.value)}
                  >
                    <option value="">Escolha a condição</option>
                    <option value="yes">Sim, exige aprovação</option>
                    <option value="no">Não exige aprovação</option>
                  </select>
                </label>
                <p className="hint">Datas no fuso {zone || "da agenda"}.</p>
                <MonetaryTermsEditor
                  value={monetaryForm}
                  onChange={setMonetaryForm}
                  required={monetaryRequired}
                  previous={previousMonetaryTerms}
                />
                <button
                  className="button primary"
                  disabled={
                    !effectiveFrom ||
                    !absenceApproval ||
                    effectiveFrom <= officeToday ||
                    (includeMonetaryTerms && !monetaryTerms)
                  }
                >
                  {busy
                    ? "Propondo…"
                    : includeMonetaryTerms
                      ? "Propor condições do acordo"
                      : "Propor condição de ausência"}
                </button>
              </fieldset>
              {pending ? (
                <p>
                  Responda ou revogue a proposta pendente antes de propor outra.
                </p>
              ) : null}
            </form>
          ) : null}
          <h3>Versões propostas e aceitas</h3>
          {terms.data?.length ? (
            terms.data.map((term) => (
              <article
                className="invitation-card"
                key={term.id}
                aria-label={`Versão ${term.versionNumber} do acordo`}
              >
                <h4>
                  Versão {term.versionNumber} ·{" "}
                  {financialTermStatusLabels[term.status] || term.status}
                </h4>
                <TermSummary term={term} />
                {!term.belongsToCurrentAgreement ? (
                  <p>
                    Histórico de um acordo anterior. Esta versão não se aplica
                    ao vínculo atual.
                  </p>
                ) : null}
                {term.belongsToCurrentAgreement &&
                term.status === "Accepted" &&
                term.effectiveFrom > officeToday ? (
                  <p>
                    Aceita para vigência futura; a condição vigente permanece
                    até essa data.
                  </p>
                ) : null}
                {term.belongsToCurrentAgreement &&
                term.status === "Pending" &&
                !term.canAccept ? (
                  <p>
                    A data de vigência já chegou. Esta proposta precisa ser
                    recusada ou revogada antes de criar uma nova data futura.
                  </p>
                ) : null}
                {term.status === "Pending" ? (
                  <div className="form-actions">
                    {(professional
                      ? (["aceitar", "recusar"] as const)
                      : []
                    ).map((action) => (
                      <button
                        className={
                          action === "aceitar" ? "button primary" : "button"
                        }
                        type="button"
                        key={action}
                        disabled={
                          unavailable ||
                          (action === "aceitar" && !term.canAccept)
                        }
                        onClick={() => {
                          setError("");
                          setDecision({ action, term });
                        }}
                      >
                        {decisions[action]}
                      </button>
                    ))}
                    {owner ? (
                      <button
                        className="button"
                        type="button"
                        disabled={unavailable}
                        onClick={() => {
                          setError("");
                          setDecision({ action: "revogar", term });
                        }}
                      >
                        Revogar proposta
                      </button>
                    ) : null}
                  </div>
                ) : null}
              </article>
            ))
          ) : (
            <p>Nenhuma versão proposta para este vínculo.</p>
          )}
        </>
      )}
      {!decision ? <ErrorBox>{error}</ErrorBox> : null}
      {notice ? <p role="status">{notice}</p> : null}
      {decision ? (
        <Modal
          title={decisions[decision.action]}
          busy={busy}
          close={() => {
            if (!busy) setDecision(null);
          }}
        >
          <div className="modal-body">
            <p>
              Confira a versão {decision.term.versionNumber} de{" "}
              {membership.name}.
            </p>
            <TermSummary term={decision.term} />
            <p>
              {decision.action === "aceitar"
                ? "O aceite confirma as condições mostradas para a data futura. A condição anterior continua válida até essa data. Nenhum pagamento será registrado automaticamente."
                : "Esta proposta deixará de aguardar resposta. As condições aceitas anteriormente permanecem válidas."}
            </p>
            <ErrorBox>{error}</ErrorBox>
            {uncertain ? (
              <button
                className="button"
                type="button"
                disabled={busy}
                onClick={() => void reconcile()}
              >
                Conferir resultado antes de repetir
              </button>
            ) : null}
          </div>
          <footer className="modal-footer">
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setDecision(null)}
            >
              Voltar
            </button>
            <button
              className="button primary"
              type="button"
              disabled={unavailable}
              onClick={() => void resolve()}
            >
              {busy
                ? "Confirmando…"
                : decisions[decision.action] === "Aceitar condição"
                  ? "Confirmar aceite da condição"
                  : decision.action === "recusar"
                    ? "Confirmar recusa da condição"
                    : "Confirmar revogação da proposta"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </div>
  );
}
