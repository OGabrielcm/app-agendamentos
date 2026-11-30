import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { message } from "./api";

type Paged = { items: unknown[]; nextCursor: string | null };
type Options<P extends Paged> = {
  load: (params: URLSearchParams, signal: AbortSignal) => Promise<P>;
  check: (result: P, previous: P | null, more: boolean) => void;
  clears: (cause: unknown, answered: boolean) => boolean;
};

const idle = { page: null, busy: false, error: "", retryMore: false };
const same = (left: readonly unknown[], right: readonly unknown[]) =>
  left.length === right.length &&
  left.every((value, index) => value === right[index]);

export function useAuditPages<P extends Paged>(
  scope: readonly unknown[],
  { load, check, clears }: Options<P>,
) {
  const request = useRef<AbortController | null>(null);
  const currentScope = useRef(scope);
  const [state, setState] = useState<{
    scope: readonly unknown[];
    page: P | null;
    busy: boolean;
    error: string;
    retryMore: boolean;
  }>({ scope, ...idle });
  const { page, busy, error, retryMore } = same(state.scope, scope)
    ? state
    : idle;

  useLayoutEffect(() => {
    currentScope.current = scope;
  }, scope);

  useEffect(() => {
    setState({ scope, ...idle });
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, scope);

  async function consult(more = false) {
    if (request.current || (more && !page?.nextCursor)) return;
    const controller = new AbortController();
    request.current = controller;
    const current = () =>
      !controller.signal.aborted &&
      request.current === controller &&
      same(currentScope.current, scope);
    setState({
      scope,
      page,
      busy: true,
      error: "",
      retryMore: more,
    });
    let answered = false;
    try {
      const params = new URLSearchParams({ limit: "50" });
      if (more && page?.nextCursor) params.set("cursor", page.nextCursor);
      const result = await load(params, controller.signal);
      if (!current()) return;
      answered = true;
      check(result, page, more);
      setState({
        scope,
        page: {
          ...result,
          items: more
            ? [...(page?.items ?? []), ...result.items]
            : result.items,
        },
        busy: false,
        error: "",
        retryMore: more,
      });
    } catch (cause) {
      if (current()) {
        const keep = !clears(cause, answered);
        setState({
          scope,
          page: keep ? page : null,
          busy: false,
          error: message(cause),
          retryMore: more && keep,
        });
      }
    } finally {
      if (request.current === controller) request.current = null;
    }
  }

  return { page, busy, error, retryMore, consult };
}
