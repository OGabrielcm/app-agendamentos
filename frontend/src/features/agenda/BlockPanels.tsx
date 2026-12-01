import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import { ApiError, json } from "../../shared/api";
import { ErrorBox, Modal } from "../../shared/components/UI";
import { clock, shortDay } from "../../shared/time";
import type { TimeBlock } from "./agendaModel";
import { blocksPath, minutes, quarterSteps } from "./agendaModel";
import { failure, overlaps, useDay } from "./slotModel";
import { CheckBox } from "./SlotControls";
import type { Check } from "./slotModel";

const reasons = ["Almoço", "Pessoal", "Curso", "Folga"];

export function BlockPanel({
  api,
  initialDate,
  block,
  current,
  isPast,
  close,
  done,
  changed,
}: {
  api: Api;
  initialDate: string;
  block?: TimeBlock;
  current: string;
  isPast: (date: string, time: string) => boolean;
  close: () => void;
  done: (block: TimeBlock) => void;
  changed?: () => void;
}) {
  const [date, setDate] = useState(initialDate);
  const [start, setStart] = useState(block ? clock(block.startTime) : "12:00");
  const [end, setEnd] = useState(block ? clock(block.endTime) : "13:00");
  const [reason, setReason] = useState(block?.reason ?? reasons[0]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [target, setTarget] = useState(block);
  const [leftover, setLeftover] = useState<TimeBlock>();
  const day = useDay(api, date);
  const check: Check = (() => {
    if (!date || !/^\d{2}:\d{2}$/.test(start) || !/^\d{2}:\d{2}$/.test(end))
      return null;
    if (end <= start)
      return { kind: "stop", text: "O fim precisa ser depois do início." };
    if (!reason.trim())
      return { kind: "stop", text: "Escreva o motivo do bloqueio." };
    if (isPast(date, start))
      return { kind: "stop", text: "Esse horário já passou." };
    const taken = (day.data?.bookings ?? []).filter((item) =>
      overlaps(minutes(start), minutes(end), item),
    );
    if (taken.length)
      return {
        kind: "stop",
        text: `Há atendimentos nesse intervalo: ${taken
          .map((item) => `${item.customerName} às ${clock(item.startTime)}`)
          .join(", ")}. Remarque antes de bloquear.`,
      };
    if (
      (day.data?.blocks ?? []).some(
        (item) =>
          item.id !== target?.id &&
          item.id !== leftover?.id &&
          overlaps(minutes(start), minutes(end), item),
      )
    )
      return { kind: "stop", text: "Já existe um bloqueio nesse intervalo." };
    return null;
  })();

  const create = (value: {
    date: string;
    startTime: string;
    endTime: string;
    reason: string;
  }) => api<TimeBlock>(blocksPath, json("POST", value));

  async function replace(old: TimeBlock) {
    const next = {
      date,
      startTime: start,
      endTime: end,
      reason: reason.trim(),
    };
    if (old.date !== date || !overlaps(minutes(start), minutes(end), old)) {
      const created = await create(next);
      try {
        await api(`${blocksPath}/${old.id}`, json("DELETE"));
      } catch {
        setTarget(created);
        setLeftover(old);
        changed?.();
        day.reload();
        setError(
          "O novo horário foi bloqueado, mas o bloqueio antigo continua. Remova-o pela agenda.",
        );
        return;
      }
      return done(created);
    }
    await api(`${blocksPath}/${old.id}`, json("DELETE"));
    try {
      done(await create(next));
    } catch (cause) {
      try {
        setTarget(
          await create({
            date: old.date,
            startTime: clock(old.startTime),
            endTime: clock(old.endTime),
            reason: old.reason,
          }),
        );
        setError(`${failure(cause)} O bloqueio anterior foi mantido.`);
      } catch {
        setTarget(undefined);
        setError(
          `${failure(cause)} Não foi possível manter o bloqueio anterior (${clock(old.startTime)}–${clock(old.endTime)}). Bloqueie esse horário de novo.`,
        );
      }
      changed?.();
      day.reload();
    }
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!check && date && day.data) {
      setBusy(true);
      setError("");
      try {
        if (leftover) {
          await api(`${blocksPath}/${leftover.id}`, json("DELETE")).catch(
            (cause) => {
              if (!(cause instanceof ApiError && cause.status === 404))
                throw cause;
            },
          );
          setLeftover(undefined);
          changed?.();
        }
        if (
          target &&
          target.date === date &&
          clock(target.startTime) === start &&
          clock(target.endTime) === end &&
          target.reason === reason.trim()
        )
          done(target);
        else if (target) await replace(target);
        else
          done(
            await create({
              date,
              startTime: start,
              endTime: end,
              reason: reason.trim(),
            }),
          );
      } catch (cause) {
        setError(failure(cause));
        day.reload();
      } finally {
        setBusy(false);
      }
    }
  }

  return (
    <Modal
      side
      title={target ? "Editar bloqueio" : "Bloquear horário"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body ag-form"
        onSubmit={(event) => void save(event)}
        noValidate
      >
        <label>
          Dia
          <input
            type="date"
            min={current}
            value={date}
            onChange={(event) => setDate(event.target.value)}
          />
        </label>
        <div className="ag-form-row">
          <label>
            Início
            <select
              value={start}
              onChange={(event) => setStart(event.target.value)}
            >
              {quarterSteps.map((step) => (
                <option key={step}>{step}</option>
              ))}
            </select>
          </label>
          <label>
            Fim
            <select
              value={end}
              onChange={(event) => setEnd(event.target.value)}
            >
              {quarterSteps.map((step) => (
                <option key={step}>{step}</option>
              ))}
            </select>
          </label>
        </div>
        <label>
          Motivo
          <input
            value={reason}
            maxLength={60}
            placeholder="Ex.: Almoço, consulta médica, viagem"
            onChange={(event) => setReason(event.target.value)}
          />
        </label>
        <div
          className="acc-suggestions"
          role="group"
          aria-label="Sugestões de motivo"
        >
          {reasons.map((item) => (
            <button
              key={item}
              type="button"
              aria-pressed={reason.trim() === item}
              onClick={() => setReason(item)}
            >
              {item}
            </button>
          ))}
        </div>
        <p className="ag-help">
          Ninguém consegue agendar neste horário enquanto o bloqueio existir.
        </p>
        <CheckBox check={check} />
        <ErrorBox retry={day.reload}>{day.error}</ErrorBox>
        <ErrorBox>{error}</ErrorBox>
        <div className="ag-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button
            className="button primary"
            disabled={busy || !!check || !day.data}
          >
            {busy
              ? target
                ? "Salvando…"
                : "Bloqueando…"
              : target
                ? "Salvar"
                : "Bloquear"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function BlockDetail({
  api,
  block,
  close,
  done,
  edit,
}: {
  api: Api;
  block: TimeBlock;
  close: () => void;
  done: () => void;
  edit?: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function remove() {
    setBusy(true);
    setError("");
    try {
      await api(`${blocksPath}/${block.id}`, json("DELETE"));
      done();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal side title={block.reason} close={close} busy={busy}>
      <div className="modal-body ag-detail">
        <dl className="ag-kv">
          <div>
            <dt>Dia</dt>
            <dd>{shortDay(block.date)}</dd>
          </div>
          <div>
            <dt>Horário</dt>
            <dd>
              {clock(block.startTime)}–{clock(block.endTime)}
            </dd>
          </div>
        </dl>
        <p className="ag-help">
          Ninguém consegue agendar neste horário enquanto o bloqueio existir.
        </p>
        <ErrorBox>{error}</ErrorBox>
        {edit ? (
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={edit}
          >
            Editar bloqueio
          </button>
        ) : null}
        <button
          type="button"
          className="button secondary danger-text"
          disabled={busy}
          onClick={() => void remove()}
        >
          {busy ? "Removendo…" : "Remover bloqueio"}
        </button>
      </div>
    </Modal>
  );
}
