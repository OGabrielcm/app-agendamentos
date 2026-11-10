import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from "react";
import type { FormEvent, ReactNode } from "react";
import { json, message, type Api } from "../../shared/api";
import { Icon } from "../../shared/components/UI";

type Option = { id: string; nome: string; ultimoAtendimento: string | null };

type Reply = {
  resposta: string;
  ferramenta: string | null;
  situacao: string | null;
  erro: boolean;
  dados: { opcoes?: Option[] | null } | null;
  confirmacao: string | null;
  continuacao: string | null;
};

type Turn = {
  id: number;
  from: "you" | "assistant";
  text: string;
  error?: boolean;
  options?: Option[];
  confirmation?: string;
  continuation?: string;
  open?: boolean;
};

type Body = {
  mensagem?: string;
  confirmacao?: string;
  continuacao?: string;
  escolha?: string;
};

type Conversation = {
  turns: Turn[];
  busy: boolean;
  send: (text: string) => void;
  choose: (turn: Turn, option: Option) => void;
  confirm: (turn: Turn) => void;
  cancel: (turn: Turn) => void;
};

export const examples = [
  "Como foi meu balanço nos últimos 3 meses?",
  "Quem são meus clientes mais assíduos?",
  "Marcar corte para Ana amanhã às 14:00",
];

const ConversationContext = createContext<Conversation | null>(null);

export function AssistantProvider({
  api,
  children,
}: {
  api: Api;
  children: ReactNode;
}) {
  const [turns, setTurns] = useState<Turn[]>([]);
  const [busy, setBusy] = useState(false);
  const next = useRef(0);
  const sending = useRef(false);

  const close = useCallback((id: number) => {
    setTurns((all) =>
      all.map((turn) => (turn.id === id ? { ...turn, open: false } : turn)),
    );
  }, []);

  const post = useCallback(
    async (body: Body, shown: string | null, answered?: number) => {
      if (sending.current) return;
      sending.current = true;
      setBusy(true);
      if (answered !== undefined) close(answered);
      if (shown)
        setTurns((all) => [
          ...all,
          { id: next.current++, from: "you", text: shown },
        ]);
      try {
        const reply = await api<Reply>(
          "/api/v2/assistente/conversa",
          json("POST", body),
        );
        const options = reply.dados?.opcoes ?? undefined;
        setTurns((all) => [
          ...all,
          {
            id: next.current++,
            from: "assistant",
            text: reply.resposta,
            error: reply.erro,
            options: options && reply.continuacao ? options : undefined,
            confirmation: reply.confirmacao ?? undefined,
            continuation: reply.continuacao ?? undefined,
            open: Boolean(reply.confirmacao || reply.continuacao),
          },
        ]);
      } catch (error) {
        setTurns((all) => [
          ...all,
          {
            id: next.current++,
            from: "assistant",
            text: message(error),
            error: true,
          },
        ]);
      } finally {
        sending.current = false;
        setBusy(false);
      }
    },
    [api, close],
  );

  const value = useMemo<Conversation>(() => {
    const pending = [...turns]
      .reverse()
      .find((turn) => turn.from === "assistant" && turn.open);
    return {
      turns,
      busy,
      send: (text) => {
        const mensagem = text.trim();
        if (!mensagem) return;
        if (pending?.continuation)
          void post(
            { mensagem, continuacao: pending.continuation },
            mensagem,
            pending.id,
          );
        else void post({ mensagem }, mensagem, pending?.id);
      },
      choose: (turn, option) => {
        if (!turn.continuation) return;
        void post(
          { continuacao: turn.continuation, escolha: option.id },
          option.nome,
          turn.id,
        );
      },
      confirm: (turn) => {
        if (!turn.confirmation) return;
        void post({ confirmacao: turn.confirmation }, "Confirmar", turn.id);
      },
      cancel: (turn) => {
        close(turn.id);
        setTurns((all) => [
          ...all,
          { id: next.current++, from: "you", text: "Cancelar" },
          {
            id: next.current++,
            from: "assistant",
            text: "Tudo bem, nada foi marcado.",
          },
        ]);
      },
    };
  }, [turns, busy, post, close]);

  return (
    <ConversationContext.Provider value={value}>
      {children}
    </ConversationContext.Provider>
  );
}

function useConversation() {
  const value = useContext(ConversationContext);
  if (!value) throw new Error("AssistantProvider ausente.");
  return value;
}

export function AssistantChat({ compact = false }: { compact?: boolean }) {
  const { turns, busy, send, choose, confirm, cancel } = useConversation();
  const [text, setText] = useState("");
  const list = useRef<HTMLOListElement>(null);
  const input = useRef<HTMLInputElement>(null);
  const inputId = useId();

  useEffect(() => {
    const element = list.current;
    if (element) element.scrollTop = element.scrollHeight;
  }, [turns, busy]);

  function submit(event: FormEvent) {
    event.preventDefault();
    if (busy || !text.trim()) return;
    send(text);
    setText("");
    input.current?.focus();
  }

  return (
    <div className={compact ? "chat compact" : "chat"}>
      <ol className="chat-log" ref={list} aria-live="polite">
        <li className="chat-turn assistant">
          <p>
            Oi! Posso mostrar seu balanço, seus clientes mais assíduos ou
            preparar um atendimento para você confirmar.
          </p>
          {turns.length === 0 ? (
            <div className="chat-actions">
              {examples.map((example) => (
                <button
                  key={example}
                  type="button"
                  className="chat-chip"
                  disabled={busy}
                  onClick={() => send(example)}
                >
                  {example}
                </button>
              ))}
            </div>
          ) : null}
        </li>
        {turns.map((turn) => (
          <li
            key={turn.id}
            className={`chat-turn ${turn.from}${turn.error ? " error" : ""}`}
          >
            <span className="sr-only">
              {turn.from === "you" ? "Você:" : "Assistente:"}
            </span>
            <p>{turn.text}</p>
            {turn.open && turn.options?.length ? (
              <div className="chat-actions">
                {turn.options.map((option) => (
                  <button
                    key={option.id}
                    type="button"
                    className="chat-chip"
                    disabled={busy}
                    onClick={() => choose(turn, option)}
                  >
                    {option.nome}
                    {option.ultimoAtendimento ? (
                      <small>
                        último em {formatDate(option.ultimoAtendimento)}
                      </small>
                    ) : null}
                  </button>
                ))}
              </div>
            ) : null}
            {turn.open && turn.confirmation ? (
              <div className="chat-actions">
                <button
                  type="button"
                  className="button primary"
                  disabled={busy}
                  onClick={() => confirm(turn)}
                >
                  <Icon name="check" size={16} />
                  Confirmar
                </button>
                <button
                  type="button"
                  className="button secondary"
                  disabled={busy}
                  onClick={() => cancel(turn)}
                >
                  Cancelar
                </button>
              </div>
            ) : null}
          </li>
        ))}
        {busy ? (
          <li className="chat-turn assistant typing" role="status">
            <p>Pensando…</p>
          </li>
        ) : null}
      </ol>
      <form className="chat-form" onSubmit={submit}>
        <label htmlFor={inputId} className="sr-only">
          Mensagem para o assistente
        </label>
        <input
          id={inputId}
          ref={input}
          value={text}
          maxLength={500}
          autoComplete="off"
          placeholder="Escreva sua pergunta"
          onChange={(event) => setText(event.target.value)}
        />
        <button
          className="button primary"
          disabled={busy || !text.trim()}
          aria-label="Enviar"
        >
          <Icon name="arrow" size={17} />
        </button>
      </form>
    </div>
  );
}

function formatDate(value: string) {
  const [year, month, day] = value.split("-");
  return `${day}/${month}/${year}`;
}

export function AssistantPage() {
  return (
    <section className="page assistant-page" aria-labelledby="assistant-title">
      <header className="page-header">
        <div>
          <span className="eyebrow">ASSISTENTE</span>
          <h1 id="assistant-title">Converse com o Atendaly</h1>
          <p>Ele só lê os seus dados e nunca marca nada sem você confirmar.</p>
        </div>
      </header>
      <AssistantChat />
    </section>
  );
}

export function AssistantLauncher() {
  const [open, setOpen] = useState(false);
  const dialog = useRef<HTMLDialogElement>(null);
  const titleId = useId();

  useEffect(() => {
    const element = dialog.current;
    if (!element) return;
    if (open && !element.open) {
      element.showModal();
      element.querySelector<HTMLInputElement>("input")?.focus();
    }
    if (!open && element.open) element.close();
  }, [open]);

  return (
    <>
      <button
        type="button"
        className="assistant-fab"
        aria-label="Abrir assistente"
        aria-haspopup="dialog"
        onClick={() => setOpen(true)}
      >
        <Icon name="chat" size={22} />
      </button>
      <dialog
        ref={dialog}
        className="assistant-sheet"
        aria-labelledby={titleId}
        onCancel={(event) => {
          event.preventDefault();
          setOpen(false);
        }}
        onClick={(event) => {
          if (event.target === event.currentTarget) setOpen(false);
        }}
      >
        <header className="assistant-sheet-header">
          <span className="assistant-sheet-grip" aria-hidden="true" />
          <h2 id={titleId}>Assistente</h2>
          <a
            className="text-button"
            href="#/assistente"
            onClick={() => setOpen(false)}
          >
            Abrir em tela cheia
          </a>
          <button
            type="button"
            className="icon-button"
            aria-label="Fechar assistente"
            onClick={() => setOpen(false)}
          >
            <Icon name="close" />
          </button>
        </header>
        {open ? <AssistantChat compact /> : null}
      </dialog>
    </>
  );
}
