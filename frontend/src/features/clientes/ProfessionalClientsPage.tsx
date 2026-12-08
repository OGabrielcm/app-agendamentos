import { useState } from "react";
import type { Api } from "../../shared/api";
import { json, useQuery, failureMessage } from "../../shared/api";
import { ErrorBox, Icon, Spinner } from "../../shared/components/UI";
import { reais } from "../../shared/format";
import { duration as durationLabel, whatsappLink } from "../agenda/agendaModel";
import { digits, formatPhone } from "../../shared/phone";

import { customersPath, servicesPath } from "./clientsModel";
import type { Customer, Service } from "./clientsModel";
import { CustomerForm, ServiceForm } from "./ClientForms";

const initials = (name: string) => {
  const parts = name.trim().split(/\s+/);
  return (
    (parts[0]?.[0] ?? "") + (parts.length > 1 ? (parts.at(-1)?.[0] ?? "") : "")
  ).toUpperCase();
};

export default function ProfessionalClientsPage({
  api,
  section,
}: {
  api: Api;
  section: "clientes" | "servicos";
}) {
  const customers = useQuery<Customer[]>("pro-customers", (signal) =>
    api(customersPath, { signal }),
  );
  const services = useQuery<Service[]>("pro-services", (signal) =>
    api(servicesPath, { signal }),
  );
  const tab = section;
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
      setToggleError(failureMessage(cause));
    } finally {
      setToggling("");
      services.reload();
    }
  }

  return (
    <section className="page pro-catalog">
      <header className="pro-catalog-head">
        <div>
          <h1>{tab === "clientes" ? "Clientes" : "Serviços"}</h1>
          <p>
            {tab === "clientes"
              ? `Quem você atende${customers.data ? ` · ${customers.data.length} cadastrados` : ""}.`
              : `O que você oferece${services.data ? ` · ${services.data.length} cadastrados` : ""}.`}
          </p>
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
      {notice ? (
        <p className="pro-notice" role="status">
          {notice}
        </p>
      ) : null}
      {tab === "clientes" ? (
        <div className="pro-panel">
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
                        href={whatsappLink(phone)}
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
        <div className="pro-panel">
          <ErrorBox>{toggleError}</ErrorBox>
          {services.loading ? <Spinner /> : null}
          {services.error ? (
            <ErrorBox retry={services.reload}>{services.error}</ErrorBox>
          ) : null}
          {services.data ? (
            <div className="pro-card">
              {services.data.length ? (
                <div className="pro-srow pro-headrow" aria-hidden="true">
                  <span>Serviço</span>
                  <span>Tempo</span>
                  <span className="pro-price">Valor</span>
                  <span className="pro-avail">Disponibilidade</span>
                  <span className="pro-edit">Ações</span>
                </div>
              ) : null}
              {services.data.map((service) => (
                <div className="pro-srow" key={service.id}>
                  <strong>{service.name}</strong>
                  <span className="pro-pill">
                    {durationLabel(service.durationMinutes)}
                  </span>
                  <span className="pro-price">{reais(service.price)}</span>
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
          {services.data?.length ? (
            <p className="pro-hint">
              Serviços indisponíveis não aparecem na hora de marcar um
              atendimento.
            </p>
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
