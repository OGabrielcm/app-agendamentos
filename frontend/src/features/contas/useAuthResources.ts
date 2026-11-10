import { useEffect, useState } from "react";
import { makeApi } from "../../shared/api";

type AuthResources = {
  cadastro: boolean;
  recuperacaoSenha: boolean;
};

type AuthResourcesState = {
  loading: boolean;
  available: boolean;
  revision: number;
} & AuthResources;

const unavailable: AuthResourcesState = {
  loading: false,
  available: false,
  revision: -1,
  cadastro: false,
  recuperacaoSenha: false,
};

const api = makeApi(null);

export function useAuthResources(enabled: boolean, revision: number) {
  const [state, setState] = useState<AuthResourcesState>(unavailable);

  useEffect(() => {
    if (!enabled) return;
    const abort = new AbortController();
    setState({ ...unavailable, loading: true, revision });
    void api<AuthResources>("/api/acesso/recursos", {
      signal: abort.signal,
    })
      .then((resources) => {
        if (
          typeof resources?.cadastro !== "boolean" ||
          typeof resources?.recuperacaoSenha !== "boolean"
        )
          throw new Error("Não foi possível consultar os recursos de acesso.");
        if (!abort.signal.aborted)
          setState({
            loading: false,
            available: true,
            revision,
            cadastro: resources.cadastro,
            recuperacaoSenha: resources.recuperacaoSenha,
          });
      })
      .catch(() => {
        if (!abort.signal.aborted) setState({ ...unavailable, revision });
      });
    return () => abort.abort();
  }, [enabled, revision]);

  if (!enabled) return unavailable;
  if (state.revision !== revision) return { ...unavailable, loading: true };
  return state;
}
