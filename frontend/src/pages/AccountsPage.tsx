import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import type { Catalog, Role } from "../types";
import { ErrorBox, Modal, Spinner } from "../components/UI";

type Account = {
  id: string;
  nome: string;
  email: string;
  papel: Role;
  habilitada: boolean;
  gerenciaContas: boolean;
  convitePendente: boolean;
};
type Link = { token: string; expiraEm: string; finalidade: string };
function checkedLink(link: Link) {
  if (
    !/^[a-f0-9]{64}$/i.test(link?.token || "") ||
    !Number.isFinite(Date.parse(link.expiraEm)) ||
    !["convite", "recuperacao"].includes(link.finalidade)
  )
    throw new ApiError(
      0,
      "RESPOSTA_INVALIDA",
      "Não foi possível confirmar o link. Confira a conta e gere outro link.",
    );
  return link;
}
export default function AccountsPage({ api }: { api: Api }) {
  const [page, setPage] = useState(1);
  const query = useQuery<{ contas: Account[]; total: number }>(
    `accounts:${page}`,
    (signal) => api(`/api/contas?pagina=${page}`, { signal }),
  );
  const [editing, setEditing] = useState<Account | "new" | null>(null);
  const [link, setLink] = useState<Link | null>(null);
  const [busyId, setBusyId] = useState("");
  const [error, setError] = useState("");
  const [copied, setCopied] = useState(false);
  async function newLink(account: Account) {
    setBusyId(account.id);
    setError("");
    try {
      setLink(
        checkedLink(
          await api<Link>(`/api/contas/${account.id}/link`, json("POST")),
        ),
      );
      setCopied(false);
    } catch (e) {
      setError(
        e instanceof ApiError && e.uncertain ? uncertainMessage : message(e),
      );
    } finally {
      setBusyId("");
    }
  }
  const accessUrl = link
    ? `${window.location.origin}/#/ativar?token=${encodeURIComponent(link.token)}`
    : "";
  return (
    <section className="page accounts-page">
      <header className="page-header">
        <div>
          <h1>Contas da equipe</h1>
          <p>Controle quem entra e quais acessos cada pessoa recebe.</p>
        </div>
        <button className="button primary" onClick={() => setEditing("new")}>
          Convidar pessoa
        </button>
      </header>
      <ErrorBox>{error}</ErrorBox>
      <div className="panel">
        {query.loading ? (
          <Spinner />
        ) : query.error ? (
          <ErrorBox retry={query.reload}>{query.error}</ErrorBox>
        ) : (
          <div className="catalog-list">
            {query.data?.contas.map((account) => (
              <article className="catalog-row" key={account.id}>
                <span className="avatar soft">
                  {account.nome.slice(0, 1).toUpperCase()}
                </span>
                <div className="catalog-info">
                  <h2>{account.nome}</h2>
                  <p>{account.email}</p>
                  <p>
                    {account.papel}
                    {account.gerenciaContas ? " · Gerencia contas" : ""}
                  </p>
                </div>
                <span
                  className={`badge ${account.habilitada ? "active" : "neutral"}`}
                >
                  {!account.habilitada
                    ? "Bloqueada"
                    : account.convitePendente
                      ? "Convite pendente"
                      : "Habilitada"}
                </span>
                <div className="row-actions">
                  <button
                    className="text-button"
                    aria-label={`Editar acesso de ${account.nome}`}
                    onClick={() => setEditing(account)}
                  >
                    Editar acesso
                  </button>
                  <button
                    className="text-button"
                    disabled={!account.habilitada || Boolean(busyId)}
                    aria-label={`Gerar link para ${account.nome}`}
                    onClick={() => void newLink(account)}
                  >
                    {busyId === account.id ? "Gerando…" : "Gerar link"}
                  </button>
                </div>
              </article>
            ))}
          </div>
        )}
        <footer className="list-footer account-pagination">
          <span>
            {query.loading
              ? "Carregando contas…"
              : `${query.data?.total ?? 0} contas · Página ${page}`}
          </span>
          <div className="row-actions">
            <button
              className="text-button"
              disabled={page === 1 || query.loading}
              onClick={() => setPage((x) => x - 1)}
            >
              Anterior
            </button>
            <button
              className="text-button"
              disabled={query.loading || page * 25 >= (query.data?.total ?? 0)}
              onClick={() => setPage((x) => x + 1)}
            >
              Próxima
            </button>
          </div>
        </footer>
      </div>
      {editing ? (
        <AccountForm
          api={api}
          account={editing === "new" ? null : editing}
          close={() => {
            setEditing(null);
            query.reload();
          }}
          saved={(result) => {
            setEditing(null);
            query.reload();
            if (result) {
              setLink(result);
              setCopied(false);
            }
          }}
        />
      ) : null}
      {link ? (
        <Modal
          title={
            link.finalidade === "convite"
              ? "Convite pronto"
              : "Link de recuperação"
          }
          subtitle="Compartilhe diretamente com a pessoa. Nenhum e-mail foi enviado."
          close={() => setLink(null)}
        >
          <div className="form-grid">
            <label>
              Link de acesso
              <input
                readOnly
                value={accessUrl}
                onFocus={(e) => e.target.select()}
              />
            </label>
            <p>
              Válido até {new Date(link.expiraEm).toLocaleString("pt-BR")}, para
              um único uso. Um novo link substitui o anterior.
            </p>
            <ErrorBox>{error}</ErrorBox>
            <p role="status">
              {copied
                ? "Link copiado."
                : "A pessoa definirá a própria senha ao abrir o link."}
            </p>
          </div>
          <footer className="modal-footer">
            <button className="button secondary" onClick={() => setLink(null)}>
              Fechar
            </button>
            <button
              className="button primary"
              onClick={async () => {
                try {
                  await navigator.clipboard.writeText(accessUrl);
                  setCopied(true);
                } catch {
                  setError("Selecione o link e copie manualmente.");
                }
              }}
            >
              Copiar link
            </button>
          </footer>
        </Modal>
      ) : null}
    </section>
  );
}
function AccountForm({
  api,
  account,
  close,
  saved,
}: {
  api: Api;
  account: Account | null;
  close: () => void;
  saved: (link?: Link) => void;
}) {
  const [name, setName] = useState(account?.nome || "");
  const [email, setEmail] = useState(account?.email || "");
  const [role, setRole] = useState<Role>(account?.papel || "Atendente");
  const [provider, setProvider] = useState("");
  const [enabled, setEnabled] = useState(account?.habilitada ?? true);
  const [manager, setManager] = useState(account?.gerenciaContas ?? false);
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [error, setError] = useState("");
  const providers = useQuery<Catalog[]>(
    `account-providers:${role}:${Boolean(account)}`,
    (signal) =>
      !account && role === "Prestador"
        ? api("/api/prestadores", { signal })
        : Promise.resolve([]),
  );
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      if (account) {
        await api(
          `/api/contas/${account.id}`,
          json("PUT", { habilitada: enabled, gerenciaContas: manager }),
        );
        saved();
      } else {
        const result = await api<Link>(
          "/api/contas/convites",
          json("POST", {
            nome: name,
            email,
            papel: role,
            prestadorId: role === "Prestador" ? provider : null,
            gerenciaContas: role === "Atendente" && manager,
          }),
        );
        saved(checkedLink(result));
      }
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
      title={account ? "Editar acesso" : "Convidar pessoa"}
      subtitle={
        account
          ? "Bloquear uma conta encerra os acessos anteriores, sem apagar o histórico."
          : "A pessoa define a própria senha pelo convite."
      }
      close={close}
      busy={busy}
    >
      <form onSubmit={submit}>
        <div className="form-grid">
          {account ? (
            <p>
              <strong>{account.nome}</strong>
              <br />
              {account.email}
            </p>
          ) : (
            <>
              <label>
                Nome
                <input
                  required
                  maxLength={150}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                />
              </label>
              <label>
                E-mail
                <input
                  required
                  type="email"
                  maxLength={256}
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                />
              </label>
              <label>
                Perfil
                <select
                  value={role}
                  onChange={(e) => {
                    setRole(e.target.value as Role);
                    setManager(false);
                  }}
                >
                  <option value="Atendente">Atendente</option>
                  <option value="Prestador">Prestador</option>
                </select>
              </label>
              {role === "Prestador" ? (
                <label>
                  Profissional vinculado
                  <select
                    required
                    value={provider}
                    onChange={(e) => setProvider(e.target.value)}
                  >
                    <option value="">Selecione o profissional</option>
                    {providers.data?.map((x) => (
                      <option key={x.id} value={x.id}>
                        {x.nome}
                        {x.ativo ? "" : " (inativo)"}
                      </option>
                    ))}
                  </select>
                </label>
              ) : null}
              <ErrorBox retry={providers.reload}>{providers.error}</ErrorBox>
              {role === "Prestador" && providers.data?.length === 0 ? (
                <p>Cadastre um profissional antes de criar este convite.</p>
              ) : null}
            </>
          )}
          {account ? (
            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={enabled}
                onChange={(e) => setEnabled(e.target.checked)}
              />
              Conta habilitada
            </label>
          ) : null}
          {role === "Atendente" ? (
            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={manager}
                onChange={(e) => setManager(e.target.checked)}
              />
              Pode gerenciar contas da equipe
            </label>
          ) : null}
          <ErrorBox>{error}</ErrorBox>
        </div>
        <footer className="modal-footer">
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={close}
          >
            Voltar
          </button>
          <button
            className="button primary"
            disabled={
              busy || unknown || (!account && role === "Prestador" && !provider)
            }
          >
            {busy ? "Salvando…" : account ? "Salvar acesso" : "Criar convite"}
          </button>
        </footer>
      </form>
    </Modal>
  );
}
