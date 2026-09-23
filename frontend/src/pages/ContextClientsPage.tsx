import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../api";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import { ErrorBox, Spinner } from "../components/UI";

type Company = {
  id: string;
  nome: string;
  assinaturaAtiva: boolean;
};
type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};

export default function ContextClientsPage({ api }: { api: Api }) {
  const companies = useQuery<Company[]>("client-contexts", (signal) =>
    api("/api/v2/empresas", { signal }),
  );
  const [contextId, setContextId] = useState("personal");
  const selected = companies.data?.find((company) => company.id === contextId);
  const basePath =
    contextId === "personal"
      ? "/api/v2/particular/clientes"
      : `/api/v2/empresas/${contextId}/clientes`;
  const customers = useQuery<Customer[]>(
    `context-customers:${basePath}`,
    (signal) => api(basePath, { signal }),
  );
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [mobile, setMobile] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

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
      setNotice("Cliente cadastrado neste contexto.");
      customers.reload();
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      customers.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Atuação v2</h1>
          <p>Escolha onde o cliente será atendido antes de cadastrá-lo.</p>
        </div>
      </header>
      <div className="panel access-panel">
        <h2>Contexto dos clientes</h2>
        {companies.loading ? (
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
        <p>
          {contextId === "personal"
            ? "Estes contatos pertencem apenas à sua atuação particular."
            : `Estes contatos pertencem à empresa ${selected?.nome ?? "selecionada"}. Você vê apenas os que sua função permite.`}
        </p>
        {selected && !selected.assinaturaAtiva ? (
          <div className="notice" role="status">
            Esta empresa está em rascunho. O cadastro empresarial será liberado
            quando a assinatura estiver ativa.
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
                value={mobile}
                onChange={(event) => setMobile(event.target.value)}
              />
            </label>
            <button className="button primary" disabled={busy}>
              {busy ? "Cadastrando…" : "Cadastrar cliente"}
            </button>
          </form>
        )}
        <ErrorBox>{error}</ErrorBox>
        {notice ? <p role="status">{notice}</p> : null}
      </div>
      <div className="panel access-panel">
        <h2>Clientes neste contexto</h2>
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
          <p>Nenhum cliente cadastrado neste contexto.</p>
        )}
      </div>
      <p>
        A agenda atual ainda usa cadastros do MVP. Os clientes desta área só
        serão usados em novos agendamentos quando a agenda v2 estiver pronta.
      </p>
    </section>
  );
}
