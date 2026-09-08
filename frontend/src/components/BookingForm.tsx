import BookingAssistant from "./BookingAssistant";
import { useState } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import type { Booking, Catalog, Hours } from "../types";
import { dateLabel, today } from "../time";
import { ErrorBox, Icon, Modal, Spinner } from "./UI";
export default function BookingForm({
  api,
  zone,
  date: initialDate,
  original,
  close,
  saved,
}: {
  api: Api;
  zone: string;
  date: string;
  original?: Booking;
  close: () => void;
  saved: (date: string) => void;
}) {
  const [step, setStep] = useState(original ? 2 : 1);
  const [customer, setCustomer] = useState(original?.clienteId || "");
  const [service, setService] = useState(original?.servicoId || "");
  const [provider, setProvider] = useState(original?.prestadorId || "");
  const [date, setDate] = useState(
    original && original.data >= today(zone)
      ? original.data
      : initialDate >= today(zone)
        ? initialDate
        : today(zone),
  );
  const [slot, setSlot] = useState("");
  const [refresh, setRefresh] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [assistantNotice, setAssistantNotice] = useState("");
  const [unknown, setUnknown] = useState(false);
  const catalogs = useQuery<{
    customers: Catalog[];
    services: Catalog[];
    providers: Catalog[];
  }>("booking-catalogs", async (signal) => {
    const [customers, services, providers] = await Promise.all([
      api<Catalog[]>("/api/clientes", { signal }),
      api<Catalog[]>("/api/servicos", { signal }),
      api<Catalog[]>("/api/prestadores?ativo=true", { signal }),
    ]);
    return { customers, services, providers };
  });
  const selectedService = catalogs.data?.services.find((x) => x.id === service);
  const selectedCustomer = catalogs.data?.customers.find(
    (x) => x.id === customer,
  );
  const selectedProvider = catalogs.data?.providers.find(
    (x) => x.id === provider,
  );
  const canChoose = Boolean(
    selectedService?.ativo &&
      selectedCustomer?.ativo &&
      (!selectedService.requerPrestador || selectedProvider),
  );
  const hours = useQuery<Hours>(
    `slots:${service}:${provider}:${date}:${canChoose}:${refresh}`,
    (signal) =>
      canChoose && date
        ? api(
            `/api/servicos/${service}/horarios-disponiveis?data=${date}${selectedService?.requerPrestador ? `&prestadorId=${provider}` : ""}${original ? `&reagendamentoDe=${original.id}` : ""}`,
            { signal },
          )
        : Promise.resolve({ fusoHorario: zone, horarios: [] }),
  );
  function next() {
    setError("");
    if (step === 1 && canChoose) setStep(2);
    else if (step === 2 && slot) setStep(3);
  }
  async function submit() {
    if (!slot || !canChoose || unknown) return;
    setBusy(true);
    setError("");
    const body = {
      data: date,
      horaInicio: slot,
      prestadorId: selectedService?.requerPrestador ? provider : null,
    };
    try {
      await api(
        original
          ? `/api/agendamentos/${original.id}/reagendar`
          : "/api/agendamentos",
        json(
          original ? "PUT" : "POST",
          original
            ? body
            : { ...body, clienteId: customer, servicoId: service },
        ),
      );
      saved(date);
    } catch (e) {
      if (
        e instanceof ApiError &&
        e.status === 409 &&
        ["HORARIO_INDISPONIVEL", "CONCORRENCIA_REPETIR"].includes(e.code)
      ) {
        setSlot("");
        setStep(2);
        setRefresh((x) => x + 1);
        setError(
          "Esse horário não está mais disponível. Atualizamos a lista para você escolher outro.",
        );
      } else {
        const uncertain = e instanceof ApiError && e.uncertain;
        setUnknown(uncertain);
        setError(uncertain ? uncertainMessage : message(e));
      }
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal
      title={original ? "Reagendar atendimento" : "Novo agendamento"}
      subtitle={
        original
          ? "Cliente e serviço são preservados. A troca só ocorre quando o novo horário é confirmado."
          : "Escolha o atendimento, encontre um horário e confirme."
      }
      close={close}
      busy={busy}
      wide
    >
      <div className="booking-layout">
        <ol className="steps">
          {["Atendimento", "Data e horário", "Confirmação"].map(
            (label, index) => (
              <li
                key={label}
                className={
                  step === index + 1
                    ? "current"
                    : step > index + 1
                      ? "done"
                      : ""
                }
              >
                <span>
                  {step > index + 1 ? (
                    <Icon name="check" size={16} />
                  ) : (
                    `0${index + 1}`
                  )}
                </span>
                <div>
                  {label}
                  <small>
                    {
                      [
                        "Cliente, serviço e profissional",
                        "Disponibilidade em tempo real",
                        "Revise antes de salvar",
                      ][index]
                    }
                  </small>
                </div>
              </li>
            ),
          )}
        </ol>
        <div className="booking-fields">
          {!original && step === 1 ? (
            <BookingAssistant
              api={api}
              apply={(draft) => {
                setCustomer(draft.clienteId || "");
                setService(draft.servicoId || "");
                setProvider(draft.prestadorId || "");
                if (draft.data) setDate(draft.data);
                setSlot("");
                setAssistantNotice(
                  "Sugestão aplicada. Confira cliente, serviço e profissional antes de escolher o horário.",
                );
              }}
            />
          ) : null}
          {assistantNotice ? (
            <p className="notice" role="status">
              {assistantNotice}
            </p>
          ) : null}
          <ErrorBox>{error}</ErrorBox>
          {catalogs.loading ? (
            <Spinner />
          ) : catalogs.error ? (
            <ErrorBox retry={catalogs.reload}>{catalogs.error}</ErrorBox>
          ) : (
            <>
              {step === 1 ? (
                <div className="form-grid">
                  <label>
                    Cliente
                    <select
                      required
                      value={customer}
                      disabled={Boolean(original)}
                      onChange={(e) => {
                        setCustomer(e.target.value);
                        setSlot("");
                      }}
                    >
                      <option value="">Selecione o cliente</option>
                      {catalogs.data?.customers
                        .filter((x) => x.ativo || x.id === original?.clienteId)
                        .map((x) => (
                          <option key={x.id} value={x.id}>
                            {x.nome}
                            {!x.ativo ? " (inativo)" : ""}
                          </option>
                        ))}
                    </select>
                  </label>
                  <label>
                    Serviço
                    <select
                      required
                      value={service}
                      disabled={Boolean(original)}
                      onChange={(e) => {
                        setService(e.target.value);
                        setProvider("");
                        setSlot("");
                      }}
                    >
                      <option value="">Selecione o serviço</option>
                      {catalogs.data?.services
                        .filter((x) => x.ativo || x.id === original?.servicoId)
                        .map((x) => (
                          <option key={x.id} value={x.id}>
                            {x.nome} · {x.duracaoMinutos} min
                            {!x.ativo ? " (inativo)" : ""}
                          </option>
                        ))}
                    </select>
                  </label>
                  {selectedService?.requerPrestador ? (
                    <label>
                      Prestador
                      <select
                        required
                        value={provider}
                        onChange={(e) => {
                          setProvider(e.target.value);
                          setSlot("");
                        }}
                      >
                        <option value="">Selecione o prestador</option>
                        {catalogs.data?.providers.map((x) => (
                          <option key={x.id} value={x.id}>
                            {x.nome}
                          </option>
                        ))}
                      </select>
                    </label>
                  ) : selectedService ? (
                    <p className="hint">
                      Este serviço utiliza a agenda sem prestador.
                    </p>
                  ) : null}
                  {(selectedService && !selectedService.ativo) ||
                  (selectedCustomer && !selectedCustomer.ativo) ? (
                    <ErrorBox>
                      Cliente e serviço precisam estar ativos para agendar.
                    </ErrorBox>
                  ) : null}
                  {!catalogs.data?.customers.some((x) => x.ativo) ||
                  !catalogs.data?.services.some((x) => x.ativo) ? (
                    <p className="hint">
                      Cadastre um cliente e um serviço ativo antes de agendar.
                    </p>
                  ) : null}
                </div>
              ) : null}
              {step === 2 ? (
                <div className="form-grid">
                  <div className="selection-summary">
                    <strong>
                      {selectedCustomer?.nome || original?.clienteNome}
                    </strong>
                    <span>
                      {selectedService?.nome || original?.servicoNome} ·{" "}
                      {selectedService?.duracaoMinutos} min
                    </span>
                  </div>
                  {original && selectedService?.requerPrestador ? (
                    <label>
                      Prestador
                      <select
                        value={provider}
                        onChange={(e) => {
                          setProvider(e.target.value);
                          setSlot("");
                        }}
                      >
                        <option value="">Selecione o prestador</option>
                        {catalogs.data?.providers.map((x) => (
                          <option key={x.id} value={x.id}>
                            {x.nome}
                          </option>
                        ))}
                      </select>
                    </label>
                  ) : null}
                  <label>
                    Data do atendimento
                    <input
                      type="date"
                      min={today(zone)}
                      value={date}
                      onChange={(e) => {
                        setDate(e.target.value);
                        setSlot("");
                      }}
                    />
                  </label>
                  <div>
                    <div className="slot-heading">
                      <h3>Horários disponíveis</h3>
                      <button
                        type="button"
                        className="text-button"
                        onClick={() => {
                          setSlot("");
                          setRefresh((x) => x + 1);
                        }}
                      >
                        Atualizar
                      </button>
                    </div>
                    <p className="hint">Horário da unidade · {zone}</p>
                    {!canChoose ? (
                      <ErrorBox>
                        Selecione cliente, serviço e prestador ativos para
                        consultar horários.
                      </ErrorBox>
                    ) : hours.loading ? (
                      <Spinner label="Buscando horários…" />
                    ) : hours.error ? (
                      <ErrorBox retry={hours.reload}>{hours.error}</ErrorBox>
                    ) : hours.data?.horarios.length ? (
                      <div
                        className="slots"
                        role="group"
                        aria-label="Horários disponíveis"
                      >
                        {hours.data.horarios.map((x) => (
                          <button
                            type="button"
                            key={x.horaInicio}
                            className={
                              slot === x.horaInicio ? "slot selected" : "slot"
                            }
                            aria-pressed={slot === x.horaInicio}
                            onClick={() => {
                              setSlot(x.horaInicio);
                              setError("");
                            }}
                          >
                            {x.horaInicio}
                            <small>até {x.horaFim}</small>
                          </button>
                        ))}
                      </div>
                    ) : (
                      <div className="slot-empty">
                        Nenhum horário disponível neste dia. Escolha outra data
                        ou confira a disponibilidade do serviço.
                      </div>
                    )}
                  </div>
                </div>
              ) : null}
              {step === 3 ? (
                <div className="confirmation">
                  <span className="confirm-symbol">
                    <Icon name="calendar" size={30} />
                  </span>
                  <h3>Está tudo certo?</h3>
                  <p>Confira os detalhes do atendimento.</p>
                  <dl>
                    <div>
                      <dt>Cliente</dt>
                      <dd>{selectedCustomer?.nome}</dd>
                    </div>
                    <div>
                      <dt>Serviço</dt>
                      <dd>{selectedService?.nome}</dd>
                    </div>
                    <div>
                      <dt>Prestador</dt>
                      <dd>
                        {selectedService?.requerPrestador
                          ? selectedProvider?.nome
                          : "Sem prestador"}
                      </dd>
                    </div>
                    <div>
                      <dt>Quando</dt>
                      <dd>
                        {dateLabel(date)}
                        <strong>
                          {slot} · {selectedService?.duracaoMinutos} minutos
                        </strong>
                      </dd>
                    </div>
                  </dl>
                  <p className="hint">O horário será confirmado ao salvar.</p>
                </div>
              ) : null}
            </>
          )}
        </div>
      </div>
      <footer className="modal-footer">
        <button
          type="button"
          className="button secondary"
          disabled={busy}
          onClick={() => {
            if (unknown || step === 1 || (original && step === 2)) close();
            else setStep((x) => x - 1);
          }}
        >
          {unknown
            ? "Conferir agenda"
            : step === 1 || (original && step === 2)
              ? "Voltar para agenda"
              : "Voltar"}
        </button>
        {step < 3 ? (
          <button
            type="button"
            className="button primary"
            onClick={next}
            disabled={
              catalogs.loading ||
              !canChoose ||
              (step === 2 && (!slot || hours.loading))
            }
          >
            Continuar
            <Icon name="arrow" size={16} />
          </button>
        ) : (
          <button
            type="button"
            className="button primary"
            disabled={busy || unknown}
            onClick={() => void submit()}
          >
            {busy
              ? "Confirmando…"
              : original
                ? "Confirmar reagendamento"
                : "Confirmar agendamento"}
          </button>
        )}
      </footer>
    </Modal>
  );
}
