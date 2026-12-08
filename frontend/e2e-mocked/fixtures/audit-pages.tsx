import { StrictMode, Suspense, startTransition, use, useState } from "react";
import { createRoot } from "react-dom/client";
import { useAuditPages } from "../../src/shared/useAuditPages";

type AuditPage = { items: string[]; nextCursor: string | null };

const held = new Promise<never>(() => {});
const answers: ((page: AuditPage) => void)[] = [];
const harness = { held: 0 };
Object.assign(window, {
  harness,
  answerAudit: (items: string[]) =>
    answers.shift()?.({ items, nextCursor: null }),
});

function Audit({ scope }: { scope: string }) {
  const { page, busy, consult } = useAuditPages<AuditPage>([scope], {
    load: () => new Promise((resolve) => answers.push(resolve)),
    check: () => {},
    clears: () => false,
  });
  return (
    <section aria-label="Auditoria sintética">
      <button type="button" disabled={busy} onClick={() => void consult()}>
        Consultar auditoria
      </button>
      {busy ? <p role="status">Consultando registros…</p> : null}
      {page?.items.map((item) => (
        <article key={item}>{item}</article>
      ))}
    </section>
  );
}

function Hold({ scope }: { scope: string }) {
  if (scope === "inicial") return null;
  harness.held += 1;
  use(held);
  return null;
}

function Harness() {
  const [scope, setScope] = useState("inicial");
  return (
    <Suspense fallback={<p>Carregando</p>}>
      <Audit scope={scope} />
      <Hold scope={scope} />
      <button
        type="button"
        onClick={() => startTransition(() => setScope("descartado"))}
      >
        Trocar contexto
      </button>
    </Suspense>
  );
}

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <Harness />
  </StrictMode>,
);
