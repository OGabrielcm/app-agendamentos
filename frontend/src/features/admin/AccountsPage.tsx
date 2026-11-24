import { useState } from "react";
import PersonalPaidCyclesModal from "./PersonalPaidCyclesModal";
import AccountErasureModal from "./AccountErasureModal";
import type { FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Icon, Modal, Spinner } from "../../shared/components/UI";

type Account = {
  id: string;
  nome: string;
  email: string;
  habilitada: boolean;
  gerenciaContas: boolean;
  convitePendente: boolean;
  cadastroPendente?: boolean;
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
const erased = (account: Account) =>
  account.email.endsWith("@conta-excluida.invalid");
export default function AccountsPage({ api }: { api: Api }) {
  const [page, setPage] = useState(1);
  const query = useQuery<{ contas: Account[]; total: number }>(
    `accounts:${page}`,
    (signal) => api(`/api/contas?pagina=${page}`, { signal }),
  );
  const [editing, setEditing] = useState<Account | "new" | null>(null);
  const [planFor, setPlanFor] = useState<Account | null>(null);
  const [eraseFor, setEraseFor] = useState<Account | null>(null);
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
          <a className="back-link" href="#/conta">
            <Icon name="back" size={16} />
            Conta
          </a>
          <h1>Contas do Atendaly</h1>
          <p>Todas as contas cadastradas: acesso, plano e exclusão.</p>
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
                    {account.gerenciaContas
                      ? "Gerencia contas do sistema"
                      : "Acessos definidos por atuação"}
                  </p>
                </div>
                <span
                  className={`badge ${account.habilitada && !account.cadastroPendente ? "active" : "neutral"}`}
                >
                  {!account.habilitada
                    ? "Bloqueada"
                    : account.cadastroPendente
                      ? "Cadastro pendente"
                      : account.convitePendente
                        ? "Convite pendente"
                        : "Habilitada"}
                </span>
                <div className="row-actions">
                  {erased(account) ? null : (
                    <button
                      className="text-button"
                      aria-label={`Editar acesso de ${account.nome}`}
                      onClick={() => setEditing(account)}
                    >
                      Editar acesso
                    </button>
                  )}
                  {!account.cadastroPendente && !erased(account) ? (
                    <button
                      className="text-button"
                      aria-label={`Plano de ${account.nome}`}
                      onClick={() => setPlanFor(account)}
                    >
                      Plano
                    </button>
                  ) : null}
                  {!account.cadastroPendente && !erased(account) ? (
                    <button
                      className="text-button"
                      disabled={!account.habilitada || Boolean(busyId)}
                      aria-label={`Gerar link para ${account.nome}`}
                      onClick={() => void newLink(account)}
                    >
                      {busyId === account.id ? "Gerando…" : "Gerar link"}
                    </button>
                  ) : null}
                  {!account.cadastroPendente &&
                  !account.gerenciaContas &&
                  !erased(account) ? (
                    <button
                      className="text-button danger-text"
                      aria-label={`Excluir conta de ${account.nome}`}
                      onClick={() => setEraseFor(account)}
                    >
                      Excluir conta
                    </button>
                  ) : null}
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
      {planFor ? (
        <PersonalPaidCyclesModal
          api={api}
          account={planFor}
          close={() => setPlanFor(null)}
        />
      ) : null}
      {eraseFor ? (
        <AccountErasureModal
          api={api}
          account={eraseFor}
          close={(done) => {
            setEraseFor(null);
            if (done) query.reload();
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
  const [enabled, setEnabled] = useState(account?.habilitada ?? true);
  const [manager, setManager] = useState(account?.gerenciaContas ?? false);
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [error, setError] = useState("");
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
            gerenciaContas: manager,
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
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={manager}
              onChange={(e) => setManager(e.target.checked)}
            />
            Pode gerenciar contas do sistema
          </label>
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
          <button className="button primary" disabled={busy || unknown}>
            {busy ? "Salvando…" : account ? "Salvar acesso" : "Criar convite"}
          </button>
        </footer>
      </form>
    </Modal>
  );
}
