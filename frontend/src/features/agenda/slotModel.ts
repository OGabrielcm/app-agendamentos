import type { Api } from "../../shared/api";
import {
  ApiError,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { clock, shortDay } from "../../shared/time";
import { isQuotaRefusal, quotaReached } from "./QuotaNotice";
import type { Booking, Span, TimeBlock } from "./agendaModel";
import { blocksPath, bookingsPath, hhmm, minutes } from "./agendaModel";

export type Check = { kind: "ok" | "warn" | "stop"; text: string } | null;

export const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : isQuotaRefusal(cause)
      ? quotaReached()
      : message(cause);
export const overlaps = (
  start: number,
  end: number,
  item: { startTime: string; endTime: string },
) => start < minutes(item.endTime) && minutes(item.startTime) < end;

export function useDay(api: Api, date: string) {
  return useQuery<{ bookings: Booking[]; blocks: TimeBlock[] }>(
    `agenda-day:${date}`,
    async (signal) => {
      if (!/^\d{4}-\d{2}-\d{2}$/.test(date))
        return { bookings: [], blocks: [] };
      const [bookings, blocks] = await Promise.all([
        api<Booking[]>(`${bookingsPath}?from=${date}&to=${date}`, { signal }),
        api<TimeBlock[]>(`${blocksPath}?from=${date}&to=${date}`, { signal }),
      ]);
      return {
        bookings: bookings.filter((item) => item.status !== "Cancelado"),
        blocks,
      };
    },
  );
}

export type Day = { bookings: Booking[]; blocks: TimeBlock[] } | undefined;

export const taken = (day: Day, ignore?: string) => [
  ...(day?.bookings ?? []).filter((item) => item.id !== ignore),
  ...(day?.blocks ?? []),
];

export function slotState(
  day: Day,
  spans: Span[],
  stamp: string,
  date: string,
  length: number,
  step: string,
  ignore?: string,
) {
  if (!date || `${date}T${step}` <= stamp) return "";
  const start = minutes(step);
  const end = start + length;
  if (taken(day, ignore).some((item) => overlaps(start, end, item)))
    return "busy";
  return spans.some((span) => start >= span.start && end <= span.end)
    ? "free"
    : "";
}

export function slotCheck(
  day: Day,
  spans: Span[],
  stamp: string,
  date: string,
  time: string,
  length: number,
  ignore?: string,
  verb = "agendar",
): Check {
  if (!/^\d{2}:\d{2}$/.test(time) || !date) return null;
  const start = minutes(time);
  const end = start + length;
  if (`${date}T${time}` <= stamp)
    return { kind: "stop", text: "Esse horário já passou." };
  if (end >= 1440)
    return {
      kind: "stop",
      text: "O atendimento precisa terminar no mesmo dia.",
    };
  const clashes = [
    ...(day?.bookings ?? [])
      .filter((item) => item.id !== ignore && overlaps(start, end, item))
      .map((item) => `${item.customerName} às ${clock(item.startTime)}`),
    ...(day?.blocks ?? [])
      .filter((item) => overlaps(start, end, item))
      .map((item) => `${item.reason} (bloqueio)`),
  ];
  if (clashes.length)
    return { kind: "stop", text: `Conflita com ${clashes.join(" e ")}.` };
  if (!spans.length)
    return {
      kind: "warn",
      text: `Este dia está fechado no seu horário de atendimento. Você pode ${verb} mesmo assim.`,
    };
  if (!spans.some((span) => start >= span.start && end <= span.end)) {
    const within = spans.find(
      (span) => start >= span.start && start < span.end,
    );
    return {
      kind: "warn",
      text: within
        ? `Termina às ${hhmm(end)}, depois do seu horário de atendimento (${hhmm(within.end)}). Você pode ${verb} mesmo assim.`
        : `Fora do seu horário de atendimento. Você pode ${verb} mesmo assim.`,
    };
  }
  return {
    kind: "ok",
    text: `Livre: ${shortDay(date)}, ${time}–${hhmm(end)}`,
  };
}
