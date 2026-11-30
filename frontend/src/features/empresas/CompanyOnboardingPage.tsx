import { useEffect, useState } from "react";
import { json, makeApi, message } from "../../shared/api";
import { Brand, ErrorBox, Spinner } from "../../shared/components/UI";
import { clock } from "../../shared/time";

type Preview = {
  companyName: string;
  inviteeName: string;
  email: string;
  role: string;
  timeZoneId: string;
  expiresAtUtc: string;
  periods: {
    dayOfWeek: number;
    startsAt: string;
    endsAt: string;
    spaceName: string;
  }[];
};
const days = [
  "Domingo",
  "Segunda-feira",
  "Terça-feira",
  "Quarta-feira",
  "Quinta-feira",
  "Sexta-feira",
  "Sábado",
];
const api = makeApi(null);

export default function CompanyOnboardingPage() {
  const [token] = useState(
    () =>
      new URLSearchParams(window.location.hash.split("?")[1] || "").get(
        "token",
      ) || "",
  );
  const [preview, setPreview] = useState<Preview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!/^[a-f0-9]{64}$/i.test(token)) {
      setError("O link está incompleto ou inválido. Solicite outro à empresa.");
      setLoading(false);
      return;
    }
    const abort = new AbortController();
    void api<Preview>("/api/v2/convites-empresa/entrada/consultar", {
      ...json("POST", { token }),
      signal: abort.signal,
    })
      .then((result) => {
        if (!abort.signal.aborted) setPreview(result);
      })
      .catch((cause) => {
        if (!abort.signal.aborted) setError(message(cause));
      })
      .finally(() => {
        if (!abort.signal.aborted) setLoading(false);
      });
    return () => abort.abort();
  }, [token]);

  return (
    <main className="access-page">
      <div className="access-brand">
        <Brand />
      </div>
      <section className="panel access-panel">
        <h1>Convite para a empresa</h1>
        {loading ? <Spinner /> : <ErrorBox>{error}</ErrorBox>}
        {preview ? (
          <>
            <p>
              <strong>{preview.companyName}</strong> convidou{" "}
              {preview.inviteeName} ({preview.email}) para atuar como{" "}
              {preview.role === "Profissional" ? "profissional" : "atendente"}.
            </p>
            {preview.periods.length ? (
              <>
                <p>Períodos propostos no fuso {preview.timeZoneId}:</p>
                <ul>
                  {preview.periods.map((period, index) => (
                    <li key={index}>
                      {period.spaceName} · {days[period.dayOfWeek]} ·{" "}
                      {clock(period.startsAt)}–{clock(period.endsAt)}
                    </li>
                  ))}
                </ul>
              </>
            ) : (
              <p>Função de atendente, sem período de espaço reservado.</p>
            )}
            <p className="hint">
              Convite válido até{" "}
              {new Date(preview.expiresAtUtc).toLocaleString("pt-BR")}.
            </p>
            <p>
              Criar a conta é gratuito e não aceita o vínculo automaticamente.
              Depois de entrar, abra Empresas → Convites recebidos para aceitar
              ou recusar.
            </p>
            <p>
              Se o nome ou e-mail acima não for seu, não defina uma senha; avise
              a empresa.
            </p>
            <button
              className="button primary"
              type="button"
              onClick={() => {
                window.location.hash = `#/ativar?token=${encodeURIComponent(token)}&source=company`;
              }}
            >
              Conferi o convite · definir senha
            </button>
          </>
        ) : null}
      </section>
    </main>
  );
}
