import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import { ErrorBox, Modal } from "../../shared/components/UI";
import { centsInput, centsLabel } from "../../shared/format";
import { digits } from "../../shared/phone";
import {
  chargeMessage,
  copyText,
  methodLabel,
  methods,
  reasonText,
  financeShortDay,
} from "./financeModel";
import type { Item, Preview } from "./financeModel";

export default function PaymentPanel({
  api,
  actorId,
  items,
  initialId,
  pixKey,
  close,
  done,
  failed,
}: {
  api: Api;
  actorId: string;
  items: Item[];
  initialId: string;
  pixKey: string | null;
  close: () => void;
  done: (text: string) => void;
  failed: () => void;
}) {
  const [bookingId, setBookingId] = useState(initialId);
  const [method, setMethod] = useState("Pix");
  const [discount, setDiscount] = useState(0);
  const [given, setGiven] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [copied, setCopied] = useState("");
  const found = items.find((entry) => entry.bookingId === bookingId);
  const lastItem = useRef(found ?? items[0]);
  if (found) lastItem.current = found;
  const item = found ?? lastItem.current;
  const options = found ? items : [item, ...items];
  const price = item.priceCents ?? 0;
  const total = price - discount;
  const change = given - total;
  useEffect(() => {
    setDiscount(0);
    setGiven(0);
    setError("");
    setCopied("");
  }, [bookingId]);

  async function confirm(event: FormEvent) {
    event.preventDefault();
    if (item.priceCents === null) {
      setError(reasonText.FINANCIAL_SNAPSHOT_REQUIRED);
      return;
    }
    if (price === 0) {
      setError(reasonText.ZERO_PRICE_DECISION_PENDING);
      return;
    }
    if (discount >= price) {
      setError("O desconto precisa ser menor que o valor do serviço.");
      return;
    }
    if (method === "Dinheiro" && given > 0 && given < total) {
      setError("O valor recebido em dinheiro é menor que o total.");
      return;
    }
    setBusy(true);
    setError("");
    const commandId = crypto.randomUUID();
    try {
      if (item.status === "Agendado")
        await api(
          `/api/v2/particular/agendamentos/${item.bookingId}/concluir`,
          json("PUT"),
        );
      const preview = await api<Preview>(
        `/api/v2/financeiro/atendimentos/${item.bookingId}/recebimento`,
      );
      const receiver = preview.receivers.find(
        (entry) => entry.receiverKind === "Personal",
      );
      if (!receiver?.canConfirm) {
        const reasons = [
          ...(receiver?.blockingReasons ?? []),
          ...preview.blockingReasons,
        ];
        setError(
          reasons.map((reason) => reasonText[reason] ?? reason).join(" ") ||
            "Não é possível registrar este pagamento agora.",
        );
        failed();
        return;
      }
      if (preview.priceCents !== price) {
        setError(
          preview.priceCents === null
            ? reasonText.FINANCIAL_SNAPSHOT_REQUIRED
            : `O valor deste atendimento mudou para ${centsLabel(preview.priceCents)}. Confira o total e confirme de novo.`,
        );
        failed();
        return;
      }
      await api(
        `/api/v2/financeiro/atendimentos/${item.bookingId}/recebimento`,
        json("POST", {
          commandId,
          receiverKind: "Personal",
          receiverUserId: actorId,
          expectedPriceCents: preview.priceCents,
          expectedCustomerId: preview.customerId,
          expectedCustomerName: preview.customerName,
          expectedServiceId: preview.serviceId,
          expectedServiceName: preview.serviceName,
          paymentMethod: method,
          discountCents: discount,
        }),
      );
      done(
        `Pagamento de ${item.customerName} registrado: ${centsLabel(total)} no ${methodLabel(method)}.`,
      );
    } catch (cause) {
      if (cause instanceof ApiError && cause.uncertain) {
        try {
          const result = await api<{ state: string }>(
            `/api/v2/financeiro/recebimentos/comandos/${commandId}`,
          );
          if (result.state === "Confirmed") {
            done(
              `Pagamento de ${item.customerName} registrado: ${centsLabel(total)} no ${methodLabel(method)}.`,
            );
            return;
          }
        } catch {
          /* A consulta do comando também falhou; o aviso abaixo orienta conferir. */
        }
        setError(uncertainMessage);
      } else setError(message(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  async function copy(text: string, ok: string) {
    setCopied((await copyText(text)) ? ok : `Não deu para copiar: ${text}`);
  }

  return (
    <Modal side title="Registrar pagamento" close={close} busy={busy}>
      <form
        className="modal-body fin-form"
        noValidate
        onSubmit={(e) => void confirm(e)}
      >
        <label className="fin-field">
          Atendimento
          <select
            value={item.bookingId}
            onChange={(event) => setBookingId(event.target.value)}
          >
            {options.map((entry) => (
              <option key={entry.bookingId} value={entry.bookingId}>
                {entry.customerName} · {entry.serviceName} ·{" "}
                {financeShortDay(entry.date)}
                {entry.status === "Agendado" ? " · ainda não concluído" : ""}
              </option>
            ))}
          </select>
          <span className="fin-help">
            {item.status === "Agendado"
              ? "Ao confirmar, o atendimento também é marcado como concluído."
              : "Só aparecem atendimentos finalizados sem pagamento."}
          </span>
        </label>
        <fieldset className="fin-field">
          <legend>Forma de pagamento</legend>
          <div className="fin-methods">
            {methods
              .filter((entry) => entry.key !== "NaoInformado")
              .map((entry) => (
                <button
                  key={entry.key}
                  type="button"
                  aria-pressed={method === entry.key}
                  onClick={() => setMethod(entry.key)}
                >
                  <i style={{ background: entry.color }} />
                  {entry.label}
                </button>
              ))}
          </div>
        </fieldset>
        <label className="fin-field">
          Desconto (opcional)
          <span className="fin-money">
            <span aria-hidden="true">R$</span>
            <input
              inputMode="numeric"
              placeholder="0,00"
              value={centsInput(discount)}
              onChange={(event) =>
                setDiscount(Number(digits(event.target.value) || "0"))
              }
            />
          </span>
        </label>
        {method === "Pix" ? (
          <div className="fin-pix">
            {pixKey ? (
              <>
                <span>Envie a chave Pix ao cliente:</span>
                <code>{pixKey}</code>
                <div>
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() => void copy(pixKey, "Chave Pix copiada.")}
                  >
                    Copiar chave
                  </button>
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() =>
                      void copy(
                        chargeMessage({ ...item, amountCents: total }, pixKey),
                        "Mensagem de cobrança copiada.",
                      )
                    }
                  >
                    Copiar mensagem de cobrança
                  </button>
                </div>
              </>
            ) : (
              <span>
                Você ainda não tem chave Pix.{" "}
                <a href="#/conta?aba=pagamentos">Cadastre em Minha conta</a>.
              </span>
            )}
            {copied ? <small role="status">{copied}</small> : null}
          </div>
        ) : null}
        {method === "Dinheiro" ? (
          <label className="fin-field">
            Valor recebido em dinheiro
            <span className="fin-money">
              <span aria-hidden="true">R$</span>
              <input
                inputMode="numeric"
                placeholder="0,00"
                value={centsInput(given)}
                onChange={(event) =>
                  setGiven(Number(digits(event.target.value) || "0"))
                }
              />
            </span>
            {given ? (
              <span className={change >= 0 ? "fin-change" : "fin-change neg"}>
                {change >= 0
                  ? `Troco: ${centsLabel(change)}`
                  : `Faltam ${centsLabel(-change)}`}
              </span>
            ) : null}
          </label>
        ) : null}
        <div className="fin-sum">
          <div>
            <span>Serviço</span>
            <span>
              {item.priceCents === null ? "Sem preço" : centsLabel(price)}
            </span>
          </div>
          <div>
            <span>Desconto</span>
            <span>− {centsLabel(discount)}</span>
          </div>
          <div className="fin-total">
            <span>Total recebido</span>
            <span>{centsLabel(Math.max(total, 0))}</span>
          </div>
        </div>
        <ErrorBox>{error}</ErrorBox>
        <div className="fin-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy || !found}>
            {busy ? "Registrando…" : "Confirmar pagamento"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
