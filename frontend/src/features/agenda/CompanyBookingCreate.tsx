import { useEffect, useState, type FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import {
  isValidRecurrenceCount,
  parseRecurrenceCount,
  recurrenceDates,
  type MissingMonthDay,
  type RecurrenceFrequency,
} from "./recurrence";
import { dateLabel, moveDay, officeStamp } from "../../shared/time";
import { ErrorBox, Spinner } from "../../shared/components/UI";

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
  pilotActive: boolean;
  operationEnabled: boolean;
  professionals: Professional[];
};
type SeriesOccurrence = {
  date: string;
  startTime: string;
  included: boolean;
  confirmSimultaneous: boolean;
};
type CompanySeriesPreview = {
  canCreate: boolean;
  occurrences: {
    index: number;
    date: string;
    startTime: string;
    canCreate: boolean;
    issueCode: string | null;
    issue: string | null;
    customerOverlapApproved: boolean;
  }[];
};
const weekdayNames = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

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
  const [repeat, setRepeat] = useState(false);
  const [frequency, setFrequency] = useState<RecurrenceFrequency>("weekly");
  const [countInput, setCountInput] = useState("4");
  const count = parseRecurrenceCount(countInput);
  const [weekdays, setWeekdays] = useState<number[]>([]);
  const [missingMonthDay, setMissingMonthDay] =
    useState<MissingMonthDay>("last");
  const [occurrences, setOccurrences] = useState<SeriesOccurrence[]>([]);
  const [preview, setPreview] = useState<
    (CompanySeriesPreview & { signature: string }) | null
  >(null);
  const [confirmReduced, setConfirmReduced] = useState(false);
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
    setOccurrences([]);
    setPreview(null);
    setConfirmReduced(false);
  }, [initialDate]);
  useEffect(() => {
    setOccurrences([]);
    setPreview(null);
    setConfirmReduced(false);
  }, [date, startTime, frequency, countInput, weekdays, missingMonthDay]);
  useEffect(
    () => setPreview(null),
    [customerId, serviceId, professionalId, periodIndex, occurrences],
  );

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
  const selectedOccurrences = occurrences.filter((item) => item.included);
  const lastSelectedDate = selectedOccurrences
    .map((item) => item.date)
    .filter((item) => /^\d{4}-\d{2}-\d{2}$/.test(item))
    .sort()
    .at(-1);
  const seriesSignature = JSON.stringify({
    companyId,
    customerId,
    serviceId,
    professionalId,
    spaceId: period?.spaceId,
    selectedOccurrences,
    date,
    startTime,
    frequency,
    countInput,
    weekdays,
    missingMonthDay,
  });
  const validPreview = preview?.signature === seriesSignature ? preview : null;
  const previewRows = occurrences.map((item, index) =>
    item.included
      ? validPreview?.occurrences[
          occurrences.slice(0, index + 1).filter((row) => row.included).length -
            1
        ]
      : undefined,
  );

  function clearConflict() {
    setOverlapConflict(false);
    setConfirmSimultaneous(false);
    setError("");
    setNotice("");
  }

  function buildSeries() {
    const dates = recurrenceDates(
      date,
      count,
      frequency,
      weekdays,
      missingMonthDay,
    );
    setOccurrences(
      dates.map((item) => ({
        date: item,
        startTime,
        included: true,
        confirmSimultaneous: false,
      })),
    );
    setPreview(null);
    setConfirmReduced(false);
  }

  function updateOccurrence(index: number, update: Partial<SeriesOccurrence>) {
    setOccurrences((items) =>
      items.map((item, current) =>
        current === index
          ? {
              ...item,
              ...update,
              confirmSimultaneous:
                update.date !== undefined || update.startTime !== undefined
                  ? false
                  : (update.confirmSimultaneous ?? item.confirmSimultaneous),
            }
          : item,
      ),
    );
    setConfirmReduced(false);
  }

  async function checkSeries() {
    if (
      busy ||
      unknown ||
      !customerId ||
      !serviceId ||
      !professionalId ||
      !period ||
      !selectedOccurrences.length
    )
      return;
    setBusy(true);
    setError("");
    setNotice("");
    const signature = seriesSignature;
    try {
      const result = await api<CompanySeriesPreview>(
        `/api/v2/empresas/${companyId}/agendamentos/serie/previa`,
        json("POST", {
          customerId,
          serviceId,
          professionalId,
          spaceId: period.spaceId,
          occurrences: selectedOccurrences.map(
            ({ date, startTime, confirmSimultaneous }) => ({
              date,
              startTime,
              confirmSimultaneous,
            }),
          ),
        }),
      );
      setPreview({ ...result, signature });
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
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
      !isFuture ||
      (repeat &&
        (!validPreview?.canCreate ||
          !selectedOccurrences.length ||
          (selectedOccurrences.length < count && !confirmReduced)))
    )
      return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      if (repeat) {
        await api(
          `/api/v2/empresas/${companyId}/agendamentos/serie`,
          json("POST", {
            customerId,
            serviceId,
            professionalId,
            spaceId: period.spaceId,
            occurrences: selectedOccurrences.map(
              ({ date, startTime, confirmSimultaneous }) => ({
                date,
                startTime,
                confirmSimultaneous,
              }),
            ),
          }),
        );
        setNotice(
          `${selectedOccurrences.length} atendimentos criados na empresa.`,
        );
        setOccurrences([]);
        setPreview(null);
      } else {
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
        setNotice("Atendimento criado na agenda da empresa.");
      }
      setCustomerId("");
      setServiceId("");
      setOverlapConflict(false);
      setConfirmSimultaneous(false);
      onCreated(date);
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      setOverlapConflict(
        cause instanceof ApiError && cause.code === "CLIENTE_OCUPADO",
      );
      if (repeat && cause instanceof ApiError && cause.status === 409)
        setPreview(null);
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
      {options.data && !options.data.operationEnabled ? (
        <p role="status">
          A empresa precisa de assinatura ou piloto interno ativo para novas
          marcações.
        </p>
      ) : null}
      {options.data?.operationEnabled && !options.data.canCreate ? (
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
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={repeat}
              onChange={(event) => {
                setRepeat(event.target.checked);
                setPreview(null);
              }}
            />{" "}
            Repetir este atendimento na empresa
          </label>
          {repeat ? (
            <div className="series-builder">
              <p>
                Monte a sequência, confira cada data e resolva conflitos antes
                de salvar. A cadeira e o profissional precisam estar disponíveis
                em todas as ocorrências escolhidas.
              </p>
              <label>
                Frequência
                <select
                  value={frequency}
                  onChange={(event) =>
                    setFrequency(event.target.value as RecurrenceFrequency)
                  }
                >
                  <option value="weekly">Toda semana, no mesmo dia</option>
                  <option value="weekdays">Vários dias por semana</option>
                  <option value="twoWeeks">
                    A cada duas semanas, no mesmo dia
                  </option>
                  <option value="fifteenDays">A cada 15 dias corridos</option>
                  <option value="monthly">Uma vez por mês</option>
                </select>
              </label>
              {frequency === "weekdays" ? (
                <fieldset>
                  <legend>Dias da semana</legend>
                  {weekdayNames.map((name, day) => (
                    <label key={day}>
                      <input
                        type="checkbox"
                        checked={weekdays.includes(day)}
                        onChange={(event) =>
                          setWeekdays((current) =>
                            event.target.checked
                              ? [...current, day]
                              : current.filter((item) => item !== day),
                          )
                        }
                      />{" "}
                      {name}
                    </label>
                  ))}
                </fieldset>
              ) : null}
              {frequency === "fifteenDays" ? (
                <p>Quinze dias corridos podem mudar o dia da semana.</p>
              ) : null}
              {frequency === "monthly" ? (
                <label>
                  Se o dia não existir no mês
                  <select
                    value={missingMonthDay}
                    onChange={(event) =>
                      setMissingMonthDay(event.target.value as MissingMonthDay)
                    }
                  >
                    <option value="last">Usar o último dia do mês</option>
                    <option value="skip">Pular esse mês</option>
                  </select>
                </label>
              ) : null}
              <label>
                Quantidade de atendimentos
                <input
                  type="number"
                  min={2}
                  max={120}
                  step={1}
                  value={countInput}
                  onChange={(event) => setCountInput(event.target.value)}
                />
              </label>
              <button
                className="button"
                type="button"
                disabled={
                  busy ||
                  !period ||
                  !startTime ||
                  !isValidRecurrenceCount(count) ||
                  (frequency === "weekdays" && !weekdays.length)
                }
                onClick={buildSeries}
              >
                Montar datas
              </button>
              {occurrences.length ? (
                <div className="series-preview">
                  <h3>Datas para revisão</h3>
                  <p>
                    {selectedOccurrences.length} selecionadas
                    {lastSelectedDate
                      ? `; término em ${dateLabel(lastSelectedDate)}`
                      : ""}
                    . Nenhuma data será trocada automaticamente.
                  </p>
                  {occurrences.map((item, index) => (
                    <div className="series-preview-row" key={index}>
                      <label>
                        <input
                          type="checkbox"
                          checked={item.included}
                          onChange={(event) =>
                            updateOccurrence(index, {
                              included: event.target.checked,
                            })
                          }
                        />{" "}
                        Incluir ocorrência {index + 1}
                      </label>
                      <label>
                        Data
                        <input
                          type="date"
                          value={item.date}
                          disabled={!item.included}
                          onChange={(event) =>
                            updateOccurrence(index, {
                              date: event.target.value,
                            })
                          }
                        />
                      </label>
                      <label>
                        Horário
                        <input
                          type="time"
                          value={item.startTime}
                          disabled={!item.included}
                          onChange={(event) =>
                            updateOccurrence(index, {
                              startTime: event.target.value,
                            })
                          }
                        />
                      </label>
                      {item.included && previewRows[index] ? (
                        <span role="status">
                          {previewRows[index]?.canCreate
                            ? previewRows[index]?.customerOverlapApproved
                              ? "Disponível com exceção confirmada para o cliente"
                              : "Disponível na conferência"
                            : previewRows[index]?.issue}
                        </span>
                      ) : null}
                      {item.included &&
                      (previewRows[index]?.issueCode === "CLIENTE_OCUPADO" ||
                        item.confirmSimultaneous) &&
                      catalogs.data?.allowCustomerOverlap ? (
                        <label>
                          <input
                            type="checkbox"
                            checked={item.confirmSimultaneous}
                            onChange={(event) =>
                              updateOccurrence(index, {
                                confirmSimultaneous: event.target.checked,
                              })
                            }
                          />{" "}
                          Confirmei com o cliente a simultaneidade nesta data
                        </label>
                      ) : null}
                    </div>
                  ))}
                  <button
                    className="button"
                    type="button"
                    disabled={busy || occurrences.length >= 120}
                    onClick={() =>
                      setOccurrences((current) => [
                        ...current,
                        {
                          date: moveDay(current[current.length - 1].date, 7),
                          startTime,
                          included: true,
                          confirmSimultaneous: false,
                        },
                      ])
                    }
                  >
                    Adicionar outra data para completar
                  </button>
                  <button
                    className="button"
                    type="button"
                    disabled={
                      busy ||
                      !customerId ||
                      !serviceId ||
                      !professionalId ||
                      !period ||
                      !selectedOccurrences.length
                    }
                    onClick={() => void checkSeries()}
                  >
                    {busy ? "Conferindo…" : "Conferir todas as datas"}
                  </button>
                  {validPreview && !validPreview.canCreate ? (
                    <p role="status">
                      Ajuste ou retire as datas com problema e confira
                      novamente.
                    </p>
                  ) : null}
                  {validPreview?.canCreate ? (
                    <p role="status">
                      Todas as datas escolhidas passaram na conferência. O
                      aplicativo verificará novamente ao salvar.
                    </p>
                  ) : null}
                  {selectedOccurrences.length < count ? (
                    <label>
                      <input
                        type="checkbox"
                        checked={confirmReduced}
                        onChange={(event) =>
                          setConfirmReduced(event.target.checked)
                        }
                      />{" "}
                      Confirmo criar {selectedOccurrences.length} em vez de{" "}
                      {count} atendimentos.
                    </label>
                  ) : null}
                </div>
              ) : null}
            </div>
          ) : null}
          {!repeat && overlapConflict && catalogs.data?.allowCustomerOverlap ? (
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
              (repeat
                ? !validPreview?.canCreate ||
                  !selectedOccurrences.length ||
                  (selectedOccurrences.length < count && !confirmReduced)
                : overlapConflict &&
                  (!catalogs.data?.allowCustomerOverlap ||
                    !confirmSimultaneous))
            }
          >
            {busy
              ? "Salvando…"
              : repeat
                ? `Confirmar ${selectedOccurrences.length} atendimentos`
                : "Criar atendimento na empresa"}
          </button>
        </form>
      ) : null}
      {catalogs.data &&
      options.data?.canCreate &&
      (!activeCustomers.length || (professional && !activeServices.length)) ? (
        <p>
          Cadastre um cliente e um serviço desse contexto na área Atuação antes
          de marcar.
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
