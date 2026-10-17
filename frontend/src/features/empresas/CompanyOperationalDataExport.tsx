import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

type Props = { api: Api; companyId: string };
type State = { api: Api; busy: boolean; error: string };
type ExportDocument = {
  schemaVersion: number;
  scope: string;
  exportedAtUtc: string;
  company: { id: string };
};

function Panel({ api, companyId }: Props) {
  const request = useRef<AbortController | null>(null);
  const currentApi = useRef(api);
  currentApi.current = api;
  const [state, setState] = useState<State>({ api, busy: false, error: "" });
  const active = state.api === api;
  const busy = active && state.busy;
  const error = active ? state.error : "";

  useEffect(() => {
    setState({ api, busy: false, error: "" });
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, [api]);

  async function download() {
    if (request.current) return;
    const controller = new AbortController();
    request.current = controller;
    setState({ api, busy: true, error: "" });
    try {
      const data = await api<ExportDocument>(
        `/api/v2/empresas/${companyId}/exportacao-operacional`,
        { signal: controller.signal },
      );
      if (
        controller.signal.aborted ||
        request.current !== controller ||
        currentApi.current !== api
      )
        return;
      if (
        !data ||
        data.schemaVersion !== 2 ||
        data.scope !== "company-operational-basic" ||
        data.company?.id !== companyId ||
        !Number.isFinite(Date.parse(data.exportedAtUtc))
      )
        throw new Error(
          "Não foi possível confirmar os dados desta empresa. Tente novamente.",
        );
      const blob = new Blob([JSON.stringify(data)], {
        type: "application/json",
      });
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      try {
        link.href = url;
        link.download = "dados-operacionais-empresa.json";
        document.body.appendChild(link);
        link.click();
      } finally {
        link.remove();
        URL.revokeObjectURL(url);
      }
    } catch (cause) {
      if (
        !controller.signal.aborted &&
        request.current === controller &&
        currentApi.current === api
      )
        setState({ api, busy: false, error: message(cause) });
    } finally {
      if (request.current === controller) {
        request.current = null;
        if (!controller.signal.aborted && currentApi.current === api)
          setState((current) => ({ ...current, busy: false }));
      }
    }
  }

  return (
    <section aria-label="Exportar dados operacionais da empresa">
      <h2>Exportar dados operacionais da empresa</h2>
      <p>
        Baixe um arquivo JSON com os cadastros, espaços, equipe, acordos e
        agenda desta empresa, incluindo propostas, estados e datas das
        comunicações. Dados pessoais da conta, auditorias e dados financeiros
        não estão incluídos.
      </p>
      <p>
        O arquivo contém os contatos cadastrados dos clientes da empresa.
        Guarde-o em segurança.
      </p>
      <button
        type="button"
        className="button primary"
        disabled={busy}
        onClick={() => void download()}
      >
        Baixar dados operacionais da empresa
      </button>
      {busy ? <Spinner label="Preparando os dados da empresa…" /> : null}
      <ErrorBox retry={() => void download()}>{error}</ErrorBox>
    </section>
  );
}

export default function CompanyOperationalDataExport(props: Props) {
  return <Panel key={props.companyId} {...props} />;
}
