import type { Api } from "../../shared/api";
import { useQuery } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

type PlanRights = {
  context: string;
  state: string;
  evaluatedAtUtc: string;
  paidCycle: {
    id: string;
    startsAtUtc: string;
    endsAtUtc: string;
    origin: string;
    spaceLimit: number | null;
  } | null;
  monthlyBookingLimit: number | null;
  spaceLimit: number | null;
  canCreateBookings: boolean;
  canCreateInvitations: boolean;
  canCreateFinancialEntries: boolean;
  canReadFinancialHistory: boolean;
  canExportFinancialData: boolean;
  canGeneratePaidFinancialReport: boolean;
  debtState: string;
  pendingReasons: string[];
  benefitFromCompanyId: string | null;
};

const stateLabels: Record<string, string> = {
  Free: "Gratuito",
  Paid: "Ciclo pago vigente",
  AdministrativePilot: "Piloto administrativo",
  Unverified: "Direitos ainda não comprovados",
  Inactive: "Empresa sem operação habilitada",
  Expired: "Ciclo pago encerrado",
  NeedsSpaceSelection: "Escolha de espaços pendente",
};
const originLabels: Record<string, string> = {
  SyntheticTest: "fato sintético de teste; não comprova pagamento processado",
  ApprovedPayment: "pagamento aprovado registrado",
};
const pendingLabels: Record<string, string> = {
  PAYMENT_INTEGRATION_PENDING: "A integração de cobrança ainda está pendente.",
  DEBT_STATUS_UNKNOWN: "A situação de dívida ainda é desconhecida.",
  LEGACY_SUBSCRIPTION_UNVERIFIED:
    "A indicação anterior de assinatura não possui um ciclo pago comprovado.",
  PAID_CYCLE_EXPIRED: "O ciclo pago anterior encerrou sua vigência.",
  SYNTHETIC_PAYMENT_FACT:
    "O ciclo contém um fato sintético de teste e não comprova pagamento processado.",
  SPACE_SELECTION_REQUIRED:
    "A quantidade de espaços ativos excede a capacidade vigente. Escolha os espaços que permanecerão ativos antes de criar reservas ou convites.",
};

function instant(value: string) {
  return new Date(value).toLocaleString("pt-BR", { timeZone: "UTC" });
}

export default function PlanRightsPanel({
  api,
  companyId,
  companies = [],
}: {
  api: Api;
  companyId?: string;
  companies?: { id: string; nome: string }[];
}) {
  const rights = useQuery<PlanRights>(
    `plan-rights:${companyId || "personal"}`,
    (signal) =>
      api(
        companyId
          ? `/api/v2/empresas/${companyId}/direitos`
          : "/api/v2/particular/direitos",
        { signal },
      ),
  );
  const current = rights.data;
  return (
    <div className="panel access-panel">
      <h2>Direitos do plano neste contexto</h2>
      <p>
        {companyId
          ? "As permissões da sua função se aplicam apenas a esta empresa."
          : "Sua atuação particular preserva seus dados separados das empresas."}
      </p>
      <button className="button" type="button" onClick={rights.reload}>
        Atualizar direitos
      </button>
      {rights.loading ? (
        <Spinner label="Consultando direitos do plano…" />
      ) : rights.error ? (
        <ErrorBox retry={rights.reload}>{rights.error}</ErrorBox>
      ) : current ? (
        <>
          <p>
            <strong>{stateLabels[current.state] || current.state}</strong>
          </p>
          {current.state === "AdministrativePilot" ? (
            <p className="notice" role="status">
              O piloto permite a operação administrativa autorizada. Ele não
              comprova uma assinatura paga nem libera benefícios financeiros.
            </p>
          ) : null}
          {current.paidCycle ? (
            <div className="invitation-card">
              <h3>Ciclo pago registrado</h3>
              <p>
                De {instant(current.paidCycle.startsAtUtc)} até{" "}
                {instant(current.paidCycle.endsAtUtc)} (UTC). A vigência termina
                no instante final.
              </p>
              <p>
                Origem do direito:{" "}
                {originLabels[current.paidCycle.origin] ||
                  current.paidCycle.origin}
                .
              </p>
            </div>
          ) : null}
          {!companyId && current.benefitFromCompanyId ? (
            <p className="notice" role="status">
              Seu financeiro particular recebe o benefício do ciclo pago de{" "}
              {companies.find(
                (company) => company.id === current.benefitFromCompanyId,
              )?.nome || "uma empresa de sua propriedade"}
              . Consulte a empresa para conferir a vigência desse ciclo. A cota
              particular segue o limite mostrado neste contexto.
            </p>
          ) : null}
          {companyId ? (
            <p>
              Capacidade deste contexto:{" "}
              {current.spaceLimit ?? "não comprovada"}
              {current.spaceLimit === null ? "." : " espaços físicos."} As
              faixas de plano são 5, 10 ou 20 espaços, independentemente da
              quantidade de pessoas na equipe.
            </p>
          ) : (
            <p>
              {current.monthlyBookingLimit !== null
                ? `Limite: ${current.monthlyBookingLimit} reservas particulares por mês do atendimento.`
                : current.state === "Paid"
                  ? "O ciclo pago vigente retira a cota mensal da atuação particular."
                  : "O limite mensal ainda não foi comprovado."}{" "}
              Reservas nas empresas não consomem a cota particular.
              Cancelamentos liberam vagas; concluídos e não comparecimentos
              continuam contando.
            </p>
          )}
          <ul className="audit-list">
            {[
              ["Criar agendamentos", current.canCreateBookings],
              ...(companyId
                ? [["Criar convites", current.canCreateInvitations] as const]
                : []),
              [
                "Criar lançamentos financeiros",
                current.canCreateFinancialEntries,
              ],
              [
                "Consultar histórico financeiro",
                current.canReadFinancialHistory,
              ],
              ["Exportar dados financeiros", current.canExportFinancialData],
              [
                "Emitir relatório financeiro pago",
                current.canGeneratePaidFinancialReport,
              ],
            ].map(([label, allowed]) => (
              <li className="audit-item" key={String(label)}>
                <strong>{label}</strong>
                <span>
                  {allowed ? "Direito permitido" : "Direito bloqueado"}
                </span>
              </li>
            ))}
          </ul>
          <p>
            Situação de dívida:{" "}
            {current.debtState === "Unknown"
              ? "desconhecida"
              : current.debtState}
            . Uma situação desconhecida não comprova ausência de débito.
          </p>
          {current.pendingReasons.length ? (
            <div className="notice" role="status">
              <strong>Pendências deste contexto</strong>
              <ul>
                {current.pendingReasons.map((reason) => (
                  <li key={reason}>{pendingLabels[reason] || reason}</li>
                ))}
              </ul>
            </div>
          ) : null}
          <p className="hint">
            Avaliado em {instant(current.evaluatedAtUtc)} (UTC). As operações
            conferem novamente os direitos e as permissões atuais.
          </p>
        </>
      ) : null}
    </div>
  );
}
