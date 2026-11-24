import { useEffect, useId, useRef } from "react";
import type { ReactNode } from "react";
export function Icon({
  name,
  size = 20,
}: {
  name:
    | "calendar"
    | "users"
    | "work"
    | "service"
    | "clock"
    | "plus"
    | "arrow"
    | "exit"
    | "check"
    | "search"
    | "close"
    | "edit"
    | "chat"
    | "lock"
    | "eye"
    | "eyeOff"
    | "circle"
    | "mail"
    | "back";
  size?: number;
}) {
  const paths = {
    calendar:
      "M8 2v4m8-4v4M3 10h18M5 4h14a2 2 0 0 1 2 2v14H3V6a2 2 0 0 1 2-2zm3 10h2m4 0h2m-8 4h2",
    users:
      "M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2m20 0v-2a4 4 0 0 0-3-3.87M13 3.13a4 4 0 0 1 0 7.75M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0",
    work: "M8 6V3h8v3M3 7h18v14H3V7zm0 6h18m-11-2v4h4v-4",
    service: "m12 3 9 5-9 5-9-5 9-5zm-9 9 9 5 9-5m-18 5 9 5 9-5",
    clock: "M12 8v5l3 2m6-3a9 9 0 1 1-18 0 9 9 0 0 1 18 0",
    plus: "M12 5v14M5 12h14",
    arrow: "m9 5 7 7-7 7",
    back: "m15 5-7 7 7 7",
    exit: "M9 3H3v18h6m5-14 5 5-5 5m-7-5h12",
    check: "m5 12 4 4L19 6",
    search: "m21 21-5-5m2-6a8 8 0 1 1-16 0 8 8 0 0 1 16 0",
    close: "m6 6 12 12M6 18 18 6",
    mail: "M3 5h18v14H3V5zm0 0 9 7 9-7",
    edit: "M4 20h4L19 9l-4-4L4 16z",
    chat: "M4 20l1.3-3.9A8 8 0 1 1 8 19.1z",
    lock: "M5 11h14v10H5zm3 0V7a4 4 0 0 1 8 0v4",
    eye: "M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12zm13 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0",
    eyeOff:
      "m3 3 18 18M10.6 5.1Q11.3 5 12 5c6.5 0 10 7 10 7a17 17 0 0 1-3.2 4.2M6.6 6.6C3.9 8.4 2 12 2 12s3.5 7 10 7c1.7 0 3.3-.5 4.6-1.2M9.9 9.9a3 3 0 0 0 4.2 4.2",
    circle: "M12 4a8 8 0 1 1 0 16 8 8 0 0 1 0-16",
  };
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d={paths[name]} />
    </svg>
  );
}
export function Brand() {
  return (
    <div className="brand">
      <span className="brand-mark">
        a<span>·</span>
      </span>
      <span>
        atendaly<small>gestão de atendimentos</small>
      </span>
    </div>
  );
}
export function Spinner({ label = "Carregando dados…" }: { label?: string }) {
  return (
    <div className="loading" role="status">
      <span className="spinner" />
      {label}
    </div>
  );
}
export function ErrorBox({
  children,
  retry,
}: {
  children?: ReactNode;
  retry?: () => void;
}) {
  if (!children) return null;
  return (
    <div role="alert" className="error-box">
      <span>{children}</span>
      {retry ? (
        <button type="button" onClick={retry}>
          Tentar novamente
        </button>
      ) : null}
    </div>
  );
}
export function Empty({
  title,
  children,
  action,
}: {
  title: string;
  children: ReactNode;
  action?: ReactNode;
}) {
  return (
    <div className="empty">
      <span className="empty-icon">
        <Icon name="calendar" size={32} />
      </span>
      <h3>{title}</h3>
      <p>{children}</p>
      {action}
    </div>
  );
}
export function Modal({
  title,
  subtitle,
  children,
  close,
  busy = false,
  wide = false,
  side = false,
}: {
  title: string;
  subtitle?: string;
  children: ReactNode;
  close: () => void;
  busy?: boolean;
  wide?: boolean;
  side?: boolean;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const id = useId();
  useEffect(() => {
    const dialog = ref.current!;
    dialog.showModal();
    const initial =
      dialog.querySelector<HTMLElement>(
        'input:not([type="checkbox"]), select, textarea',
      ) ?? dialog.querySelector<HTMLElement>('input[type="checkbox"]');
    initial?.focus();
    return () => dialog.close();
  }, []);
  return (
    <dialog
      ref={ref}
      className={side ? "modal side" : wide ? "modal wide" : "modal"}
      aria-labelledby={id}
      onCancel={(event) => {
        event.preventDefault();
        if (!busy) close();
      }}
    >
      <header className="modal-header">
        <div>
          <h2 id={id}>{title}</h2>
          {subtitle ? <p>{subtitle}</p> : null}
        </div>
        <button
          type="button"
          aria-label="Fechar"
          className="icon-button"
          onClick={close}
          disabled={busy}
        >
          <Icon name="close" />
        </button>
      </header>
      {children}
    </dialog>
  );
}
export function Confirm({
  title,
  text,
  action,
  close,
  confirm,
  busy,
  error,
  disabled = false,
}: {
  title: string;
  text: string;
  action: string;
  close: () => void;
  confirm: () => void;
  busy: boolean;
  error?: string;
  disabled?: boolean;
}) {
  return (
    <Modal title={title} close={close} busy={busy}>
      <div className="modal-body">
        <p>{text}</p>
        <ErrorBox>{error}</ErrorBox>
      </div>
      <footer className="modal-footer">
        <button
          type="button"
          className="button secondary"
          onClick={close}
          disabled={busy}
        >
          Voltar
        </button>
        <button
          type="button"
          className="button danger"
          onClick={confirm}
          disabled={busy || disabled}
        >
          {busy ? "Salvando…" : action}
        </button>
      </footer>
    </Modal>
  );
}
