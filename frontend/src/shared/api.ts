import { useCallback, useEffect, useRef, useState } from "react";
export class ApiError extends Error {
  constructor(
    public status: number,
    public code: string,
    message: string,
  ) {
    super(message);
  }
  get uncertain() {
    return this.status === 0 || this.status >= 500;
  }
}
export type Api = <T>(path: string, options?: RequestInit) => Promise<T>;
const baseUrl = (import.meta.env.VITE_API_BASE_URL || "").replace(/\/$/, "");
export function makeApi(token: string | null, expired?: () => void): Api {
  return async <T>(path: string, options: RequestInit = {}) => {
    let response: Response;
    try {
      response = await fetch(baseUrl + path, {
        ...options,
        credentials: "include",
        headers: {
          "X-Agenda-Request": "1",
          ...(options.body ? { "Content-Type": "application/json" } : {}),
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...options.headers,
        },
      });
    } catch (error) {
      if (error instanceof DOMException && error.name === "AbortError")
        throw error;
      throw new ApiError(
        0,
        "REDE",
        "Não foi possível conectar. Confira sua conexão e tente novamente.",
      );
    }
    const body =
      response.status === 204 ? null : await response.json().catch(() => null);
    if (!response.ok) {
      if (response.status === 401 && token) expired?.();
      throw new ApiError(
        response.status,
        body?.codigo || "FALHA",
        body?.mensagem || "Não foi possível concluir a solicitação.",
      );
    }
    if (response.status !== 204 && body === null) {
      throw new ApiError(
        0,
        "RESPOSTA_INVALIDA",
        "O servidor respondeu, mas o resultado não pôde ser confirmado.",
      );
    }
    return body as T;
  };
}
export const json = (method: string, body?: unknown): RequestInit => ({
  method,
  ...(body === undefined ? {} : { body: JSON.stringify(body) }),
});
export const message = (error: unknown) =>
  error instanceof Error
    ? error.message
    : "Ocorreu uma falha. Tente novamente.";
export const uncertainMessage =
  "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.";
export const failureMessage = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);
export function useQuery<T>(
  key: string,
  fetcher: (signal: AbortSignal) => Promise<T>,
) {
  const latest = useRef(fetcher);
  latest.current = fetcher;
  const [revision, setRevision] = useState(0);
  const reload = useCallback(() => setRevision((value) => value + 1), []);
  const identity = `${key}:${revision}`;
  const [state, setState] = useState<{ key: string; data?: T; error?: string }>(
    { key: "" },
  );
  useEffect(() => {
    const abort = new AbortController();
    void latest
      .current(abort.signal)
      .then((data) => {
        if (!abort.signal.aborted) setState({ key: identity, data });
      })
      .catch((error) => {
        if (!abort.signal.aborted)
          setState({ key: identity, error: message(error) });
      });
    return () => abort.abort();
  }, [identity]);
  return {
    data: state.key === identity ? state.data : undefined,
    error: state.key === identity ? state.error : undefined,
    loading: state.key !== identity || (!state.data && !state.error),
    reload,
  };
}
