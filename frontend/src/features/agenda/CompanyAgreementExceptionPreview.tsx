import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type FormEvent,
} from "react";
import type { Api } from "../../shared/api";
import { ApiError, json, message, useQuery } from "../../shared/api";
import { dateLabel, officeStamp, today } from "../../shared/time";
import CompanyBookingExceptionProposals from "./CompanyBookingExceptionProposals";
import { ErrorBox, Spinner } from "../../shared/components/UI";

type Options = {
  contractVersion: string;
  companyId: string;
  canPreview: boolean;
  operationEnabled: boolean;
  timeZoneId: string;
  professionals: {
    id: string;
    name: string;
    membershipId: string;
    currentInvitationId: string;
    rootInvitationId: string;
  }[];
  spaces: { id: string; name: string }[];
  services: {
    id: string;
    name: string;
    professionalId: string | null;
    durationMinutes: number;
    price: number;
  }[];
};
export type ExceptionPreview = {
  contractVersion: string;
  previewDigest: string;
  companyId: string;
  professionalId: string;
  professionalName: string;
  spaceId: string;
  spaceName: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  timeZoneId: string;
  previewedAtUtc: string;
  agreement: {
    membershipId: string;
    currentInvitationId: string;
    rootInvitationId: string;
    periods: {
      spaceId: string;
      spaceName: string;
      dayOfWeek: number;
      startsAt: string;
      endsAt: string;
    }[];
  };
  withinAgreement: boolean;
  canPrepareException: boolean;
  financialTermsState: "Known" | "Unknown";
  conflicts: { code: string; message: string }[];
  approvals: {
    professional: { required: true; accepted: false };
    company: { required: true; accepted: false };
  };
  reservationCreated: false;
};
type Props = {
  api: Api;
  actorId: string;
  companyId: string;
  companyName: string;
  initialDate: string;
  zoneId: string;
  onReservationCreated: () => void;
};
type Customer = { id: string; name: string; active: boolean };
const money = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});
const time = (value: string) => value.slice(0, 5);
const weekdays = [
  "Domingo",
  "Segunda-feira",
  "Terça-feira",
  "Quarta-feira",
  "Quinta-feira",
  "Sexta-feira",
  "Sábado",
];
function record(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === "object" && !Array.isArray(value);
}
function validCustomers(value: unknown): value is Customer[] {
  return (
    Array.isArray(value) &&
    value.every(
      (item) =>
        record(item) &&
        typeof item.id === "string" &&
        typeof item.name === "string" &&
        typeof item.active === "boolean",
    )
  );
}
function validOptions(value: unknown, companyId: string): value is Options {
  return (
    record(value) &&
    value.contractVersion === "m2-preview-v0.1" &&
    value.companyId === companyId &&
    typeof value.canPreview === "boolean" &&
    typeof value.operationEnabled === "boolean" &&
    typeof value.timeZoneId === "string" &&
    Array.isArray(value.professionals) &&
    value.professionals.every(
      (item) =>
        record(item) &&
        [
          item.id,
          item.name,
          item.membershipId,
          item.currentInvitationId,
          item.rootInvitationId,
        ].every((field) => typeof field === "string"),
    ) &&
    Array.isArray(value.spaces) &&
    value.spaces.every(
      (item) =>
        record(item) &&
        typeof item.id === "string" &&
        typeof item.name === "string",
    ) &&
    Array.isArray(value.services) &&
    value.services.every(
      (item) =>
        record(item) &&
        typeof item.id === "string" &&
        typeof item.name === "string" &&
        (item.professionalId === null ||
          typeof item.professionalId === "string") &&
        typeof item.durationMinutes === "number" &&
        typeof item.price === "number" &&
        Number.isFinite(item.durationMinutes) &&
        Number.isFinite(item.price),
    )
  );
}

function Panel({
  api,
  actorId,
  companyId,
  companyName,
  initialDate,
  zoneId,
  onReservationCreated,
}: Props) {
  const [date, setDate] = useState(initialDate);
  const [professionalId, setProfessionalId] = useState("");
  const [spaceId, setSpaceId] = useState("");
  const [serviceId, setServiceId] = useState("");
  const [customerId, setCustomerId] = useState("");
  const [startTime, setStartTime] = useState("");
  const [preview, setPreview] = useState<{
    api: Api;
    signature: string;
    result: ExceptionPreview;
  } | null>(null);
  const [busy, setBusy] = useState(false);
  const [workflowLocked, setWorkflowLocked] = useState(false);
  const [unavailable, setUnavailable] = useState(false);
  const [error, setError] = useState("");
  const request = useRef<AbortController | null>(null);
  const options = useQuery<{ api: Api; options: Options | null }>(
    `company-agreement-exception-options:${companyId}:${date}`,
    async (signal) => {
      if (!date) return { api, options: null };
      const result = await api<unknown>(
        `/api/v2/empresas/${companyId}/agendamentos/excecoes/opcoes?date=${date}`,
        { signal },
      );
      if (!validOptions(result, companyId))
        throw new Error(
          "As opções da exceção não puderam ser confirmadas. Atualize a consulta.",
        );
      return { api, options: result };
    },
  );
  const customers = useQuery<{ api: Api; customers: Customer[] | null }>(
    `company-agreement-exception-customers:${companyId}`,
    async (signal) => {
      const result = await api<unknown>(
        `/api/v2/empresas/${companyId}/clientes`,
        { signal },
      );
      if (!validCustomers(result))
        throw new Error("Os clientes da empresa não puderam ser confirmados.");
      return { api, customers: result };
    },
  );
  const currentOptions =
    options.data?.api === api ? options.data.options : null;
  const activeCustomers =
    customers.data?.api === api
      ? (customers.data.customers ?? []).filter((item) => item.active)
      : [];
  const selectedCustomer = activeCustomers.find(
    (item) => item.id === customerId,
  );
  const professional = currentOptions?.professionals.find(
    (item) => item.id === professionalId,
  );
  const space = currentOptions?.spaces.find((item) => item.id === spaceId);
  const services =
    currentOptions?.services.filter(
      (item) =>
        professional &&
        (item.professionalId === null ||
          item.professionalId === professional.id),
    ) ?? [];
  const service = services.find((item) => item.id === serviceId);
  const signature = JSON.stringify({
    companyId,
    initialDate,
    professionalId,
    spaceId,
    serviceId,
    customerId,
    date,
    startTime,
  });
  const currentPreview =
    preview?.api === api && preview.signature === signature
      ? preview.result
      : null;
  const future =
    !!date &&
    !!startTime &&
    `${date}T${startTime}` >
      officeStamp(currentOptions?.timeZoneId ?? zoneId).slice(0, 16);
  const complete =
    currentOptions?.canPreview &&
    professional &&
    space &&
    service &&
    future &&
    !unavailable;

  const invalidate = useCallback(() => {
    request.current?.abort();
    request.current = null;
    setPreview(null);
    setBusy(false);
    setError("");
  }, []);
  useEffect(() => {
    invalidate();
    setDate(initialDate);
    setProfessionalId("");
    setSpaceId("");
    setServiceId("");
    setCustomerId("");
    setStartTime("");
    setUnavailable(false);
    options.reload();
    return () => request.current?.abort();
  }, [api, initialDate, options.reload]);

  function current(controller: AbortController) {
    return !controller.signal.aborted && request.current === controller;
  }
  async function consult(event: FormEvent) {
    event.preventDefault();
    if (!complete || busy) return;
    invalidate();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    try {
      const result = await api<ExceptionPreview>(
        `/api/v2/empresas/${companyId}/agendamentos/excecoes/previa`,
        {
          ...json("POST", {
            professionalId,
            spaceId,
            serviceId,
            date,
            startTime,
          }),
          signal: controller.signal,
        },
      );
      if (
        result.contractVersion !== "m2-preview-v0.2" ||
        typeof result.previewDigest !== "string" ||
        !/^[0-9A-F]{64}$/.test(result.previewDigest) ||
        result.companyId !== companyId ||
        result.professionalId !== professionalId ||
        result.spaceId !== spaceId ||
        result.serviceId !== serviceId ||
        result.date !== date ||
        typeof result.startTime !== "string" ||
        time(result.startTime) !== startTime ||
        result.reservationCreated !== false
      ) {
        throw new Error(
          "O resultado da prévia não corresponde aos dados consultados. Consulte novamente.",
        );
      }
      if (current(controller)) setPreview({ api, signature, result });
    } catch (failure) {
      if (!current(controller)) return;
      setError(message(failure));
      if (failure instanceof ApiError) {
        if ([403, 404].includes(failure.status)) setUnavailable(true);
        if ([401, 403, 404, 409].includes(failure.status)) options.reload();
      }
    } finally {
      if (current(controller)) setBusy(false);
    }
  }

  return (
    <>
      <section
        className="panel access-panel"
        aria-label="Prévia de exceção pontual ao acordo"
      >
        <h2>Prévia de exceção pontual · {companyName}</h2>
        <p>
          Consulte um novo atendimento fora do horário ou espaço habitual do
          acordo. Esta consulta não cria reserva, guarda horário, registra
          proposta, altera o acordo ou envia avisos.
        </p>
        <p>
          Para mudar um atendimento já confirmado, use a proposta de alteração
          desse atendimento e o aceite do cliente.
        </p>
        <form className="form-grid" onSubmit={(event) => void consult(event)}>
          <label>
            Data da exceção pontual
            <input
              type="date"
              required
              min={today(zoneId)}
              value={date}
              disabled={workflowLocked}
              onChange={(event) => {
                invalidate();
                setDate(event.target.value);
                setProfessionalId("");
                setSpaceId("");
                setServiceId("");
                setStartTime("");
                setUnavailable(false);
              }}
            />
          </label>
          <button
            className="button secondary"
            type="button"
            disabled={workflowLocked || options.loading || !date}
            onClick={() => {
              invalidate();
              setUnavailable(false);
              options.reload();
            }}
          >
            Recarregar opções da exceção
          </button>
          {options.loading ? (
            <Spinner label="Consultando opções da exceção…" />
          ) : null}
          {options.error ? <ErrorBox>{options.error}</ErrorBox> : null}
          {currentOptions && !currentOptions.operationEnabled ? (
            <p role="status">
              Os direitos operacionais da empresa não habilitam esta prévia.
              Confira os direitos vigentes antes de consultar novamente.
            </p>
          ) : currentOptions && !currentOptions.canPreview ? (
            <p role="status">
              A prévia de exceção não está disponível neste contexto.
            </p>
          ) : null}
          {currentOptions?.canPreview ? (
            <>
              <label>
                Cliente da exceção
                <select
                  required
                  value={customerId}
                  disabled={
                    workflowLocked ||
                    customers.loading ||
                    !activeCustomers.length
                  }
                  onChange={(event) => {
                    invalidate();
                    setCustomerId(event.target.value);
                  }}
                >
                  <option value="">Escolha um cliente</option>
                  {activeCustomers.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
                </select>
              </label>
              {customers.loading ? (
                <Spinner label="Consultando clientes da empresa…" />
              ) : null}
              {customers.error ? <ErrorBox>{customers.error}</ErrorBox> : null}
              {!customers.loading &&
              !customers.error &&
              !activeCustomers.length ? (
                <p role="status">
                  Cadastre um cliente ativo para preparar a proposta.
                </p>
              ) : null}
              <p className="hint">
                O cliente escolhido será validado na criação da proposta; a
                consulta da prévia continua sem gravar dados.
              </p>
              <label>
                Profissional da exceção
                <select
                  required
                  value={professionalId}
                  disabled={workflowLocked}
                  onChange={(event) => {
                    invalidate();
                    setProfessionalId(event.target.value);
                    setServiceId("");
                  }}
                >
                  <option value="">Escolha um profissional</option>
                  {currentOptions.professionals.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Espaço da exceção
                <select
                  required
                  value={spaceId}
                  disabled={workflowLocked}
                  onChange={(event) => {
                    invalidate();
                    setSpaceId(event.target.value);
                  }}
                >
                  <option value="">Escolha um espaço</option>
                  {currentOptions.spaces.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Serviço da exceção
                <select
                  required
                  disabled={workflowLocked || !professional}
                  value={serviceId}
                  onChange={(event) => {
                    invalidate();
                    setServiceId(event.target.value);
                  }}
                >
                  <option value="">Escolha um serviço</option>
                  {services.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
                </select>
              </label>
              {service ? (
                <p>
                  Serviço atual: {service.durationMinutes} minutos ·{" "}
                  {money.format(service.price)}. Preço e duração consultivos;
                  nenhuma captura foi gravada.
                </p>
              ) : null}
              <label>
                Hora de início da exceção
                <input
                  type="time"
                  required
                  value={startTime}
                  disabled={workflowLocked}
                  onChange={(event) => {
                    invalidate();
                    setStartTime(event.target.value);
                  }}
                />
              </label>
              <p>Fuso da empresa: {currentOptions.timeZoneId}.</p>
              {startTime && !future ? (
                <p role="status">Escolha uma data e hora futuras.</p>
              ) : null}
            </>
          ) : null}
          <button
            className="button"
            disabled={!complete || busy || workflowLocked}
          >
            {busy ? "Consultando prévia…" : "Consultar prévia da exceção"}
          </button>
        </form>
        {busy ? <p role="status">Consultando sem alterar dados…</p> : null}
        {error ? <ErrorBox>{error}</ErrorBox> : null}
        {currentPreview ? (
          <section role="region" aria-label="Resultado da prévia de exceção">
            <h3>Atendimento consultado</h3>
            <p>
              {currentPreview.professionalName} · {currentPreview.spaceName} ·{" "}
              {currentPreview.serviceName}
            </p>
            <p>
              {dateLabel(currentPreview.date)} ·{" "}
              {time(currentPreview.startTime)}–{time(currentPreview.endTime)} ·
              Fuso {currentPreview.timeZoneId}.
            </p>
            <p>
              Preço atual do serviço: {money.format(currentPreview.price)} ·{" "}
              {currentPreview.durationMinutes} minutos. Esta consulta não
              congela preço ou condições financeiras.
            </p>
            <p>
              Consulta em{" "}
              {new Intl.DateTimeFormat("pt-BR", {
                timeZone: currentPreview.timeZoneId,
                dateStyle: "short",
                timeStyle: "short",
              }).format(new Date(currentPreview.previewedAtUtc))}
              . Consulte novamente se os fatos mudarem.
            </p>
            <h3>Acordo vigente consultado</h3>
            <ul>
              {currentPreview.agreement.periods.map((period, index) => (
                <li key={`${period.spaceId}:${period.dayOfWeek}:${index}`}>
                  {weekdays[period.dayOfWeek]} · {time(period.startsAt)}–
                  {time(period.endsAt)} · {period.spaceName}
                </li>
              ))}
            </ul>
            <details>
              <summary>Identificação do acordo consultado</summary>
              <dl className="detail-list">
                <div>
                  <dt>Vínculo profissional</dt>
                  <dd>{currentPreview.agreement.membershipId}</dd>
                </div>
                <div>
                  <dt>Acordo de horários atual</dt>
                  <dd>{currentPreview.agreement.currentInvitationId}</dd>
                </div>
                <div>
                  <dt>Raiz do acordo</dt>
                  <dd>{currentPreview.agreement.rootInvitationId}</dd>
                </div>
              </dl>
            </details>
            {currentPreview.withinAgreement ? (
              <p>
                O intervalo já está coberto pelo acordo vigente. Não é uma
                exceção pontual.
              </p>
            ) : (
              <p>
                O intervalo está fora do horário ou espaço do acordo habitual.
              </p>
            )}
            <h3>Impedimentos da consulta</h3>
            {currentPreview.conflicts.length ? (
              <ul>
                {currentPreview.conflicts.map((conflict, index) => (
                  <li key={`${conflict.code}:${index}`}>{conflict.message}</li>
                ))}
              </ul>
            ) : (
              <p>Nenhum impedimento encontrado nos fatos consultados.</p>
            )}
            <p role="status">
              {currentPreview.canPrepareException
                ? "Os fatos consultados permitem preparar uma futura proposta de exceção. Os dois aceites continuam pendentes."
                : "Esta consulta não permite preparar uma proposta de exceção."}
            </p>
            <h3>Condições financeiras na data consultada</h3>
            <p>
              {currentPreview.financialTermsState === "Known"
                ? "Conhecidas para essa data. Valores e versão financeira não são apresentados nesta consulta."
                : "Desconhecidas para essa data. A ausência de dados não significa valor zero nem aprovação de ausência."}
            </p>
            <h3>Dois aceites explícitos ainda necessários</h3>
            <dl className="detail-list">
              <div>
                <dt>Profissional</dt>
                <dd>
                  {currentPreview.approvals.professional.required &&
                  !currentPreview.approvals.professional.accepted
                    ? "Obrigatório · ainda não recebido"
                    : "Confira o estado do aceite"}
                </dd>
              </div>
              <div>
                <dt>Pessoa autorizada pela empresa</dt>
                <dd>
                  {currentPreview.approvals.company.required &&
                  !currentPreview.approvals.company.accepted
                    ? "Obrigatório · ainda não recebido"
                    : "Confira o estado do aceite"}
                </dd>
              </div>
            </dl>
            <p>
              Nenhuma reserva foi criada. A disponibilidade deverá ser
              revalidada no aceite final de uma futura proposta.
            </p>
          </section>
        ) : null}
      </section>
      <CompanyBookingExceptionProposals
        api={api}
        actorId={actorId}
        companyId={companyId}
        preview={currentPreview}
        customerId={customerId}
        customerName={selectedCustomer?.name ?? ""}
        onPendingChange={setWorkflowLocked}
        onPreviewMustRefresh={invalidate}
        onReservationCreated={onReservationCreated}
      />
    </>
  );
}

export default function CompanyAgreementExceptionPreview(props: Props) {
  return <Panel key={`${props.actorId}:${props.companyId}`} {...props} />;
}
