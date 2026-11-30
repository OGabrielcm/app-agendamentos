import { useEffect, useRef, useState } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { formatBrlCents } from "./financialTerms";
import {
  readPendingReceiptCommand,
  receiptBlockingLabel,
  receiptCommandStorageKey,
  receiptPayload,
  receiptPayloadHash,
  receiptReceiverLabels,
  validManualReceipt,
} from "./manualReceipts";
import type {
  ConfirmReceiptPayload,
  ManualReceipt,
  PendingReceiptCommand,
  ReceiptCommand,
  ReceiptPage,
  ReceiptPreview,
} from "./manualReceipts";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";
import { instantLabel } from "../../shared/time";

type Props = { api: Api; companyId?: string; actorId: string };

export default function ManualReceiptsPanel(props: Props) {
  return (
    <ReceiptWorkspace
      key={`${props.actorId}:${props.companyId || "personal"}`}
      {...props}
    />
  );
}

function ReceiptWorkspace({ api, companyId, actorId }: Props) {
  const storageKey = receiptCommandStorageKey(actorId);
  const [cursor, setCursor] = useState<string | null>(null);
  const query = new URLSearchParams({
    context: companyId ? "Company" : "Personal",
    limit: "50",
  });
  if (companyId) query.set("companyId", companyId);
  if (cursor) query.set("cursor", cursor);
  const page = useQuery<ReceiptPage>(
    `manual-receipts:${storageKey}:${companyId || "personal"}:${cursor || "first"}`,
    (signal) =>
      api(`/api/v2/financeiro/recebimentos/atendimentos?${query}`, { signal }),
  );
  const zone = useQuery<{ timeZoneId: string }>("receipt-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const zoneId =
    typeof zone.data?.timeZoneId === "string" ? zone.data.timeZoneId : "";
  const request = useRef<AbortController | null>(null);
  const running = useRef(false);
  const payload = useRef<ConfirmReceiptPayload | null>(null);
  const [pending, setPending] = useState<PendingReceiptCommand | null>(null);
  const [preview, setPreview] = useState<ReceiptPreview | null>(null);
  const [receiverKey, setReceiverKey] = useState("");
  const [result, setResult] = useState<ManualReceipt | null>(null);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [retryReady, setRetryReady] = useState(false);
  const [storageBlocked, setStorageBlocked] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const receiver = preview?.receivers.find(
    (item) => `${item.receiverKind}:${item.receiverUserId}` === receiverKey,
  );
  const canConfirm = Boolean(
    preview &&
      preview.status === "Pending" &&
      !preview.receipt &&
      preview.blockingReasons.length === 0 &&
      receiver?.canConfirm &&
      receiptPayload(preview, receiver, pending?.commandId || "preview"),
  );

  function begin() {
    if (running.current) return null;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    running.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    return controller;
  }

  function finish(controller: AbortController) {
    if (controller.signal.aborted) return;
    running.current = false;
    setBusy(false);
  }

  function complete(receipt: ManualReceipt, bookingId: string) {
    if (!validManualReceipt(receipt, bookingId))
      throw new Error("O resultado da confirmação não pôde ser conferido.");
    sessionStorage.removeItem(storageKey);
    payload.current = null;
    setPending(null);
    setUncertain(false);
    setRetryReady(false);
    setResult(receipt);
    setPreview(null);
    setDialogOpen(false);
    setNotice(
      "Recebimento manual declarado. A conclusão do atendimento permanece separada.",
    );
    page.reload();
  }

  async function reconcile(command: PendingReceiptCommand) {
    const controller = begin();
    if (!controller) return;
    setRetryReady(false);
    setUncertain(true);
    try {
      const current = await api<ReceiptCommand>(
        `/api/v2/financeiro/recebimentos/comandos/${command.commandId}`,
        { signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (current.commandId !== command.commandId)
        throw new Error(
          "O resultado consultado não corresponde à confirmação pendente.",
        );
      if (current.state === "Confirmed" && current.receipt) {
        if (
          current.receipt.bookingId !== command.bookingId ||
          current.receipt.receiverUserId !== actorId ||
          current.receipt.receiverKind !== command.receiverKind ||
          (payload.current !== null &&
            current.receipt.priceCents !== payload.current.expectedPriceCents)
        )
          throw new Error(
            "O resultado consultado não corresponde à confirmação pendente.",
          );
        complete(current.receipt, command.bookingId);
        return;
      }
      if (current.state !== "NotFound" || current.receipt !== null)
        throw new Error("O resultado da confirmação não pôde ser conferido.");
      const fresh = await api<ReceiptPreview>(
        `/api/v2/financeiro/atendimentos/${command.bookingId}/recebimento`,
        { signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (fresh.bookingId !== command.bookingId)
        throw new Error("A consulta não corresponde ao atendimento pendente.");
      if (fresh.receipt) {
        complete(fresh.receipt, command.bookingId);
        setNotice(
          "Este atendimento já possui uma declaração de recebimento. Confira o resultado consultado.",
        );
        return;
      }
      const chosen = fresh.receivers.find(
        (item) =>
          item.receiverKind === command.receiverKind &&
          item.receiverUserId === actorId,
      );
      const reconstructed = chosen
        ? receiptPayload(fresh, chosen, command.commandId)
        : null;
      if (
        !reconstructed ||
        (await receiptPayloadHash(command.bookingId, reconstructed)) !==
          command.payloadHash
      )
        throw new Error(
          "Os dados do atendimento mudaram. A confirmação anterior continua bloqueada; consulte novamente seu resultado.",
        );
      if (controller.signal.aborted) return;
      payload.current = reconstructed;
      setPreview(fresh);
      setReceiverKey(`${reconstructed.receiverKind}:${actorId}`);
      setUncertain(false);
      setRetryReady(true);
      setDialogOpen(true);
      setNotice(
        "Recebimento não encontrado. Confira os mesmos dados antes de reenviar a confirmação.",
      );
    } catch (cause) {
      if (!controller.signal.aborted) {
        setUncertain(true);
        setError(message(cause));
      }
    } finally {
      finish(controller);
    }
  }

  useEffect(() => {
    setBusy(false);
    setRetryReady(false);
    setError("");
    setNotice("");
    setPreview(null);
    setResult(null);
    setDialogOpen(false);
    setReceiverKey("");
    payload.current = null;
    try {
      const saved = readPendingReceiptCommand(storageKey);
      setPending(saved);
      setUncertain(Boolean(saved));
      setStorageBlocked(false);
      if (saved) void reconcile(saved);
    } catch (cause) {
      setStorageBlocked(true);
      setError(message(cause));
    }
    return () => {
      request.current?.abort();
      running.current = false;
    };
  }, [api, storageKey]);

  async function open(bookingId: string) {
    if (pending || storageBlocked) return;
    const controller = begin();
    if (!controller) return;
    setPreview(null);
    setReceiverKey("");
    setDialogOpen(true);
    try {
      const current = await api<ReceiptPreview>(
        `/api/v2/financeiro/atendimentos/${bookingId}/recebimento`,
        { signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (current.bookingId !== bookingId)
        throw new Error("A consulta não corresponde ao atendimento escolhido.");
      if (current.receipt && !validManualReceipt(current.receipt, bookingId))
        throw new Error("O resultado da confirmação não pôde ser conferido.");
      setPreview(current);
    } catch (cause) {
      if (!controller.signal.aborted) setError(message(cause));
    } finally {
      finish(controller);
    }
  }

  async function confirm() {
    if (
      !preview ||
      !receiver ||
      !canConfirm ||
      uncertain ||
      storageBlocked ||
      (pending && !retryReady)
    )
      return;
    const controller = begin();
    if (!controller) return;
    let submitted = false;
    try {
      const currentPayload = pending
        ? payload.current
        : receiptPayload(preview, receiver, crypto.randomUUID());
      if (!currentPayload)
        throw new Error("Os dados da confirmação não estão disponíveis.");
      const hash = await receiptPayloadHash(preview.bookingId, currentPayload);
      if (controller.signal.aborted) return;
      if (pending && pending.payloadHash !== hash)
        throw new Error(
          "Os dados da confirmação pendente mudaram; confira seu resultado.",
        );
      const command: PendingReceiptCommand = {
        commandId: currentPayload.commandId,
        bookingId: preview.bookingId,
        contextCompanyId: companyId || null,
        receiverKind: currentPayload.receiverKind,
        payloadHash: hash,
      };
      sessionStorage.setItem(storageKey, JSON.stringify(command));
      payload.current = currentPayload;
      setPending(command);
      setRetryReady(false);
      submitted = true;
      const receipt = await api<ManualReceipt>(
        `/api/v2/financeiro/atendimentos/${preview.bookingId}/recebimento`,
        { ...json("POST", currentPayload), signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (receipt.bookingId !== preview.bookingId)
        throw new Error(
          "O resultado não corresponde ao atendimento confirmado.",
        );
      if (
        receipt.receiverKind !== currentPayload.receiverKind ||
        receipt.receiverUserId !== currentPayload.receiverUserId ||
        receipt.priceCents !== currentPayload.expectedPriceCents
      )
        throw new Error(
          "O resultado não corresponde ao recebimento declarado.",
        );
      complete(receipt, preview.bookingId);
    } catch (cause) {
      if (controller.signal.aborted) return;
      if (
        submitted &&
        !pending &&
        cause instanceof ApiError &&
        !cause.uncertain
      ) {
        sessionStorage.removeItem(storageKey);
        payload.current = null;
        setPending(null);
        setUncertain(false);
        setRetryReady(false);
        setPreview(null);
        setReceiverKey("");
        setDialogOpen(false);
        page.reload();
      } else {
        setUncertain(submitted || Boolean(pending));
      }
      setError(
        submitted && (!(cause instanceof ApiError) || cause.uncertain)
          ? uncertainMessage
          : message(cause),
      );
    } finally {
      finish(controller);
    }
  }

  function close() {
    if (busy) return;
    request.current?.abort();
    setDialogOpen(false);
    if (!pending) {
      setPreview(null);
      setReceiverKey("");
      setError("");
    }
  }

  return (
    <section className="panel access-panel" aria-label="Recebimentos manuais">
      <h2>Recebimentos manuais</h2>
      <p>
        Declare somente o valor integral que você recebeu depois do atendimento
        concluído. A declaração manual registra o recebimento separadamente da
        conclusão.
      </p>
      <p>
        {companyId
          ? "Este contexto mostra os atendimentos originados nesta empresa."
          : "Seus atendimentos particulares e empresariais de origem comprovada."}
      </p>
      <button
        className="button"
        type="button"
        disabled={busy}
        onClick={() => {
          setCursor(null);
          page.reload();
        }}
      >
        Atualizar atendimentos para recebimento
      </button>
      {pending ? (
        <div className="notice" role="status">
          <p>
            Uma confirmação aguarda conferência. Novas declarações ficam
            bloqueadas até consultar o resultado.
          </p>
          {pending.contextCompanyId !== (companyId || null) ? (
            <p>Esta confirmação foi iniciada em outra atuação.</p>
          ) : null}
          <button
            className="button"
            type="button"
            disabled={busy}
            onClick={() => void reconcile(pending)}
          >
            {busy
              ? "Conferindo resultado…"
              : "Conferir resultado antes de repetir"}
          </button>
        </div>
      ) : null}
      {!dialogOpen ? <ErrorBox>{error}</ErrorBox> : null}
      {!dialogOpen && notice ? <p role="status">{notice}</p> : null}
      {result ? <ReceiptResult receipt={result} zoneId={zoneId} /> : null}
      {page.loading || zone.loading ? (
        <Spinner label="Consultando atendimentos para recebimento…" />
      ) : page.error || zone.error ? (
        <ErrorBox retry={page.error ? page.reload : zone.reload}>
          {page.error || zone.error}
        </ErrorBox>
      ) : page.data ? (
        <>
          {page.data.items.map((item) => (
            <article
              className="invitation-card"
              key={item.bookingId}
              aria-label={`Recebimento de ${item.customerName}`}
            >
              <h3>{item.customerName}</h3>
              <p>{item.serviceName} · Atendimento concluído</p>
              <p>
                Recebimento:{" "}
                {item.receipt
                  ? "declarado manualmente"
                  : "pendente de declaração"}
                .
              </p>
              <button
                className="button"
                type="button"
                disabled={busy || Boolean(pending) || storageBlocked}
                onClick={() => void open(item.bookingId)}
              >
                Consultar recebimento
              </button>
            </article>
          ))}
          {!page.data.items.length ? (
            <p>Nenhum atendimento concluído disponível neste contexto.</p>
          ) : null}
          {page.data.nextCursor ? (
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setCursor(page.data!.nextCursor)}
            >
              Próxima página de atendimentos
            </button>
          ) : null}
          {cursor ? (
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setCursor(null)}
            >
              Primeira página de atendimentos
            </button>
          ) : null}
        </>
      ) : null}
      {dialogOpen ? (
        <Modal title="Confirmar recebimento manual" close={close} busy={busy}>
          <div className="modal-body">
            {busy && !preview ? (
              <Spinner label="Consultando recebimento…" />
            ) : null}
            {preview ? (
              <>
                <p>
                  Cliente: <strong>{preview.customerName}</strong>.
                </p>
                <p>
                  Serviço: <strong>{preview.serviceName}</strong>.
                </p>
                <p>
                  {preview.priceCents === null
                    ? "Preço capturado não comprovado."
                    : `Valor integral capturado: ${formatBrlCents(preview.priceCents)}.`}
                </p>
                <p>Profissional: {preview.professionalName}.</p>
                {preview.receipt ? (
                  <ReceiptResult receipt={preview.receipt} zoneId={zoneId} />
                ) : (
                  <>
                    <label>
                      Quem recebeu e onde
                      <select
                        value={receiverKey}
                        disabled={busy || Boolean(pending)}
                        onChange={(event) => setReceiverKey(event.target.value)}
                      >
                        <option value="">
                          Selecione o recebedor e a modalidade
                        </option>
                        {preview.receivers.map((item) => (
                          <option
                            key={`${item.receiverKind}:${item.receiverUserId}`}
                            value={`${item.receiverKind}:${item.receiverUserId}`}
                          >
                            {item.receiverName} ·{" "}
                            {receiptReceiverLabels[item.receiverKind]}
                          </option>
                        ))}
                      </select>
                    </label>
                    {receiver ? (
                      <p>
                        Recebedor: <strong>{receiver.receiverName}</strong> ·{" "}
                        {receiptReceiverLabels[receiver.receiverKind]}.
                      </p>
                    ) : null}
                    <BlockingReasons
                      reasons={[
                        ...preview.blockingReasons,
                        ...(receiver?.blockingReasons || []),
                      ]}
                    />
                    <p>
                      Confirme somente se você recebeu todo o valor mostrado.
                      Esta ação declara um recebimento manual.
                    </p>
                  </>
                )}
              </>
            ) : null}
            <ErrorBox>{error}</ErrorBox>
            {notice ? <p role="status">{notice}</p> : null}
            {pending && uncertain ? (
              <button
                className="button"
                type="button"
                disabled={busy}
                onClick={() => void reconcile(pending)}
              >
                Conferir resultado antes de repetir
              </button>
            ) : null}
          </div>
          <footer className="modal-footer">
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={close}
            >
              Voltar
            </button>
            {preview && !preview.receipt ? (
              <button
                className="button primary"
                type="button"
                disabled={
                  busy ||
                  !canConfirm ||
                  uncertain ||
                  storageBlocked ||
                  (Boolean(pending) && !retryReady)
                }
                onClick={() => void confirm()}
              >
                {busy
                  ? "Confirmando…"
                  : retryReady
                    ? "Reenviar a mesma confirmação"
                    : "Confirmar que recebi o valor integral"}
              </button>
            ) : null}
          </footer>
        </Modal>
      ) : null}
    </section>
  );
}

function BlockingReasons({ reasons }: { reasons: string[] }) {
  const unique = Array.from(new Set(reasons));
  return unique.length ? (
    <ul className="notice">
      {unique.map((reason) => (
        <li key={reason}>{receiptBlockingLabel(reason)}</li>
      ))}
    </ul>
  ) : null;
}

function ReceiptResult({
  receipt,
  zoneId,
}: {
  receipt: ManualReceipt;
  zoneId: string;
}) {
  return (
    <div className="invitation-card" role="status">
      <h3>Recebimento manual declarado</h3>
      <p>Valor recebido: {formatBrlCents(receipt.priceCents)}.</p>
      <p>
        Declarado por {receipt.receiverName} ·{" "}
        {receiptReceiverLabels[receipt.receiverKind]}.
      </p>
      {zoneId ? (
        <p>
          Registrado em {instantLabel(receipt.confirmedAtUtc, zoneId)} (fuso{" "}
          {zoneId}).
        </p>
      ) : null}
    </div>
  );
}
