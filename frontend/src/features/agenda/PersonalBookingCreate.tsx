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
import { dateLabel, moveDay } from "../../shared/time";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { professionalMode } from "../../shared/mode";

type Customer = { id: string; name: string; active: boolean };
type Service = {
  id: string;
  name: string;
  active: boolean;
  durationMinutes: number;
  price: number;
};
type Occurrence = { date: string; startTime: string; included: boolean };
type SeriesPreview = {
  canCreate: boolean;
  occurrences: {
    index: number;
    date: string;
    startTime: string;
    canCreate: boolean;
    issue: string | null;
  }[];
};
const weekdayNames = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

export default function PersonalBookingCreate({
  api,
  initialDate,
  initialTime,
  initialCustomerId,
  embedded = false,
  onCreated,
  onDone,
}: {
  api: Api;
  initialDate: string;
  initialTime?: string;
  initialCustomerId?: string;
  embedded?: boolean;
  onCreated: (date: string) => void;
  onDone?: () => void;
}) {
  const catalogs = useQuery<{ customers: Customer[]; services: Service[] }>(
    "v2-personal-booking-catalogs",
    async (signal) => {
      const [customers, services] = await Promise.all([
        api<Customer[]>("/api/v2/particular/clientes", { signal }),
        api<Service[]>("/api/v2/particular/servicos", { signal }),
      ]);
      return { customers, services };
    },
  );
  const [customerId, setCustomerId] = useState(initialCustomerId ?? "");
  const [serviceId, setServiceId] = useState("");
  const [date, setDate] = useState(initialDate);
  const [startTime, setStartTime] = useState(initialTime ?? "09:00");
  const [repeat, setRepeat] = useState(false);
  const [frequency, setFrequency] = useState<RecurrenceFrequency>("weekly");
  const [countInput, setCountInput] = useState("4");
  const count = parseRecurrenceCount(countInput);
  const [weekdays, setWeekdays] = useState<number[]>([]);
  const [missingMonthDay, setMissingMonthDay] =
    useState<MissingMonthDay>("last");
  const [occurrences, setOccurrences] = useState<Occurrence[]>([]);
  const [preview, setPreview] = useState<
    (SeriesPreview & { signature: string }) | null
  >(null);
  const [confirmReduced, setConfirmReduced] = useState(false);
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => setDate(initialDate), [initialDate]);
  useEffect(() => {
    if (initialTime) setStartTime(initialTime);
  }, [initialTime]);
  useEffect(() => {
    setOccurrences([]);
    setPreview(null);
    setConfirmReduced(false);
  }, [date, startTime, frequency, countInput, weekdays, missingMonthDay]);
  useEffect(() => setPreview(null), [customerId, serviceId, occurrences]);
  const activeCustomers =
    catalogs.data?.customers.filter((item) => item.active) ?? [];
  const activeServices =
    catalogs.data?.services.filter((item) => item.active) ?? [];
  const selectedService = activeServices.find((item) => item.id === serviceId);
  const selectedOccurrences = occurrences.filter((item) => item.included);
  const lastSelectedDate = selectedOccurrences
    .map((item) => item.date)
    .filter((item) => /^\d{4}-\d{2}-\d{2}$/.test(item))
    .sort()
    .at(-1);
  const seriesSignature = JSON.stringify({
    customerId,
    serviceId,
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

  function buildSeries() {
    const dates = recurrenceDates(
      date,
      count,
      frequency,
      weekdays,
      missingMonthDay,
    );
    setOccurrences(
      dates.map((item) => ({ date: item, startTime, included: true })),
    );
    setPreview(null);
    setConfirmReduced(false);
  }

  function updateOccurrence(index: number, update: Partial<Occurrence>) {
    setOccurrences((items) =>
      items.map((item, current) =>
        current === index ? { ...item, ...update } : item,
      ),
    );
    setConfirmReduced(false);
  }

  async function checkSeries() {
    if (busy || !customerId || !serviceId || !selectedOccurrences.length)
      return;
    setBusy(true);
    setError("");
    setNotice("");
    const signature = seriesSignature;
    try {
      const result = await api<SeriesPreview>(
        "/api/v2/particular/agendamentos/serie/previa",
        json("POST", {
          customerId,
          serviceId,
          occurrences: selectedOccurrences.map(({ date, startTime }) => ({
            date,
            startTime,
          })),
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
      !customerId ||
      !serviceId ||
      !date ||
      !startTime ||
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
          "/api/v2/particular/agendamentos/serie",
          json("POST", {
            customerId,
            serviceId,
            occurrences: selectedOccurrences.map(({ date, startTime }) => ({
              date,
              startTime,
            })),
          }),
        );
        setNotice(
          `${selectedOccurrences.length} atendimentos criados na sua agenda particular.`,
        );
        setOccurrences([]);
        setPreview(null);
      } else {
        await api(
          "/api/v2/particular/agendamentos",
          json("POST", { customerId, serviceId, date, startTime }),
        );
        setNotice(
          professionalMode
            ? "Atendimento criado."
            : "Atendimento criado na sua agenda particular.",
        );
      }
      setCustomerId("");
      setServiceId("");
      onCreated(date);
      onDone?.();
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      if (repeat && cause instanceof ApiError && cause.status === 409)
        setPreview(null);
      setError(uncertain ? uncertainMessage : message(cause));
      if (uncertain) onCreated(date);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className={embedded ? "modal-body" : "panel access-panel"}>
      {embedded ? null : (
        <>
          <h2>
            {professionalMode
              ? "Novo atendimento"
              : "Novo atendimento particular"}
          </h2>
          <p>
            {professionalMode
              ? "Escolha o cliente, o serviço e o horário."
              : "Escolha um cliente e um serviço da sua atuação particular. O aplicativo confere horário, vínculos com empresas e limite do plano antes de salvar."}
          </p>
        </>
      )}
      {catalogs.loading ? <Spinner /> : null}
      {catalogs.error ? (
        <ErrorBox retry={catalogs.reload}>{catalogs.error}</ErrorBox>
      ) : null}
      {!catalogs.loading && !catalogs.error ? (
        <form className="form-grid" onSubmit={(event) => void create(event)}>
          <label>
            Cliente
            <select
              required
              value={customerId}
              onChange={(event) => setCustomerId(event.target.value)}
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
            Serviço
            <select
              required
              value={serviceId}
              onChange={(event) => setServiceId(event.target.value)}
            >
              <option value="">Escolha um serviço</option>
              {activeServices.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </select>
          </label>
          {selectedService ? (
            <p>
              {selectedService.durationMinutes} minutos ·{" "}
              {new Intl.NumberFormat("pt-BR", {
                style: "currency",
                currency: "BRL",
              }).format(selectedService.price)}
            </p>
          ) : null}
          <label>
            Data do atendimento
            <input
              type="date"
              required
              value={date}
              onChange={(event) => setDate(event.target.value)}
            />
          </label>
          <label>
            Hora de início
            <input
              type="time"
              required
              value={startTime}
              onChange={(event) => setStartTime(event.target.value)}
            />
          </label>
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={repeat}
              onChange={(event) => {
                setRepeat(event.target.checked);
                setPreview(null);
              }}
            />{" "}
            Repetir este atendimento
          </label>
          {repeat ? (
            <div className="series-builder">
              <p>
                Escolha a frequência e a quantidade. Você poderá revisar cada
                data, trocar um horário ou retirar uma ocorrência antes de
                salvar.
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
                            ? "Disponível na conferência"
                            : previewRows[index]?.issue}
                        </span>
                      ) : null}
                    </div>
                  ))}
                  <button
                    className="button"
                    type="button"
                    onClick={() =>
                      setOccurrences((current) => [
                        ...current,
                        {
                          date: moveDay(current[current.length - 1].date, 7),
                          startTime,
                          included: true,
                        },
                      ])
                    }
                    disabled={busy || occurrences.length >= 120}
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
                      {count}
                      atendimentos.
                    </label>
                  ) : null}
                </div>
              ) : null}
            </div>
          ) : null}
          <button
            className="button primary"
            disabled={
              busy ||
              unknown ||
              !activeCustomers.length ||
              !activeServices.length ||
              (repeat &&
                (!validPreview?.canCreate ||
                  !selectedOccurrences.length ||
                  (selectedOccurrences.length < count && !confirmReduced)))
            }
          >
            {busy
              ? "Salvando…"
              : repeat
                ? `Confirmar ${selectedOccurrences.length} atendimentos`
                : "Criar atendimento"}
          </button>
        </form>
      ) : null}
      {catalogs.data && (!activeCustomers.length || !activeServices.length) ? (
        <p>
          {professionalMode
            ? "Cadastre um cliente e um serviço em Clientes e serviços para começar."
            : "Cadastre um cliente e um serviço particular na área Atuação para começar."}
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
        {professionalMode
          ? "O app ainda não envia mensagens. Avise o cliente pelo WhatsApp ou envie o link do atendimento."
          : "Os e-mails ao cliente ainda não estão ativos neste recorte. Avise o cliente pelo seu canal habitual."}
      </p>
    </div>
  );
}
