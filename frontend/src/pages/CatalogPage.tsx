import CustomerHistory from "../components/CustomerHistory";
import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import type { Catalog, CatalogKind } from "../types";
import {
  Confirm,
  Empty,
  ErrorBox,
  Icon,
  Modal,
  Spinner,
} from "../components/UI";
const names = {
  clientes: {
    title: "Clientes",
    singular: "cliente",
    description: "Pessoas que fazem parte do seu atendimento.",
  },
  prestadores: {
    title: "Prestadores",
    singular: "prestador",
    description: "Profissionais e suas conexões com a agenda.",
  },
  servicos: {
    title: "Serviços",
    singular: "serviço",
    description: "Defina o que você oferece e o tempo de cada atendimento.",
  },
};
export default function CatalogPage({
  kind,
  api,
  notify,
}: {
  kind: CatalogKind;
  api: Api;
  notify: (text: string) => void;
}) {
  const query = useQuery<Catalog[]>(kind, (signal) =>
    api(`/api/${kind}`, { signal }),
  );
  const [search, setSearch] = useState("");
  const [filter, setFilter] = useState("todos");
  const [history, setHistory] = useState<Catalog | null>(null);
  const [editing, setEditing] = useState<Catalog | "new" | null>(null);
  const [deleting, setDeleting] = useState<Catalog | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  const info = names[kind];
  const rows = (query.data || []).filter(
    (x) =>
      `${x.nome} ${x.telefone || ""}`
        .toLocaleLowerCase("pt-BR")
        .includes(search.toLocaleLowerCase("pt-BR")) &&
      (filter === "todos" || x.ativo === (filter === "ativos")),
  );
  async function remove() {
    if (!deleting || unknown) return;
    setBusy(true);
    setError("");
    try {
      await api(`/api/${kind}/${deleting.id}`, json("DELETE"));
      setDeleting(null);
      query.reload();
      notify("Cadastro excluído.");
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="page">
      <header className="page-header">
        <div>
          <p className="eyebrow">ORGANIZAÇÃO</p>
          <h1>{info.title}</h1>
          <p>{info.description}</p>
        </div>
        <button className="button primary" onClick={() => setEditing("new")}>
          <Icon name="plus" />
          Novo {info.singular}
        </button>
      </header>
      <div className="panel">
        <div className="toolbar">
          <label className="search">
            <Icon name="search" />
            <input
              aria-label={`Buscar ${info.title.toLowerCase()}`}
              placeholder="Buscar por nome…"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </label>
          <label className="inline-label">
            Exibir
            <select
              aria-label="Filtrar cadastros"
              value={filter}
              onChange={(e) => setFilter(e.target.value)}
            >
              <option value="todos">Todos os cadastros</option>
              <option value="ativos">Ativos</option>
              <option value="inativos">Inativos</option>
            </select>
          </label>
        </div>
        {query.loading ? (
          <Spinner />
        ) : query.error ? (
          <ErrorBox retry={query.reload}>{query.error}</ErrorBox>
        ) : rows.length === 0 ? (
          <Empty
            title={
              search
                ? "Nenhum resultado encontrado"
                : `Nenhum ${info.singular} por aqui`
            }
          >
            Cadastre os dados para começar a organizar os atendimentos.
          </Empty>
        ) : (
          <div className="catalog-list">
            {rows.map((item) => (
              <article key={item.id} className="catalog-row">
                <span className="avatar soft">
                  {item.nome.slice(0, 1).toUpperCase()}
                </span>
                <div className="catalog-info">
                  <h3>{item.nome}</h3>
                  <p>
                    {kind === "clientes"
                      ? item.telefone
                      : kind === "servicos"
                        ? `${item.duracaoMinutos} min · ${item.requerPrestador ? "Com prestador" : "Sem prestador"}${item.preco != null ? ` · ${new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" }).format(item.preco)}` : ""}`
                        : "Profissional de atendimento"}
                  </p>
                </div>
                <span className={`badge ${item.ativo ? "active" : "neutral"}`}>
                  {item.ativo ? "Ativo" : "Inativo"}
                </span>
                <div className="row-actions">
                  {kind === "clientes" ? (
                    <button
                      className="text-button"
                      aria-label={`Atendimentos de ${item.nome}`}
                      onClick={() => setHistory(item)}
                    >
                      Atendimentos
                    </button>
                  ) : null}
                  <button
                    className="text-button"
                    aria-label={`Editar ${item.nome}`}
                    onClick={() => setEditing(item)}
                  >
                    Editar
                  </button>
                  <button
                    className="text-button muted"
                    aria-label={`Excluir ${item.nome}`}
                    onClick={() => {
                      setDeleting(item);
                      setError("");
                      setUnknown(false);
                    }}
                  >
                    Excluir
                  </button>
                </div>
              </article>
            ))}
          </div>
        )}
        <footer className="list-footer">
          {rows.length} {rows.length === 1 ? "cadastro" : "cadastros"} · O
          histórico dos atendimentos é preservado.
        </footer>
      </div>
      {history ? (
        <CustomerHistory
          api={api}
          id={history.id}
          name={history.nome}
          close={() => setHistory(null)}
        />
      ) : null}
      {editing ? (
        <CatalogForm
          kind={kind}
          item={editing === "new" ? null : editing}
          api={api}
          close={() => {
            setEditing(null);
            query.reload();
          }}
          saved={() => {
            setEditing(null);
            query.reload();
            notify("Cadastro salvo com sucesso.");
          }}
        />
      ) : null}
      {deleting ? (
        <Confirm
          title={`Excluir ${deleting.nome}?`}
          text={
            unknown
              ? uncertainMessage
              : "A exclusão só é permitida quando não há vínculos. Se já existir histórico, use a inativação no formulário de edição."
          }
          action={
            unknown ? "Confira os dados antes de tentar" : "Excluir cadastro"
          }
          close={() => {
            setDeleting(null);
            query.reload();
          }}
          confirm={() => void remove()}
          busy={busy}
          disabled={unknown}
          error={error}
        />
      ) : null}
    </section>
  );
}
function CatalogForm({
  kind,
  item,
  api,
  close,
  saved,
}: {
  kind: CatalogKind;
  item: Catalog | null;
  api: Api;
  close: () => void;
  saved: () => void;
}) {
  const [name, setName] = useState(item?.nome || "");
  const [phone, setPhone] = useState(item?.telefone || "");
  const [duration, setDuration] = useState(item?.duracaoMinutos || 30);
  const [price, setPrice] = useState(item?.preco?.toString() || "");
  const [requires, setRequires] = useState(item?.requerPrestador || false);
  const [active, setActive] = useState(item?.ativo ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    const body = {
      nome: name.trim(),
      ativo: active,
      ...(kind === "clientes" ? { telefone: phone.trim() } : {}),
      ...(kind === "servicos"
        ? {
            duracaoMinutos: duration,
            preco: price === "" ? null : Number(price),
            requerPrestador: requires,
          }
        : {}),
    };
    try {
      await api(
        `/api/${kind}${item ? `/${item.id}` : ""}`,
        json(item ? "PUT" : "POST", body),
      );
      saved();
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal
      title={`${item ? "Editar" : "Novo"} ${names[kind].singular}`}
      subtitle="Informações simples, atendimento organizado."
      close={close}
      busy={busy}
    >
      <form onSubmit={(e) => void submit(e)}>
        <div className="modal-body form-grid">
          <ErrorBox>{error}</ErrorBox>
          <label>
            Nome
            <input
              autoFocus
              required
              maxLength={150}
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoComplete="off"
            />
          </label>
          {kind === "clientes" ? (
            <label>
              Telefone
              <input
                required
                maxLength={30}
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                autoComplete="tel"
                type="tel"
              />
            </label>
          ) : null}
          {kind === "servicos" ? (
            <>
              <div className="two-columns">
                <label>
                  Duração (minutos)
                  <input
                    type="number"
                    min={1}
                    max={1439}
                    step={1}
                    required
                    value={duration}
                    onChange={(e) => setDuration(Number(e.target.value))}
                  />
                </label>
                <label>
                  Preço (opcional)
                  <input
                    type="number"
                    min={0}
                    max={9999999999.99}
                    step="0.01"
                    value={price}
                    onChange={(e) => setPrice(e.target.value)}
                    placeholder="R$"
                  />
                </label>
              </div>
              <label className="check-label">
                <input
                  type="checkbox"
                  checked={requires}
                  onChange={(e) => setRequires(e.target.checked)}
                />
                Este serviço exige um prestador
              </label>
              {item ? (
                <p className="hint">
                  Com agendamentos futuros, a duração e a exigência de prestador
                  não podem ser alteradas.
                </p>
              ) : null}
            </>
          ) : null}
          <label className="check-label">
            <input
              type="checkbox"
              checked={active}
              onChange={(e) => setActive(e.target.checked)}
            />
            Cadastro ativo
          </label>
          <p className="hint">
            Cadastros inativos permanecem no histórico. Resolva os agendamentos
            futuros antes de inativar.
          </p>
        </div>
        <footer className="modal-footer">
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={close}
          >
            {unknown ? "Conferir cadastros" : "Voltar"}
          </button>
          <button className="button primary" disabled={busy || unknown}>
            {busy ? "Salvando…" : "Salvar cadastro"}
          </button>
        </footer>
      </form>
    </Modal>
  );
}
