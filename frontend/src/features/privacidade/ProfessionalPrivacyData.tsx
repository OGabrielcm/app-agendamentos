import { useEffect, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";
import PersonalDataExport from "./PersonalDataExport";
import PrivacyInventoryPreview from "./PrivacyInventoryPreview";
import PersonalAudit from "./PersonalAudit";

type Export = {
  profile: { nome: string; email: string | null; phoneNumber?: string };
  customers: {
    id: string;
    name: string;
    email: string;
    mobile: string;
    active: boolean;
  }[];
  services: {
    id: string;
    name: string;
    durationMinutes: number;
    price: number;
    active: boolean;
  }[];
  bookings: {
    id: string;
    customerId: string;
    serviceName: string;
    price: number;
    date: string;
    startTime: string;
    status: string;
  }[];
};

const statusText: Record<string, string> = {
  Agendado: "Agendado",
  Concluido: "Finalizado",
  Cancelado: "Cancelado",
  NaoCompareceu: "Não compareceu",
};
const money = (value: number) =>
  value.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });

function MyData({ api }: { api: Api }) {
  const [data, setData] = useState<Export | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  useEffect(() => {
    const done = () => document.body.classList.remove("printing-data");
    window.addEventListener("afterprint", done);
    return () => {
      window.removeEventListener("afterprint", done);
      done();
    };
  }, []);

  async function load() {
    setBusy(true);
    setError("");
    try {
      setData(await api<Export>("/api/v2/minha-conta/exportacao"));
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
  }

  if (!data)
    return (
      <div className="privacy-block">
        <h3>Ver meus dados</h3>
        <p>
          Veja na tela tudo o que a agenda guarda sobre você e seus clientes.
        </p>
        <button
          type="button"
          className="button primary"
          disabled={busy}
          onClick={() => void load()}
        >
          {busy ? "Carregando…" : "Ver meus dados"}
        </button>
        {busy ? <Spinner label="Carregando seus dados." /> : null}
        <ErrorBox>{error}</ErrorBox>
      </div>
    );

  const names = new Map(data.customers.map((item) => [item.id, item.name]));
  return (
    <div className="privacy-block privacy-print">
      <div className="privacy-print-head">
        <h3>Meus dados</h3>
        <button
          type="button"
          className="button secondary"
          onClick={() => {
            document.body.classList.add("printing-data");
            window.print();
          }}
        >
          Imprimir ou salvar em PDF
        </button>
      </div>
      <h4>Perfil</h4>
      <dl className="privacy-kv">
        <div>
          <dt>Nome</dt>
          <dd>{data.profile.nome}</dd>
        </div>
        <div>
          <dt>E-mail</dt>
          <dd>{data.profile.email ?? "—"}</dd>
        </div>
        {data.profile.phoneNumber ? (
          <div>
            <dt>Telefone</dt>
            <dd>{data.profile.phoneNumber}</dd>
          </div>
        ) : null}
      </dl>
      <h4>Clientes ({data.customers.length})</h4>
      <ul className="privacy-items">
        {data.customers.map((item) => (
          <li key={item.id}>
            <strong>{item.name}</strong>
            <span>
              {item.mobile} · {item.email}
              {item.active ? "" : " · Inativo"}
            </span>
          </li>
        ))}
      </ul>
      <h4>Serviços ({data.services.length})</h4>
      <ul className="privacy-items">
        {data.services.map((item) => (
          <li key={item.id}>
            <strong>{item.name}</strong>
            <span>
              {item.durationMinutes} min · {money(item.price)}
              {item.active ? "" : " · Indisponível"}
            </span>
          </li>
        ))}
      </ul>
      <h4>Atendimentos ({data.bookings.length})</h4>
      <ul className="privacy-items">
        {data.bookings.map((item) => (
          <li key={item.id}>
            <strong>
              {dateLabel(item.date, {
                day: "numeric",
                month: "short",
                year: "numeric",
              })}
              , {item.startTime.slice(0, 5)} ·{" "}
              {names.get(item.customerId) ?? "Cliente"}
            </strong>
            <span>
              {item.serviceName} · {money(item.price)} ·{" "}
              {statusText[item.status] ?? item.status}
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}

export default function ProfessionalPrivacyData({
  api,
  userId,
}: {
  api: Api;
  userId: string;
}) {
  return (
    <section
      className="panel access-panel privacy-section"
      aria-labelledby="privacy-title"
    >
      <h2 id="privacy-title">Privacidade e dados</h2>
      <p>
        Pela LGPD, você pode ver e levar seus dados quando quiser. Nada aqui
        apaga ou altera informações.
      </p>
      <MyData key={`data-${userId}`} api={api} />
      <PersonalDataExport key={`export-${userId}`} api={api} professional />
      <details className="privacy-advanced">
        <summary>
          Avançado: prévia de exclusão e histórico de alterações
        </summary>
        <PrivacyInventoryPreview api={api} scope="conta" subjectId={userId} />
        <PersonalAudit key={`audit-${userId}`} api={api} />
      </details>
    </section>
  );
}
