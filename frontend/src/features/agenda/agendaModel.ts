export const workingHoursPath = "/api/v2/particular/horario-atendimento";
export const blocksPath = "/api/v2/particular/bloqueios";
export const bookingsPath = "/api/v2/particular/agendamentos";

export type WorkingHours = {
  configured: boolean;
  days: {
    dayOfWeek: number;
    intervals: { startTime: string; endTime: string }[];
  }[];
};
export type Booking = {
  id: string;
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  note: string | null;
  confirmedAtUtc: string | null;
  arrivedAtUtc: string | null;
};
export type TimeBlock = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  reason: string;
};
export type Customer = {
  id: string;
  name: string;
  mobile: string;
  active: boolean;
};
export type Service = {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
  active: boolean;
};
export type Shown =
  | "agendado"
  | "confirmado"
  | "chegou"
  | "finalizado"
  | "faltou";
export type Span = { start: number; end: number };

export const shownLabel: Record<Shown, string> = {
  agendado: "Agendado",
  confirmado: "Confirmado",
  chegou: "Em atendimento",
  finalizado: "Finalizado",
  faltou: "Não compareceu",
};

export function shown(booking: Booking): Shown {
  if (booking.status === "Concluido") return "finalizado";
  if (booking.status === "NaoCompareceu") return "faltou";
  if (booking.arrivedAtUtc) return "chegou";
  return booking.confirmedAtUtc ? "confirmado" : "agendado";
}

export const minutes = (value: string) =>
  Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
export const hhmm = (value: number) =>
  `${String(Math.floor(value / 60)).padStart(2, "0")}:${String(value % 60).padStart(2, "0")}`;
export const money = (value: number) =>
  value.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
export function duration(total: number) {
  const hours = Math.floor(total / 60);
  const rest = total % 60;
  if (!hours) return `${total} min`;
  return rest ? `${hours}h ${rest}min` : `${hours}h`;
}
export const weekday = (date: string) =>
  new Date(date + "T12:00:00Z").getUTCDay();

export function openSpans(
  hours: WorkingHours | undefined,
  date: string,
): Span[] {
  const day = hours?.days.find((item) => item.dayOfWeek === weekday(date));
  return (day?.intervals ?? []).map((item) => ({
    start: minutes(item.startTime),
    end: minutes(item.endTime),
  }));
}

export function busySpans(
  date: string,
  bookings: Booking[],
  blocks: TimeBlock[],
): Span[] {
  return [
    ...bookings
      .filter((item) => item.date === date && shown(item) !== "faltou")
      .map((item) => ({
        start: minutes(item.startTime),
        end: minutes(item.endTime),
      })),
    ...blocks
      .filter((item) => item.date === date)
      .map((item) => ({
        start: minutes(item.startTime),
        end: minutes(item.endTime),
      })),
  ];
}

const overlap = (left: Span, right: Span) =>
  Math.max(
    0,
    Math.min(left.end, right.end) - Math.max(left.start, right.start),
  );

export function occupancy(open: Span[], busy: Span[]) {
  const total = open.reduce((sum, item) => sum + item.end - item.start, 0);
  if (!total) return null;
  const used = open.reduce(
    (sum, span) =>
      sum + busy.reduce((inner, item) => inner + overlap(span, item), 0),
    0,
  );
  return { total, used: Math.min(used, total) };
}

export function freeSpans(open: Span[], busy: Span[], from: number) {
  const sorted = [...busy].sort((left, right) => left.start - right.start);
  const free: Span[] = [];
  for (const span of open) {
    let cursor = Math.max(span.start, from);
    for (const item of sorted) {
      if (item.end <= cursor || item.start >= span.end) continue;
      if (item.start - cursor >= 30)
        free.push({ start: cursor, end: item.start });
      cursor = Math.max(cursor, item.end);
    }
    if (span.end - cursor >= 30) free.push({ start: cursor, end: span.end });
  }
  return free;
}

export const quarterSteps = Array.from({ length: 96 }, (_, index) =>
  hhmm(index * 15),
);
export const nextQuarter = (value: number) => Math.ceil(value / 15) * 15;

export function weekStart(date: string) {
  const value = new Date(date + "T12:00:00Z");
  value.setUTCDate(value.getUTCDate() - ((value.getUTCDay() + 6) % 7));
  return value.toISOString().slice(0, 10);
}

export function monthRange(date: string) {
  const from = `${date.slice(0, 8)}01`;
  const next = new Date(from + "T12:00:00Z");
  next.setUTCMonth(next.getUTCMonth() + 1);
  next.setUTCDate(0);
  return { from, to: next.toISOString().slice(0, 10) };
}

export function shiftMonth(date: string, delta: number) {
  const value = new Date(`${date.slice(0, 8)}01T12:00:00Z`);
  value.setUTCMonth(value.getUTCMonth() + delta);
  return value.toISOString().slice(0, 10);
}

export function whatsappLink(mobile: string, text?: string) {
  const digits = mobile.replace(/\D/g, "");
  const number =
    digits.length === 10 || digits.length === 11 ? `55${digits}` : digits;
  return `https://wa.me/${number}${text ? `?text=${encodeURIComponent(text)}` : ""}`;
}
