import { useEffect, useState, type FormEvent } from "react";
import type { Api } from "../api";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import { ErrorBox, Spinner } from "./UI";

type Customer = { id: string; name: string; active: boolean };
type Service = {
  id: string;
  name: string;
  active: boolean;
  durationMinutes: number;
  price: number;
};

export default function PersonalBookingCreate({
  api,
  initialDate,
  onCreated,
}: {
  api: Api;
  initialDate: string;
  onCreated: (date: string) => void;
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
  const [customerId, setCustomerId] = useState("");
  const [serviceId, setServiceId] = useState("");
  const [date, setDate] = useState(initialDate);
  const [startTime, setStartTime] = useState("09:00");
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => setDate(initialDate), [initialDate]);
  const activeCustomers =
    catalogs.data?.customers.filter((item) => item.active) ?? [];
  const activeServices =
    catalogs.data?.services.filter((item) => item.active) ?? [];
  const selectedService = activeServices.find((item) => item.id === serviceId);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (busy || unknown || !customerId || !serviceId || !date || !startTime)
      return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        "/api/v2/particular/agendamentos",
        json("POST", { customerId, serviceId, date, startTime }),
      );
      setNotice("Atendimento criado na sua agenda particular.");
      setCustomerId("");
      setServiceId("");
      onCreated(date);
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(cause));
      if (uncertain) onCreated(date);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel access-panel">
      <h2>Novo atendimento particular</h2>
      <p>
        Escolha um cliente e um serviço da sua atuação particular. O aplicativo
        confere horário, vínculos com empresas e limite do plano antes de
        salvar.
      </p>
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
          <button
            className="button primary"
            disabled={
              busy ||
              unknown ||
              !activeCustomers.length ||
              !activeServices.length
            }
          >
            {busy ? "Salvando…" : "Criar atendimento"}
          </button>
        </form>
      ) : null}
      {catalogs.data && (!activeCustomers.length || !activeServices.length) ? (
        <p>
          Cadastre um cliente e um serviço particular na área Atuação v2 para
          começar.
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
        cliente pelo seu canal habitual.
      </p>
    </div>
  );
}
