import { useEffect, useState, type FormEvent } from "react";
import type { Api } from "../api";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import { dateLabel, officeStamp } from "../time";
import { ErrorBox, Spinner } from "./UI";

type Customer = { id: string; name: string; active: boolean };
type Service = {
  id: string;
  name: string;
  active: boolean;
  durationMinutes: number;
  price: number;
  professionalOwnerId: string | null;
};
type Period = {
  spaceId: string;
  spaceName: string;
  startsAt: string;
  endsAt: string;
};
type Professional = { id: string; name: string; periods: Period[] };
type Options = {
  canCreate: boolean;
  subscriptionActive: boolean;
  professionals: Professional[];
};

const shortTime = (value: string) => value.slice(0, 5);
const minutes = (value: string) =>
  Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));

export default function CompanyBookingCreate({
  api,
  companyId,
  companyName,
  catalogMode,
  initialDate,
  zoneId,
  onCreated,
}: {
  api: Api;
  companyId: string;
  companyName: string;
  catalogMode: string;
  initialDate: string;
  zoneId: string;
  onCreated: (date: string) => void;
}) {
  const [date, setDate] = useState(initialDate);
  const [professionalId, setProfessionalId] = useState("");
  const [periodIndex, setPeriodIndex] = useState("");
  const [customerId, setCustomerId] = useState("");
  const [serviceId, setServiceId] = useState("");
  const [startTime, setStartTime] = useState("");
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [overlapConflict, setOverlapConflict] = useState(false);
  const [confirmSimultaneous, setConfirmSimultaneous] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => {
    setDate(initialDate);
    setProfessionalId("");
    setPeriodIndex("");
    setServiceId("");
    setStartTime("");
    setOverlapConflict(false);
    setConfirmSimultaneous(false);
  }, [initialDate]);

  const options = useQuery<Options>(
    `v2-company-booking-options:${companyId}:${date}`,
    (signal) =>
      api(`/api/v2/empresas/${companyId}/agendamentos/opcoes?date=${date}`, {
        signal,
      }),
  );
  const catalogs = useQuery<{
    customers: Customer[];
    services: Service[];
    allowCustomerOverlap: boolean;
  }>(`v2-company-booking-catalogs:${companyId}`, async (signal) => {
    const [customers, services, policy] = await Promise.all([
      api<Customer[]>(`/api/v2/empresas/${companyId}/clientes`, { signal }),
      api<Service[]>(`/api/v2/empresas/${companyId}/servicos`, { signal }),
      api<{ allowCustomerOverlap: boolean }>(
        `/api/v2/empresas/${companyId}/agenda/configuracao`,
        { signal },
      ),
    ]);
    return {
      customers,
      services,
      allowCustomerOverlap: policy.allowCustomerOverlap,
    };
  });
  const activeCustomers =
    catalogs.data?.customers.filter((item) => item.active) ?? [];
  const professional = options.data?.professionals.find(
    (item) => item.id === professionalId,
  );
  const period =
    periodIndex === "" ? undefined : professional?.periods[Number(periodIndex)];
  const activeServices =
    catalogs.data?.services.filter(
      (item) =>
        item.active &&
        !!professionalId &&
        (catalogMode === "PorProfissional"
          ? item.professionalOwnerId === professionalId
          : item.professionalOwnerId === null),
    ) ?? [];
  const service = activeServices.find((item) => item.id === serviceId);
  const fitsAgreement =
    !!period &&
    !!service &&
    !!startTime &&
    minutes(startTime) >= minutes(period.startsAt) &&
    minutes(startTime) + service.durationMinutes <= minutes(period.endsAt);
  const isFuture =
    !!startTime && `${date}T${startTime}` > officeStamp(zoneId).slice(0, 16);

  function clearConflict() {
    setOverlapConflict(false);
    setConfirmSimultaneous(false);
    setError("");
    setNotice("");
  }

  async function create(event: FormEvent) {
    event.preventDefault();
    if (
      busy ||
      unknown ||
      !options.data?.canCreate ||
      !professional ||
      !period ||
      !customerId ||
      !service ||
      !fitsAgreement ||
      !isFuture
    )
      return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        `/api/v2/empresas/${companyId}/agendamentos`,
        json("POST", {
          customerId,
          serviceId,
          professionalId,
          spaceId: period.spaceId,
          date,
          startTime,
          confirmSimultaneous,
        }),
      );
      setCustomerId("");
      setServiceId("");
      clearConflict();
      setNotice("Atendimento criado na agenda da empresa.");
      onCreated(date);
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      setOverlapConflict(
        cause instanceof ApiError && cause.code === "CLIENTE_OCUPADO",
      );
      setError(uncertain ? uncertainMessage : message(cause));
      if (uncertain) onCreated(date);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel access-panel">
      <h2>Novo atendimento · {companyName}</h2>
      <p>
        Escolha um horário dentro do período combinado com a empresa. O
        aplicativo verifica conflitos novamente antes de confirmar.
      </p>
      <label>
        Data do atendimento na empresa
        <input
          type="date"
          value={date}
          onChange={(event) => {
            if (!event.target.value) return;
            setDate(event.target.value);
            setProfessionalId("");
            setPeriodIndex("");
            setServiceId("");
            setStartTime("");
            clearConflict();
          }}
        />
      </label>
      {options.loading || catalogs.loading ? <Spinner /> : null}
      {options.error ? (
        <ErrorBox retry={options.reload}>{options.error}</ErrorBox>
      ) : null}
      {catalogs.error ? (
        <ErrorBox retry={catalogs.reload}>{catalogs.error}</ErrorBox>
      ) : null}
      {options.data && !options.data.subscriptionActive ? (
        <p role="status">
          A assinatura da empresa precisa estar ativa para novas marcações.
        </p>
      ) : null}
      {options.data?.subscriptionActive && !options.data.canCreate ? (
        <p role="status">
          Nenhum período contratado está disponível para você em{" "}
          {dateLabel(date)}.
        </p>
      ) : null}
      {options.data?.canCreate && catalogs.data ? (
        <form className="form-grid" onSubmit={(event) => void create(event)}>
          <label>
            Profissional
            <select
              required
              value={professionalId}
              onChange={(event) => {
                setProfessionalId(event.target.value);
                setPeriodIndex("");
                setServiceId("");
                setStartTime("");
                clearConflict();
              }}
            >
              <option value="">Escolha um profissional</option>
              {options.data.professionals.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </select>
          </label>
          <label>
            Cadeira ou sala e período acordado
            <select
              required
              value={periodIndex}
              disabled={!professional}
              onChange={(event) => {
                const next = event.target.value;
                setPeriodIndex(next);
                setStartTime(
                  next === ""
                    ? ""
                    : shortTime(
                        professional?.periods[Number(next)]?.startsAt ?? "",
                      ),
                );
                clearConflict();
              }}
            >
              <option value="">Escolha um período</option>
              {professional?.periods.map((item, index) => (
                <option key={`${item.spaceId}:${index}`} value={index}>
                  {item.spaceName} · {shortTime(item.startsAt)}–
                  {shortTime(item.endsAt)}
                </option>
              ))}
            </select>
          </label>
          <label>
            Cliente da empresa
            <select
              required
              value={customerId}
              onChange={(event) => {
                setCustomerId(event.target.value);
                clearConflict();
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
          <label>
            Serviço da empresa
            <select
              required
              value={serviceId}
              disabled={!professional}
              onChange={(event) => {
                setServiceId(event.target.value);
                clearConflict();
              }}
            >
              <option value="">Escolha um serviço</option>
              {activeServices.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </select>
          </label>
          {service ? (
            <p>
              {service.durationMinutes} minutos ·{" "}
              {new Intl.NumberFormat("pt-BR", {
                style: "currency",
                currency: "BRL",
              }).format(service.price)}
            </p>
          ) : null}
          <label>
            Hora de início na empresa
            <input
              type="time"
              required
              value={startTime}
              min={period ? shortTime(period.startsAt) : undefined}
              max={period ? shortTime(period.endsAt) : undefined}
              disabled={!period}
              onChange={(event) => {
                setStartTime(event.target.value);
                clearConflict();
              }}
            />
          </label>
          {period && service && startTime && !fitsAgreement ? (
            <p role="status">
              O serviço precisa começar e terminar dentro do período acordado.
            </p>
          ) : null}
          {period && startTime && !isFuture ? (
            <p role="status">Escolha uma data e hora futuras.</p>
          ) : null}
          {overlapConflict && catalogs.data?.allowCustomerOverlap ? (
            <label>
              <input
                type="checkbox"
                checked={confirmSimultaneous}
                onChange={(event) =>
                  setConfirmSimultaneous(event.target.checked)
                }
              />{" "}
              Confirmar atendimento simultâneo deste cliente, se a empresa
              permitir. Confirme com o cliente antes de tentar novamente.
            </label>
          ) : null}
          <button
            className="button primary"
            disabled={
              busy ||
              unknown ||
              !activeCustomers.length ||
              !activeServices.length ||
              !customerId ||
              !service ||
              !fitsAgreement ||
              !isFuture ||
              (overlapConflict &&
                (!catalogs.data.allowCustomerOverlap || !confirmSimultaneous))
            }
          >
            {busy ? "Salvando…" : "Criar atendimento na empresa"}
          </button>
        </form>
      ) : null}
      {catalogs.data &&
      options.data?.canCreate &&
      (!activeCustomers.length || (professional && !activeServices.length)) ? (
        <p>
          Cadastre um cliente e um serviço desse contexto na área Atuação v2
          antes de marcar.
        </p>
      ) : null}
      <ErrorBox>{error}</ErrorBox>
      {unknown ? (
        <div className="notice">
          <p>
            Confira o calendário atualizado antes de tentar criar novamente.
          </p>
          <button
            className="button"
            type="button"
            onClick={() => {
              onCreated(date);
              setUnknown(false);
              setError("");
            }}
          >
            Já conferi a agenda
          </button>
        </div>
      ) : null}
      {notice ? <p role="status">{notice}</p> : null}
      <p>
        Os e-mails ao cliente ainda não estão ativos neste recorte. Avise o
        cliente pelo canal habitual.
      </p>
    </div>
  );
}
