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
import CustomerDuplicateReviewPanel from "./CustomerDuplicateReviewPanel";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { visibleCustomerDuplicates } from "./customerDuplicates";
import { professionalMode } from "../../shared/mode";

type Company = {
  id: string;
  nome: string;
  assinaturaAtiva: boolean;
  pilotoAtivo: boolean;
  operacaoHabilitada: boolean;
  modoCatalogo: string;
  podeGerirClientes: boolean;
};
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
  professionalOwnerId: string | null;
  canEdit: boolean;
};
type CatalogAccess = {
  mode: string;
  canCreate: boolean;
  canManageAny: boolean;
  canChangeMode: boolean;
};

export default function ContextWorkspacePage({ api }: { api: Api }) {
  const companies = useQuery<Company[]>("client-contexts", (signal) =>
    professionalMode
      ? Promise.resolve([])
      : api("/api/v2/empresas", { signal }),
  );
  const [contextId, setContextId] = useState("personal");
  const selected = companies.data?.find((company) => company.id === contextId);
  const basePath =
    contextId === "personal"
      ? "/api/v2/particular/clientes"
      : `/api/v2/empresas/${contextId}/clientes`;
  const servicePath =
    contextId === "personal"
      ? "/api/v2/particular/servicos"
      : `/api/v2/empresas/${contextId}/servicos`;
  const customers = useQuery<Customer[]>(
    `context-customers:${basePath}`,
    (signal) => api(basePath, { signal }),
  );
  const services = useQuery<Service[]>(
    `context-services:${servicePath}`,
    (signal) => api(servicePath, { signal }),
  );
  const catalogAccess = useQuery<CatalogAccess>(
    `catalog-access:${servicePath}`,
    (signal) =>
      contextId === "personal"
        ? Promise.resolve({
            mode: "Particular",
            canCreate: true,
            canManageAny: true,
            canChangeMode: false,
          })
        : api(`${servicePath}/acesso`, { signal }),
  );
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [mobile, setMobile] = useState("");
  const [busy, setBusy] = useState(false);
  const [customerReviewRevision, setCustomerReviewRevision] = useState(0);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [serviceName, setServiceName] = useState("");
  const [serviceDuration, setServiceDuration] = useState("45");
  const [servicePrice, setServicePrice] = useState("");
  const [editingService, setEditingService] = useState<string | null>(null);
  const [serviceActive, setServiceActive] = useState(true);
  const [serviceBusy, setServiceBusy] = useState(false);
  const [serviceError, setServiceError] = useState("");
  const [serviceNotice, setServiceNotice] = useState("");
  const duplicateCustomers = visibleCustomerDuplicates(customers, {
    email,
    mobile,
  });

  function clearServiceForm() {
    setEditingService(null);
    setServiceName("");
    setServiceDuration("45");
    setServicePrice("");
    setServiceActive(true);
  }

  async function saveService(event: FormEvent) {
    event.preventDefault();
    setServiceBusy(true);
    setServiceError("");
    setServiceNotice("");
    try {
      const payload = {
        name: serviceName.trim(),
        durationMinutes: Number(serviceDuration),
        price: Number(servicePrice),
        ...(editingService ? { active: serviceActive } : {}),
      };
      await api<Service>(
        editingService ? `${servicePath}/${editingService}` : servicePath,
        json(editingService ? "PUT" : "POST", payload),
      );
      setServiceNotice(
        editingService
          ? professionalMode
            ? "Serviço atualizado."
            : "Serviço atualizado neste contexto."
          : professionalMode
            ? "Serviço cadastrado."
            : "Serviço cadastrado neste contexto.",
      );
      clearServiceForm();
      services.reload();
    } catch (cause) {
      setServiceError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      services.reload();
    } finally {
      setServiceBusy(false);
    }
  }

  async function changeCatalogMode(mode: string) {
    if (!selected) return;
    setServiceBusy(true);
    setServiceError("");
    setServiceNotice("");
    try {
      await api(
        `/api/v2/empresas/${selected.id}/catalogo/configuracao`,
        json("PUT", { modoCatalogo: mode }),
      );
      companies.reload();
      catalogAccess.reload();
      services.reload();
      setServiceNotice("Modelo de catálogo atualizado.");
    } catch (cause) {
      setServiceError(message(cause));
    } finally {
      setServiceBusy(false);
    }
  }

  async function create(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api<Customer>(
        basePath,
        json("POST", {
          name: name.trim(),
          email: email.trim(),
          mobile: mobile.trim(),
        }),
      );
      setName("");
      setEmail("");
      setMobile("");
      setNotice(
        professionalMode
          ? "Cliente cadastrado."
          : "Cliente cadastrado neste contexto.",
      );
      customers.reload();
      setCustomerReviewRevision((value) => value + 1);
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      customers.reload();
      setCustomerReviewRevision((value) => value + 1);
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="page">
      <header className="page-header">
        <div>
          {professionalMode ? (
            <>
              <h1>Clientes e serviços</h1>
              <p>Cadastre seus clientes e os serviços que você oferece.</p>
            </>
          ) : (
            <>
              <h1>Atuação</h1>
              <p>Escolha onde o cliente será atendido antes de cadastrá-lo.</p>
            </>
          )}
        </div>
      </header>
      <div className="panel access-panel">
        <h2>{professionalMode ? "Novo cliente" : "Contexto dos clientes"}</h2>
        {professionalMode ? null : companies.loading ? (
          <Spinner />
        ) : companies.error ? (
          <ErrorBox retry={companies.reload}>{companies.error}</ErrorBox>
        ) : (
          <label>
            Atuação
            <select
              value={contextId}
              onChange={(event) => {
                setContextId(event.target.value);
                setError("");
                setNotice("");
                setServiceError("");
                setServiceNotice("");
                clearServiceForm();
              }}
            >
              <option value="personal">Minha atuação particular</option>
              {companies.data?.map((company) => (
                <option key={company.id} value={company.id}>
                  {company.nome}
                </option>
              ))}
            </select>
          </label>
        )}
        {professionalMode ? null : (
          <p>
            {contextId === "personal"
              ? "Estes contatos pertencem apenas à sua atuação particular."
              : `Estes contatos pertencem à empresa ${selected?.nome ?? "selecionada"}. Você vê apenas os que sua função permite.`}
          </p>
        )}
        {selected && !selected.operacaoHabilitada ? (
          <div className="notice" role="status">
            Esta empresa está em rascunho. O cadastro empresarial será liberado
            com assinatura ou piloto interno ativo.
          </div>
        ) : (
          <form className="form-grid" onSubmit={(event) => void create(event)}>
            <label>
              Nome do cliente
              <input
                required
                maxLength={150}
                value={name}
                onChange={(event) => setName(event.target.value)}
              />
            </label>
            <label>
              E-mail do cliente
              <input
                type="email"
                required
                maxLength={256}
                aria-describedby={
                  duplicateCustomers.length
                    ? "customer-duplicate-warning"
                    : undefined
                }
                value={email}
                onChange={(event) => setEmail(event.target.value)}
              />
            </label>
            <label>
              Celular do cliente
              <input
                type="tel"
                required
                maxLength={30}
                aria-describedby={
                  duplicateCustomers.length
                    ? "customer-duplicate-warning"
                    : undefined
                }
                value={mobile}
                onChange={(event) => setMobile(event.target.value)}
              />
            </label>
            <div
              id="customer-duplicate-warning"
              role="status"
              aria-live="polite"
              aria-atomic="true"
            >
              {duplicateCustomers.length ? (
                <div className="notice">
                  <div>
                    <p>
                      <strong>Possível cadastro duplicado</strong>
                    </p>
                    <p>
                      Há contatos coincidentes entre os cadastros visíveis deste
                      contexto. Isso não confirma que são a mesma pessoa. Revise
                      o cadastro existente antes de criar outro; se precisar,
                      você pode continuar.
                    </p>
                    <ul>
                      {duplicateCustomers.map(
                        ({ customer, emailMatches, mobileMatches }) => (
                          <li key={customer.id}>
                            <strong>{customer.name}</strong> — coincidência de{" "}
                            {emailMatches && mobileMatches
                              ? "e-mail e celular"
                              : emailMatches
                                ? "e-mail"
                                : "celular"}
                            {customer.active ? "" : " — Cadastro inativo"}.
                          </li>
                        ),
                      )}
                    </ul>
                    <button
                      className="button"
                      type="button"
                      onClick={() => {
                        const heading = document.getElementById(
                          "visible-context-customers",
                        );
                        heading?.scrollIntoView({ block: "start" });
                        heading?.focus({ preventScroll: true });
                      }}
                    >
                      {professionalMode
                        ? "Revisar meus clientes"
                        : "Revisar os clientes neste contexto"}
                    </button>
                    <p>
                      A consulta considera apenas os cadastros que você pode
                      ver. Outros cadastros podem ter os mesmos contatos.
                    </p>
                  </div>
                </div>
              ) : null}
            </div>
            <button className="button primary" disabled={busy}>
              {busy
                ? "Cadastrando…"
                : duplicateCustomers.length
                  ? "Continuar com novo cadastro"
                  : "Cadastrar cliente"}
            </button>
          </form>
        )}
        <ErrorBox>{error}</ErrorBox>
        {notice ? <p role="status">{notice}</p> : null}
      </div>
      {!professionalMode &&
      (contextId === "personal" || selected?.podeGerirClientes) ? (
        <CustomerDuplicateReviewPanel
          api={api}
          basePath={basePath}
          reloadKey={customerReviewRevision}
        />
      ) : null}
      <div className="panel access-panel">
        <h2 id="visible-context-customers" tabIndex={-1}>
          {professionalMode ? "Seus clientes" : "Clientes neste contexto"}
        </h2>
        {customers.loading ? (
          <Spinner />
        ) : customers.error ? (
          <ErrorBox retry={customers.reload}>{customers.error}</ErrorBox>
        ) : customers.data?.length ? (
          <ul>
            {customers.data.map((customer) => (
              <li key={customer.id}>
                <strong>{customer.name}</strong> · {customer.email} ·{" "}
                {customer.mobile}
                {customer.active ? "" : " · Inativo"}
              </li>
            ))}
          </ul>
        ) : (
          <p>
            {professionalMode
              ? "Nenhum cliente cadastrado."
              : "Nenhum cliente cadastrado neste contexto."}
          </p>
        )}
      </div>
      <div className="panel access-panel">
        <h2>{professionalMode ? "Serviços" : "Serviços neste contexto"}</h2>
        <p>
          {professionalMode
            ? "Você define o preço e a duração de cada serviço."
            : contextId === "personal"
              ? "Você administra os preços e a duração dos serviços particulares."
              : selected?.modoCatalogo === "PorProfissional"
                ? "Cada profissional administra os próprios serviços; a equipe consulta os preços para agendar."
                : "O catálogo da empresa é centralizado. A edição depende da função concedida pelo empreendedor."}
        </p>
        {selected && catalogAccess.data?.canChangeMode ? (
          <div>
            <span>Modelo do catálogo: </span>
            <strong>
              {selected.modoCatalogo === "PorProfissional"
                ? "Por profissional"
                : "Centralizado"}
            </strong>{" "}
            <button
              className="button"
              type="button"
              disabled={serviceBusy}
              onClick={() =>
                void changeCatalogMode(
                  selected.modoCatalogo === "PorProfissional"
                    ? "Centralizado"
                    : "PorProfissional",
                )
              }
            >
              Trocar modelo
            </button>
            <p>
              A troca só é permitida antes de cadastrar serviços nesta empresa.
            </p>
          </div>
        ) : null}
        {catalogAccess.loading ? <Spinner /> : null}
        {catalogAccess.error ? (
          <ErrorBox retry={catalogAccess.reload}>
            {catalogAccess.error}
          </ErrorBox>
        ) : null}
        {catalogAccess.data?.canCreate || editingService ? (
          <form
            className="form-grid"
            onSubmit={(event) => void saveService(event)}
          >
            <label>
              Nome do serviço
              <input
                required
                maxLength={150}
                value={serviceName}
                onChange={(event) => setServiceName(event.target.value)}
              />
            </label>
            <label>
              Duração em minutos
              <input
                type="number"
                required
                min={1}
                max={1439}
                value={serviceDuration}
                onChange={(event) => setServiceDuration(event.target.value)}
              />
            </label>
            <label>
              Preço em reais
              <input
                type="number"
                required
                min={0}
                max={9999999999.99}
                step="0.01"
                value={servicePrice}
                onChange={(event) => setServicePrice(event.target.value)}
              />
            </label>
            {editingService ? (
              <label>
                <input
                  type="checkbox"
                  checked={serviceActive}
                  onChange={(event) => setServiceActive(event.target.checked)}
                />{" "}
                Serviço ativo
              </label>
            ) : null}
            <button className="button primary" disabled={serviceBusy}>
              {serviceBusy
                ? "Salvando…"
                : editingService
                  ? "Salvar serviço"
                  : "Cadastrar serviço"}
            </button>
            {editingService ? (
              <button
                className="button"
                type="button"
                onClick={clearServiceForm}
              >
                Cancelar edição
              </button>
            ) : null}
          </form>
        ) : selected?.operacaoHabilitada ? (
          <p>
            Você pode consultar o catálogo, mas sua função não permite cadastrar
            serviços.
          </p>
        ) : null}
        <ErrorBox>{serviceError}</ErrorBox>
        {serviceNotice ? <p role="status">{serviceNotice}</p> : null}
        {services.loading ? (
          <Spinner />
        ) : services.error ? (
          <ErrorBox retry={services.reload}>{services.error}</ErrorBox>
        ) : services.data?.length ? (
          <ul>
            {services.data.map((service) => (
              <li key={service.id}>
                <strong>{service.name}</strong> · {service.durationMinutes} min
                ·{" "}
                {new Intl.NumberFormat("pt-BR", {
                  style: "currency",
                  currency: "BRL",
                }).format(service.price)}
                {service.active ? "" : " · Inativo"}{" "}
                {service.canEdit ? (
                  <button
                    className="button"
                    type="button"
                    onClick={() => {
                      setEditingService(service.id);
                      setServiceName(service.name);
                      setServiceDuration(String(service.durationMinutes));
                      setServicePrice(String(service.price));
                      setServiceActive(service.active);
                      setServiceError("");
                    }}
                  >
                    Editar
                  </button>
                ) : null}
              </li>
            ))}
          </ul>
        ) : (
          <p>
            {professionalMode
              ? "Nenhum serviço cadastrado."
              : "Nenhum serviço cadastrado neste contexto."}
          </p>
        )}
      </div>
      {professionalMode ? null : (
        <p>
          A agenda mostra os atendimentos de cada contexto; os avisos ao cliente
          ainda não estão ativos.
        </p>
      )}
    </section>
  );
}
