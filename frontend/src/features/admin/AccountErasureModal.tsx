import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type Count = { category: string; count: number };
type Blocker = { code: string; message: string };
type Preview = {
  userId: string;
  userName: string;
  email: string | null;
  evaluatedAtUtc: string;
  erased: boolean;
  activePaidCycleEndsAtUtc: string | null;
  deleted: Count[];
  kept: Count[];
  blockers: Blocker[];
};
export type ErasureResult = {
  userId: string;
  commandId: string;
  requestedOn: string;
  completedAtUtc: string;
  requesterEmail: string;
  delayReason: string | null;
  deleted: Count[];
  kept: Count[];
};
type CommandState = {
  commandId: string;
  state: "NotFound" | "Erased";
  result: ErasureResult | null;
};

export const erasureLabels: Record<string, string> = {
  caixa_local: "Mensagens locais capturadas",
  notificacoes: "Notificações aos clientes",
  recebimentos: "Recebimentos",
  retratos_financeiros: "Valores guardados dos atendimentos",
  propostas: "Propostas de remarcação",
  reservas: "Atendimentos",
  membros_mesclagem: "Registros de clientes unificados",
  revisoes_clientes: "Revisões de clientes parecidos",
  clientes: "Clientes",
  servicos: "Serviços",
  pagamentos_despesa: "Pagamentos de despesas",
  despesas: "Despesas",
  bloqueios: "Bloqueios da agenda",
  expediente: "Expediente",
  preferencias_agenda: "Preferências da agenda",
  configuracao_pagamento: "Chave Pix",
  perfil_profissional: "Perfil profissional",
  capturas_email: "Capturas de e-mail",
  tentativas_email: "Tentativas de envio de e-mail",
  mensagens_email: "E-mails da conta",
  links_acesso: "Links de acesso",
  sessoes: "Sessões abertas",
  auditoria: "Histórico de alterações",
  identidade_claims: "Dados de identidade",
  identidade_logins: "Logins externos",
  identidade_tokens: "Tokens de acesso",
  identidade_papeis: "Papéis de acesso",
  ciclos_pagos: "Períodos do plano pago",
  comandos_ciclos_pagos: "Registros de pagamento do plano",
  anulacoes_ciclos_pagos: "Anulações do plano pago",
};

const label = (category: string) => erasureLabels[category] ?? category;
const WINDOW_DAYS = 15;

function localToday(timeZone: string) {
  return new Intl.DateTimeFormat("en-CA", {
    timeZone,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(new Date());
}

function daysBetween(from: string, to: string) {
  return Math.round(
    (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) /
      86_400_000,
  );
}

function formatDate(date: string) {
  const [y, m, d] = date.split("-");
  return `${d}/${m}/${y}`;
}

export function replyText(result: ErasureResult) {
  const removed = result.deleted
    .filter((x) => x.count > 0)
    .map((x) => `- ${label(x.category)}: ${x.count}`);
  const kept = result.kept
    .filter((x) => x.count > 0)
    .map((x) => `- ${label(x.category)}: ${x.count}`);
  return [
    "Olá,",
    "",
    `Atendemos o seu pedido de exclusão da conta do Atendaly, recebido em ${formatDate(result.requestedOn)}.`,
    "",
    "O que foi apagado:",
    ...(removed.length
      ? removed
      : ["- Não havia outros dados além do acesso à conta."]),
    "- Nome, e-mail, telefone e senha da conta.",
    "",
    "O que ficou guardado por 5 anos, conforme a seção 6 do aviso de privacidade:",
    ...kept,
    "- O registro deste pedido: data do pedido, data da exclusão e o e-mail que pediu.",
    "",
    "A conta não pode mais ser acessada. Se quiser usar o Atendaly de novo, basta criar uma conta nova.",
    "",
    "Atendaly · contato@atendaly.com",
  ].join("\n");
}

export default function AccountErasureModal({
  api,
  account,
  close,
}: {
  api: Api;
  account: { id: string; nome: string; email: string };
  close: (erased: boolean) => void;
}) {
  const base = `/api/v2/administracao/contas/${account.id}/exclusao`;
  const [timeZone, setTimeZone] = useState("Etc/UTC");
  const [preview, setPreview] = useState<Preview | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [commandId, setCommandId] = useState<string | null>(null);
  const [requestedOn, setRequestedOn] = useState("");
  const [email, setEmail] = useState("");
  const [refund, setRefund] = useState(false);
  const [delay, setDelay] = useState("");
  const [confirmation, setConfirmation] = useState("");
  const [result, setResult] = useState<ErasureResult | null>(null);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    let zone = "Etc/UTC";
    void api<{ timeZoneId: string }>("/api/v2/fuso-horario")
      .then((value) => {
        if (typeof value?.timeZoneId === "string") zone = value.timeZoneId;
      })
      .catch(() => {})
      .finally(() => {
        setTimeZone(zone);
        setRequestedOn(localToday(zone));
        void api<Preview>(`${base}/previa`)
          .then((value) => {
            if (value?.userId !== account.id || !Array.isArray(value.deleted))
              throw new Error("Resposta inesperada ao consultar a conta.");
            setPreview(value);
          })
          .catch((e) => setError(message(e)));
      });
  }, [api, base, account.id]);

  const today = localToday(timeZone);
  const late = requestedOn
    ? daysBetween(requestedOn, today) > WINDOW_DAYS
    : false;
  const blocked = Boolean(
    preview && (preview.erased || preview.blockers.length > 0),
  );
  const ready =
    preview &&
    !blocked &&
    requestedOn &&
    requestedOn <= today &&
    email.trim().toLowerCase() === (preview.email ?? "").toLowerCase() &&
    (!preview.activePaidCycleEndsAtUtc || refund) &&
    (!late || delay.trim().length >= 10) &&
    confirmation === "EXCLUIR";

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy || !ready) return;
    const id = commandId ?? crypto.randomUUID();
    setCommandId(id);
    setBusy(true);
    setError("");
    try {
      const body: Record<string, unknown> = {
        commandId: id,
        requestedOn,
        emailConfirmation: email.trim(),
        paidCycleRefundHandled: refund,
      };
      if (late) body.delayReason = delay.trim();
      setResult(await api<ErasureResult>(base, json("POST", body)));
      setUncertain(false);
    } catch (e) {
      if (e instanceof ApiError && e.uncertain) {
        setUncertain(true);
        setError(uncertainMessage);
      } else {
        setCommandId(null);
        setError(message(e));
      }
    } finally {
      setBusy(false);
    }
  }

  async function verify() {
    if (!commandId) return;
    setBusy(true);
    try {
      const state = await api<CommandState>(`${base}/comandos/${commandId}`);
      if (state.state === "Erased" && state.result) {
        setResult(state.result);
        setError("");
      } else {
        // O pedido pode ainda estar em andamento: reenviar com a mesma chave é seguro e não repete a exclusão.
        setError(
          "A exclusão anterior ainda não aparece como concluída. Envie de novo: o mesmo pedido não é aplicado duas vezes.",
        );
      }
      setUncertain(false);
    } catch (e) {
      setError(message(e));
    } finally {
      setBusy(false);
    }
  }

  async function copy() {
    if (!result) return;
    try {
      await navigator.clipboard.writeText(replyText(result));
      setCopied(true);
    } catch {
      setCopied(false);
    }
  }

  return (
    <Modal
      title={`Excluir conta de ${account.nome}`}
      subtitle={account.email}
      close={() => close(Boolean(result))}
      busy={busy}
      wide
    >
      <div className="modal-body form-grid account-erasure">
        {!preview && !error ? <Spinner label="Consultando a conta…" /> : null}
        <ErrorBox>{error}</ErrorBox>
        {uncertain ? (
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={() => void verify()}
          >
            Conferir o envio anterior
          </button>
        ) : null}
        {result ? (
          <section className="form-grid" aria-label="Resumo da exclusão">
            <p role="status" className="notice">
              Conta excluída. Responda ao pedido pelo contato@atendaly.com com o
              texto abaixo.
            </p>
            <textarea
              readOnly
              rows={12}
              value={replyText(result)}
              aria-label="Resposta ao pedido"
            />
            <div className="row-actions">
              <button
                type="button"
                className="button secondary"
                onClick={() => void copy()}
              >
                {copied ? "Texto copiado" : "Copiar resposta"}
              </button>
              <button
                type="button"
                className="button primary"
                onClick={() => close(true)}
              >
                Concluir
              </button>
            </div>
          </section>
        ) : preview ? (
          <>
            {preview.erased ? (
              <p className="notice">Esta conta já foi excluída.</p>
            ) : preview.blockers.length ? (
              <section aria-label="O que impede a exclusão">
                <h3>Antes de excluir</h3>
                <ul className="erasure-blockers">
                  {preview.blockers.map((b) => (
                    <li key={b.code}>{b.message}</li>
                  ))}
                </ul>
              </section>
            ) : null}
            <div className="erasure-columns">
              <section aria-label="O que será apagado">
                <h3>Será apagado</h3>
                <ul>
                  {preview.deleted
                    .filter((x) => x.count > 0)
                    .map((x) => (
                      <li key={x.category}>
                        {label(x.category)}: <strong>{x.count}</strong>
                      </li>
                    ))}
                  <li>Nome, e-mail, telefone e senha da conta</li>
                </ul>
              </section>
              <section aria-label="O que fica guardado">
                <h3>Fica guardado por 5 anos</h3>
                <ul>
                  {preview.kept
                    .filter((x) => x.count > 0)
                    .map((x) => (
                      <li key={x.category}>
                        {label(x.category)}: <strong>{x.count}</strong>
                      </li>
                    ))}
                  <li>O registro deste pedido</li>
                </ul>
              </section>
            </div>
            {!blocked ? (
              <form className="form-grid" onSubmit={submit}>
                <label>
                  Data do pedido
                  <input
                    type="date"
                    required
                    max={today}
                    value={requestedOn}
                    onChange={(e) => setRequestedOn(e.target.value)}
                  />
                </label>
                {late ? (
                  <label>
                    Motivo do atraso (o prazo é de {WINDOW_DAYS} dias)
                    <textarea
                      required
                      minLength={10}
                      maxLength={500}
                      value={delay}
                      onChange={(e) => setDelay(e.target.value)}
                    />
                  </label>
                ) : null}
                <label>
                  E-mail da conta
                  <input
                    type="email"
                    required
                    autoComplete="off"
                    value={email}
                    placeholder="Digite o e-mail da conta"
                    onChange={(e) => setEmail(e.target.value)}
                  />
                </label>
                {preview.activePaidCycleEndsAtUtc ? (
                  <label className="checkbox-row">
                    <input
                      type="checkbox"
                      checked={refund}
                      onChange={(e) => setRefund(e.target.checked)}
                    />
                    A conta tem plano pago vigente. Já tratei a devolução
                    proporcional.
                  </label>
                ) : null}
                <label>
                  Digite EXCLUIR para confirmar
                  <input
                    required
                    autoComplete="off"
                    value={confirmation}
                    onChange={(e) => setConfirmation(e.target.value)}
                  />
                </label>
                <p className="hint">A exclusão não pode ser desfeita.</p>
                <button
                  className="button danger"
                  disabled={busy || uncertain || !ready}
                >
                  {busy ? "Excluindo…" : "Excluir conta"}
                </button>
              </form>
            ) : null}
          </>
        ) : null}
      </div>
    </Modal>
  );
}
