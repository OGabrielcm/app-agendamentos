import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

export default function PersonalDataExport({
  api,
  professional = false,
}: {
  api: Api;
  professional?: boolean;
}) {
  const request = useRef<AbortController | null>(null);
  const currentApi = useRef(api);
  currentApi.current = api;
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    setBusy(false);
    setError("");
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, [api]);

  async function download() {
    if (request.current) return;
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    try {
      const data = await api<unknown>("/api/v2/minha-conta/exportacao", {
        signal: controller.signal,
      });
      if (
        controller.signal.aborted ||
        request.current !== controller ||
        currentApi.current !== api
      )
        return;
      if (!data || typeof data !== "object" || Array.isArray(data))
        throw new Error(
          "Não foi possível preparar o arquivo. Tente novamente.",
        );
      const blob = new Blob([JSON.stringify(data, null, 2)], {
        type: "application/json",
      });
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      try {
        link.href = url;
        link.download = "dados-pessoais-agenda.json";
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
        setError(message(cause));
    } finally {
      if (request.current === controller) {
        request.current = null;
        if (!controller.signal.aborted && currentApi.current === api)
          setBusy(false);
      }
    }
  }

  return (
    <div className={professional ? "privacy-block" : "panel access-panel"}>
      {professional ? (
        <>
          <h3>Arquivo para levar a outro sistema</h3>
          <p>
            Cópia completa em JSON, um formato que outros sistemas conseguem
            ler. Para consultar, use Ver meus dados. O arquivo contém os
            contatos dos seus clientes. Guarde-o em segurança.
          </p>
        </>
      ) : (
        <>
          <h2>Exportar dados pessoais</h2>
          <p>
            Baixe um arquivo JSON com seu perfil, cadastros e agenda particular.
            Dados da empresa e relatórios financeiros não estão incluídos.
          </p>
          <p>
            O arquivo contém os contatos dos seus clientes. Guarde-o em
            segurança.
          </p>
        </>
      )}
      <button
        type="button"
        className={professional ? "button secondary" : "button primary"}
        disabled={busy}
        onClick={() => void download()}
      >
        {professional ? "Baixar arquivo (JSON)" : "Baixar meus dados pessoais"}
      </button>
      {busy ? <Spinner label="Preparando seus dados pessoais." /> : null}
      <ErrorBox>{error}</ErrorBox>
    </div>
  );
}
