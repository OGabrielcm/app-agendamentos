import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { ErrorBox, Icon, Modal, Spinner } from "../../shared/components/UI";

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Service = {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
  active: boolean;
};

const customersPath = "/api/v2/particular/clientes";
const servicesPath = "/api/v2/particular/servicos";
const durations = [15, 30, 45, 60, 90, 120];

export const digits = (value: string) => value.replace(/\D/g, "");
export function formatPhone(value: string) {
  const d = digits(value).slice(0, 11);
  if (d.length <= 2) return d ? `(${d}` : "";
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`;
  if (d.length <= 10)
    return `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
  return `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
}
const money = (value: number) =>
  value.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
const durationLabel = (minutes: number) => {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (!hours) return `${minutes} min`;
  return rest ? `${hours}h ${rest}min` : `${hours}h`;
};
const initials = (name: string) => {
  const parts = name.trim().split(/\s+/);
  return (
    (parts[0]?.[0] ?? "") + (parts.length > 1 ? (parts.at(-1)?.[0] ?? "") : "")
  ).toUpperCase();
};
const errorText = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

export default function ProfessionalClientsPage({ api }: { api: Api }) {
  const customers = useQuery<Customer[]>("pro-customers", (signal) =>
    api(customersPath, { signal }),
  );
  const services = useQuery<Service[]>("pro-services", (signal) =>
    api(servicesPath, { signal }),
  );
  const [tab, setTab] = useState<"clientes" | "servicos">("clientes");
  const [search, setSearch] = useState("");
  const [customerForm, setCustomerForm] = useState<Customer | "new" | null>(
    null,
  );
  const [serviceForm, setServiceForm] = useState<Service | "new" | null>(null);
  const [notice, setNotice] = useState("");
  const [toggleError, setToggleError] = useState("");
  const [toggling, setToggling] = useState("");

  const query = search.trim().toLowerCase();
  const queryDigits = digits(query);
  const shownCustomers = (customers.data ?? []).filter(
    (customer) =>
      !query ||
      customer.name.toLowerCase().includes(query) ||
      (queryDigits.length > 0 && digits(customer.mobile).includes(queryDigits)),
  );

  async function toggleService(service: Service) {
    setToggling(service.id);
    setToggleError("");
    setNotice("");
    try {
      await api(
        `${servicesPath}/${service.id}`,
        json("PUT", {
          name: service.name,
          durationMinutes: service.durationMinutes,
          price: service.price,
          active: !service.active,
        }),
      );
      setNotice(
        service.active
          ? `${service.name} não aparece mais para agendar.`
          : `${service.name} voltou a aparecer para agendar.`,
      );
    } catch (cause) {
      setToggleError(errorText(cause));
    } finally {
      setToggling("");
      services.reload();
    }
  }

  return (
    <section className="page pro-catalog">
      <header className="pro-catalog-head">
        <div>
          <h1>Clientes e serviços</h1>
          <p>Quem você atende e o que você oferece.</p>
        </div>
        <button
          className="button primary"
          type="button"
          onClick={() => {
            setNotice("");
            if (tab === "clientes") setCustomerForm("new");
            else setServiceForm("new");
          }}
        >
          <Icon name="plus" size={17} />
          {tab === "clientes" ? "Novo cliente" : "Novo serviço"}
        </button>
      </header>
      <div className="pro-tabs" role="tablist" aria-label="Cadastros">
        <button
          type="button"
          role="tab"
          id="pro-tab-clientes"
          aria-controls="pro-panel-clientes"
          aria-selected={tab === "clientes"}
          onClick={() => setTab("clientes")}
        >
          Clientes <span>{customers.data?.length ?? 0}</span>
        </button>
        <button
          type="button"
          role="tab"
          id="pro-tab-servicos"
          aria-controls="pro-panel-servicos"
          aria-selected={tab === "servicos"}
          onClick={() => setTab("servicos")}
        >
          Serviços <span>{services.data?.length ?? 0}</span>
        </button>
      </div>
      {notice ? (
        <p className="pro-notice" role="status">
          {notice}
        </p>
      ) : null}
      {tab === "clientes" ? (
        <div
          role="tabpanel"
          id="pro-panel-clientes"
          aria-labelledby="pro-tab-clientes"
          className="pro-panel"
        >
          <div className="pro-toolbar">
            <label className="pro-search">
              <Icon name="search" size={16} />
              <input
                type="search"
                aria-label="Buscar cliente"
                placeholder="Buscar por nome ou WhatsApp"
                value={search}
                onChange={(event) => setSearch(event.target.value)}
              />
            </label>
            {query ? (
              <span className="pro-hint">
                {shownCustomers.length} de {customers.data?.length ?? 0}{" "}
                clientes
              </span>
            ) : null}
          </div>
          {customers.loading ? <Spinner /> : null}
          {customers.error ? (
            <ErrorBox retry={customers.reload}>{customers.error}</ErrorBox>
          ) : null}
          {customers.data ? (
            <div className="pro-card">
              <div className="pro-crow pro-headrow" aria-hidden="true">
                <span>Cliente</span>
                <span>WhatsApp</span>
                <span />
              </div>
              {shownCustomers.map((customer) => {
                const phone = digits(customer.mobile);
                return (
                  <div className="pro-crow" key={customer.id}>
                    <div className="pro-who">
                      <span className="pro-initials" aria-hidden="true">
                        {initials(customer.name)}
                      </span>
                      <div>
                        <strong>{customer.name}</strong>
                        <small>
                          {customer.email}
                          {customer.active ? "" : " · Inativo"}
                        </small>
                      </div>
                    </div>
                    {phone.length >= 10 ? (
                      <a
                        className="pro-phone"
                        href={`https://wa.me/55${phone}`}
                        target="_blank"
                        rel="noreferrer"
                        aria-label={`Abrir conversa no WhatsApp com ${customer.name}`}
                      >
                        <Icon name="chat" size={15} />
                        {formatPhone(phone)}
                      </a>
                    ) : (
                      <span className="pro-phone">{customer.mobile}</span>
                    )}
                    <span className="pro-actions">
                      {customer.active ? (
                        <a
                          className="icon-button pro-icon"
                          href={`#/agenda?cliente=${customer.id}`}
                          title="Agendar"
                          aria-label={`Agendar ${customer.name}`}
                        >
                          <Icon name="calendar" size={16} />
                        </a>
                      ) : null}
                      <button
                        className="icon-button pro-icon"
                        type="button"
                        title="Editar"
                        aria-label={`Editar ${customer.name}`}
                        onClick={() => {
                          setNotice("");
                          setCustomerForm(customer);
                        }}
                      >
                        <Icon name="edit" size={16} />
                      </button>
                    </span>
                  </div>
                );
              })}
              {!customers.data.length ? (
                <p className="pro-empty">
                  Nenhum cliente ainda. Cadastre o primeiro para começar a
                  agendar.
                </p>
              ) : !shownCustomers.length ? (
                <p className="pro-empty">
                  Nenhum cliente encontrado para “{search}”.
                </p>
              ) : null}
            </div>
          ) : null}
        </div>
      ) : (
        <div
          role="tabpanel"
          id="pro-panel-servicos"
          aria-labelledby="pro-tab-servicos"
          className="pro-panel"
        >
          <p className="pro-hint">
            Serviços indisponíveis não aparecem na hora de marcar um
            atendimento.
          </p>
          <ErrorBox>{toggleError}</ErrorBox>
          {services.loading ? <Spinner /> : null}
          {services.error ? (
            <ErrorBox retry={services.reload}>{services.error}</ErrorBox>
          ) : null}
          {services.data ? (
            <div className="pro-card">
              {services.data.map((service) => (
                <div className="pro-srow" key={service.id}>
                  <strong>{service.name}</strong>
                  <span className="pro-pill">
                    {durationLabel(service.durationMinutes)}
                  </span>
                  <span className="pro-price">{money(service.price)}</span>
                  <button
                    type="button"
                    role="switch"
                    className="pro-toggle"
                    aria-checked={service.active}
                    disabled={toggling === service.id}
                    onClick={() => void toggleService(service)}
                  >
                    <span className="pro-switch" aria-hidden="true" />
                    {service.active
                      ? "Disponível para agendar"
                      : "Indisponível"}
                  </button>
                  <button
                    className="button secondary pro-edit"
                    type="button"
                    onClick={() => {
                      setNotice("");
                      setServiceForm(service);
                    }}
                  >
                    <Icon name="edit" size={15} />
                    Editar
                  </button>
                </div>
              ))}
              {!services.data.length ? (
                <p className="pro-empty">
                  Nenhum serviço ainda. Cadastre o primeiro para poder marcar
                  atendimentos.
                </p>
              ) : null}
            </div>
          ) : null}
        </div>
      )}
      {customerForm ? (
        <CustomerForm
          api={api}
          customer={customerForm === "new" ? null : customerForm}
          others={(customers.data ?? []).filter(
            (item) => customerForm === "new" || item.id !== customerForm.id,
          )}
          close={() => setCustomerForm(null)}
          saved={(text) => {
            setNotice(text);
            setCustomerForm(null);
            customers.reload();
          }}
          failed={customers.reload}
        />
      ) : null}
      {serviceForm ? (
        <ServiceForm
          api={api}
          service={serviceForm === "new" ? null : serviceForm}
          close={() => setServiceForm(null)}
          saved={(text) => {
            setNotice(text);
            setServiceForm(null);
            services.reload();
          }}
          failed={services.reload}
        />
      ) : null}
    </section>
  );
}

function CustomerForm({
  api,
  customer,
  others,
  close,
  saved,
  failed,
}: {
  api: Api;
  customer: Customer | null;
  others: Customer[];
  close: () => void;
  saved: (text: string) => void;
  failed: () => void;
}) {
  const [name, setName] = useState(customer?.name ?? "");
  const [phone, setPhone] = useState(formatPhone(customer?.mobile ?? ""));
  const [email, setEmail] = useState(customer?.email ?? "");
  const [active, setActive] = useState(customer?.active ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [nameError, setNameError] = useState(false);
  const [phoneError, setPhoneError] = useState(false);
  const [emailError, setEmailError] = useState(false);
  const phoneDigits = digits(phone);
  const normalizedEmail = email.trim().toLowerCase();
  const duplicates = others.filter(
    (item) =>
      (phoneDigits.length >= 10 && digits(item.mobile) === phoneDigits) ||
      (normalizedEmail.length > 0 &&
        item.email.trim().toLowerCase() === normalizedEmail),
  );

  async function submit(event: FormEvent) {
    event.preventDefault();
    const missingName = !name.trim();
    const shortPhone = phoneDigits.length < 10;
    const badEmail = !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim());
    setNameError(missingName);
    setPhoneError(shortPhone);
    setEmailError(badEmail);
    if (missingName || shortPhone || badEmail) return;
    setBusy(true);
    setError("");
    try {
      const body = {
        name: name.trim(),
        email: email.trim(),
        mobile: phoneDigits,
      };
      await api(
        customer ? `${customersPath}/${customer.id}` : customersPath,
        json(customer ? "PUT" : "POST", customer ? { ...body, active } : body),
      );
      saved(customer ? "Cliente atualizado." : "Cliente cadastrado.");
    } catch (cause) {
      setError(errorText(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      side
      title={customer ? "Editar cliente" : "Novo cliente"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body pro-form"
        noValidate
        onSubmit={(e) => void submit(e)}
      >
        <label className={nameError ? "pro-field bad" : "pro-field"}>
          Nome
          <input
            required
            maxLength={150}
            autoComplete="off"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
          {nameError ? (
            <span className="pro-error">Informe o nome do cliente.</span>
          ) : null}
        </label>
        <label className={phoneError ? "pro-field bad" : "pro-field"}>
          WhatsApp
          <input
            inputMode="numeric"
            autoComplete="off"
            placeholder="(85) 99999-0000"
            value={phone}
            onChange={(event) => setPhone(formatPhone(event.target.value))}
          />
          {phoneError ? (
            <span className="pro-error">Informe um WhatsApp com DDD.</span>
          ) : (
            <span className="pro-help">Usado para falar com o cliente.</span>
          )}
        </label>
        <label className={emailError ? "pro-field bad" : "pro-field"}>
          E-mail
          <input
            type="email"
            required
            maxLength={256}
            autoComplete="off"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
          {emailError ? (
            <span className="pro-error">Informe um e-mail válido.</span>
          ) : null}
        </label>
        {customer ? (
          <label className="pro-check">
            <input
              type="checkbox"
              checked={active}
              onChange={(event) => setActive(event.target.checked)}
            />
            Cliente ativo
          </label>
        ) : null}
        {!customer && duplicates.length ? (
          <div className="notice" role="status">
            Já existe cliente com este WhatsApp ou e-mail:{" "}
            {duplicates.map((item) => item.name).join(", ")}. Confira antes de
            cadastrar outro.
          </div>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        <div className="pro-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy}>
            {busy
              ? "Salvando…"
              : !customer && duplicates.length
                ? "Cadastrar mesmo assim"
                : "Salvar cliente"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

function ServiceForm({
  api,
  service,
  close,
  saved,
  failed,
}: {
  api: Api;
  service: Service | null;
  close: () => void;
  saved: (text: string) => void;
  failed: () => void;
}) {
  const [name, setName] = useState(service?.name ?? "");
  const [duration, setDuration] = useState(service?.durationMinutes ?? 45);
  const [cents, setCents] = useState(
    service ? Math.round(service.price * 100) : 0,
  );
  const [active, setActive] = useState(service?.active ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [nameError, setNameError] = useState(false);
  const [durationError, setDurationError] = useState(false);
  const options =
    !duration || durations.includes(duration)
      ? durations
      : [...durations, duration].sort((left, right) => left - right);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const missingName = !name.trim();
    const badDuration = duration < 1 || duration > 1439;
    setNameError(missingName);
    setDurationError(badDuration);
    if (missingName || badDuration) return;
    setBusy(true);
    setError("");
    try {
      const body = {
        name: name.trim(),
        durationMinutes: duration,
        price: cents / 100,
      };
      await api(
        service ? `${servicesPath}/${service.id}` : servicesPath,
        json(service ? "PUT" : "POST", service ? { ...body, active } : body),
      );
      saved(service ? "Serviço atualizado." : "Serviço cadastrado.");
    } catch (cause) {
      setError(errorText(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      side
      title={service ? "Editar serviço" : "Novo serviço"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body pro-form"
        noValidate
        onSubmit={(e) => void submit(e)}
      >
        <label className={nameError ? "pro-field bad" : "pro-field"}>
          Nome do serviço
          <input
            required
            maxLength={150}
            autoComplete="off"
            placeholder="Ex.: Corte masculino"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
          {nameError ? (
            <span className="pro-error">Informe o nome do serviço.</span>
          ) : null}
        </label>
        <fieldset className="pro-field">
          <legend>Duração</legend>
          <div className="pro-durations">
            {options.map((option) => (
              <button
                key={option}
                type="button"
                aria-pressed={option === duration}
                onClick={() => setDuration(option)}
              >
                {durationLabel(option)}
              </button>
            ))}
          </div>
          <label className="pro-duration-custom">
            Ou digite em minutos
            <input
              type="number"
              inputMode="numeric"
              min={1}
              max={1439}
              value={duration || ""}
              onChange={(event) =>
                setDuration(
                  Math.min(1439, Math.max(0, Number(event.target.value) || 0)),
                )
              }
            />
          </label>
          {durationError ? (
            <span className="pro-error">
              Informe uma duração entre 1 e 1439 minutos.
            </span>
          ) : null}
        </fieldset>
        <label className="pro-field">
          Preço
          <span className="pro-money">
            <span aria-hidden="true">R$</span>
            <input
              inputMode="numeric"
              placeholder="0,00"
              value={
                cents
                  ? (cents / 100).toLocaleString("pt-BR", {
                      minimumFractionDigits: 2,
                    })
                  : ""
              }
              onChange={(event) =>
                setCents(Number(digits(event.target.value) || "0"))
              }
            />
          </span>
        </label>
        {service ? (
          <label className="pro-check">
            <input
              type="checkbox"
              checked={active}
              onChange={(event) => setActive(event.target.checked)}
            />
            Disponível para agendar
          </label>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        <div className="pro-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy}>
            {busy ? "Salvando…" : "Salvar serviço"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
