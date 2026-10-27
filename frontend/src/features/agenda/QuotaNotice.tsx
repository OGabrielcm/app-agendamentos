import type { Api } from "../../shared/api";
import { ApiError, useQuery } from "../../shared/api";
import { bookingsPath, monthRange } from "./agendaModel";

type Rights = { monthlyBookingLimit: number | null };

export const quotaReached = (limit = 30) =>
  `Você chegou aos ${limit} atendimentos do plano grátis deste mês. Os já marcados continuam valendo. Para marcar mais, assine o plano pago ou aguarde o dia 1º.`;

export const isQuotaRefusal = (cause: unknown) =>
  cause instanceof ApiError && cause.code === "LIMITE_AGENDAMENTOS";

export default function QuotaNotice({
  api,
  current,
  version,
}: {
  api: Api;
  current: string;
  version: number;
}) {
  const range = monthRange(current);
  const rights = useQuery<Rights>("agenda-rights", (signal) =>
    api("/api/v2/particular/direitos", { signal }),
  );
  const limit = rights.data?.monthlyBookingLimit ?? null;
  const month = useQuery<{ status: string }[]>(
    `agenda-quota:${range.from}:${limit ?? ""}:${version}`,
    (signal) =>
      limit
        ? api(`${bookingsPath}?from=${range.from}&to=${range.to}`, { signal })
        : Promise.resolve([]),
  );
  if (!limit || !month.data) return null;
  const used = month.data.filter((item) => item.status !== "Cancelado").length;
  const left = limit - used;
  if (left > 5) return null;
  return (
    <p
      className={`ag-check ${left > 0 ? "warn" : "stop"} ag-quota`}
      role="status"
    >
      {left <= 0
        ? quotaReached(limit)
        : left === 1
          ? "Falta 1 atendimento do plano grátis neste mês."
          : `Faltam ${left} atendimentos do plano grátis neste mês.`}
    </p>
  );
}
