import { moveDay } from "../../shared/time.ts";

export type RecurrenceFrequency =
  | "weekly"
  | "weekdays"
  | "twoWeeks"
  | "fifteenDays"
  | "monthly";
export type MissingMonthDay = "last" | "skip";

const dayOfWeek = (date: string) => new Date(date + "T12:00:00Z").getUTCDay();

export const isValidRecurrenceCount = (count: number) =>
  Number.isInteger(count) && count >= 2 && count <= 120;

export function parseRecurrenceCount(value: string): number {
  const match = /^\+?(?:(\d+)(?:\.(\d*))?|\.(\d+))(?:[eE]([+-]?\d+))?$/.exec(
    value.trim(),
  );
  if (!match) return NaN;
  const fraction = match[2] ?? match[3] ?? "";
  const digits = `${match[1] ?? ""}${fraction}`.replace(/^0+/, "");
  const significant = digits.replace(/0+$/, "");
  const exponent = Number(match[4] ?? 0);
  const shift = exponent - fraction.length + digits.length - significant.length;
  if (
    !Number.isSafeInteger(exponent) ||
    !significant ||
    shift < 0 ||
    significant.length + shift > 3
  )
    return NaN;
  const count = Number(significant) * 10 ** shift;
  return isValidRecurrenceCount(count) ? count : NaN;
}

export function recurrenceDates(
  firstDate: string,
  count: number,
  frequency: RecurrenceFrequency,
  weekdays: number[],
  missingMonthDay: MissingMonthDay,
): string[] {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(firstDate) || !isValidRecurrenceCount(count))
    return [];
  if (frequency === "weekdays") {
    if (!weekdays.length) return [];
    const selected = new Set(weekdays);
    const dates: string[] = [];
    for (
      let offset = 0;
      dates.length < count && offset < count * 7 + 7;
      offset++
    ) {
      const date = moveDay(firstDate, offset);
      if (selected.has(dayOfWeek(date))) dates.push(date);
    }
    return dates;
  }
  if (frequency === "monthly") {
    const [year, month, day] = firstDate.split("-").map(Number);
    const dates: string[] = [];
    for (
      let offset = 0;
      dates.length < count && offset < count * 2 + 12;
      offset++
    ) {
      const first = new Date(Date.UTC(year, month - 1 + offset, 1, 12));
      const daysInMonth = new Date(
        Date.UTC(first.getUTCFullYear(), first.getUTCMonth() + 1, 0, 12),
      ).getUTCDate();
      if (day > daysInMonth && missingMonthDay === "skip") continue;
      first.setUTCDate(Math.min(day, daysInMonth));
      dates.push(first.toISOString().slice(0, 10));
    }
    return dates;
  }
  const interval =
    frequency === "weekly" ? 7 : frequency === "twoWeeks" ? 14 : 15;
  return Array.from({ length: count }, (_, index) =>
    moveDay(firstDate, interval * index),
  );
}
