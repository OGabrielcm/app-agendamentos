export type CompanyPaidCycleAnnulment = {
  annulledAtUtc: string;
  reason: string;
};

export type CompanyPaidCycle = {
  id: string;
  companyId: string;
  startsAtUtc: string;
  endsAtUtc: string;
  spaceLimit: 5 | 10 | 20;
  origin: "ApprovedPayment" | "SyntheticTest";
  recordedAtUtc: string;
  annulment: CompanyPaidCycleAnnulment | null;
};

export type CompanyPaidCycleList = {
  companyId: string;
  companyName: string;
  evaluatedAtUtc: string;
  activeCycleId: string | null;
  items: CompanyPaidCycle[];
  hasMore: boolean;
};

export type CompanyPaidCycleCommand = {
  commandId: string;
  state: "NotFound" | "Applied" | "Annulled";
  cycle: CompanyPaidCycle | null;
};

export type RegisterCyclePayload = {
  commandId: string;
  startsAtUtc: string;
  endsAtUtc: string;
  spaceLimit: 5 | 10 | 20;
  evidenceReference: string;
};

export type AnnulCyclePayload = {
  commandId: string;
  reason: string;
};

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const instant = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{1,6})?Z$/;
const evidence = /^[A-Za-z0-9][A-Za-z0-9._-]{0,149}$/;
const control = /[\p{Cc}\u2028\u2029]/u;
const dayMicros = 86_400_000_000n;

export const spaceLimits = [5, 10, 20] as const;

export const originLabels: Record<CompanyPaidCycle["origin"], string> = {
  ApprovedPayment: "Pagamento aprovado",
  SyntheticTest: "Teste sintético",
};

const conflictMessages: Record<string, string> = {
  PAID_CYCLE_COMMAND_MISMATCH:
    "Esta chave de envio já foi usada com outros dados. Consulte a lista antes de tentar de novo.",
  PAID_CYCLE_EVIDENCE_DUPLICATE:
    "A referência do pagamento já está registrada em um ciclo válido.",
  PAID_CYCLE_OVERLAP: "O período coincide com outro ciclo válido da empresa.",
  PAID_CYCLE_FUTURE_START_NOT_ADJACENT:
    "Um início futuro só é aceito como renovação no fim exato do ciclo vigente.",
  PAID_CYCLE_ALREADY_ANNULLED: "Este ciclo já foi anulado.",
  PAID_CYCLE_NOT_ANNULLABLE: "Este ciclo não pode ser anulado por esta área.",
  PAID_CYCLE_CONCURRENCY_RETRY:
    "Os ciclos da empresa mudaram ao mesmo tempo. Verifique o registro antes de tentar novamente.",
  CYCLE_INTERVAL_INVALID:
    "O período deve durar de 1 a 366 dias e começar entre 15 minutos atrás e 90 dias à frente.",
};

export function cycleErrorMessage(code: string, fallback: string) {
  return conflictMessages[code] || fallback;
}

export function validUuid(value: string) {
  return uuid.test(value.trim());
}

export function validEvidence(value: string) {
  return evidence.test(value);
}

export function reasonValue(value: string) {
  if (control.test(value)) return null;
  const trimmed = value.trim();
  const length = Array.from(trimmed).length;
  return length >= 10 && length <= 500 ? trimmed : null;
}

function validInstant(value: unknown): value is string {
  return (
    typeof value === "string" &&
    instant.test(value) &&
    Number.isFinite(Date.parse(value))
  );
}

export function validCycle(value: unknown): value is CompanyPaidCycle {
  if (!value || typeof value !== "object") return false;
  const cycle = value as CompanyPaidCycle;
  return (
    uuid.test(cycle.id) &&
    uuid.test(cycle.companyId) &&
    validInstant(cycle.startsAtUtc) &&
    validInstant(cycle.endsAtUtc) &&
    validInstant(cycle.recordedAtUtc) &&
    spaceLimits.includes(cycle.spaceLimit) &&
    Object.hasOwn(originLabels, cycle.origin) &&
    (cycle.annulment === null ||
      (typeof cycle.annulment === "object" &&
        validInstant(cycle.annulment.annulledAtUtc) &&
        typeof cycle.annulment.reason === "string"))
  );
}

export function validCycleList(
  value: unknown,
  companyId: string,
): value is CompanyPaidCycleList {
  if (!value || typeof value !== "object") return false;
  const list = value as CompanyPaidCycleList;
  return (
    list.companyId === companyId &&
    typeof list.companyName === "string" &&
    validInstant(list.evaluatedAtUtc) &&
    Array.isArray(list.items) &&
    list.items.every((x) => validCycle(x) && x.companyId === companyId) &&
    (list.activeCycleId === null ||
      list.items.some((x) => x.id === list.activeCycleId)) &&
    typeof list.hasMore === "boolean"
  );
}

export function activeCycle(list: CompanyPaidCycleList) {
  return list.items.find((x) => x.id === list.activeCycleId) ?? null;
}

export function annullable(cycle: CompanyPaidCycle) {
  return cycle.origin === "ApprovedPayment" && cycle.annulment === null;
}

export function zoneOffsetMs(utcMs: number, timeZone: string) {
  const parts = Object.fromEntries(
    new Intl.DateTimeFormat("en-US", {
      timeZone,
      hourCycle: "h23",
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      second: "2-digit",
    })
      .formatToParts(new Date(utcMs))
      .map((part) => [part.type, part.value]),
  );
  const local = Date.UTC(
    Number(parts.year),
    Number(parts.month) - 1,
    Number(parts.day),
    Number(parts.hour),
    Number(parts.minute),
    Number(parts.second),
  );
  return local - Math.floor(utcMs / 1000) * 1000;
}

export function localToUtc(local: string, timeZone: string) {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})$/.exec(local);
  if (!match) return null;
  const [, year, month, day, hour, minute] = match.map(Number);
  const wall = Date.UTC(year, month - 1, day, hour, minute);
  let utc = wall - zoneOffsetMs(wall, timeZone);
  utc = wall - zoneOffsetMs(utc, timeZone);
  const check = new Date(utc + zoneOffsetMs(utc, timeZone));
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day ||
    check.getUTCHours() !== hour ||
    check.getUTCMinutes() !== minute
  )
    return null;
  return new Date(utc).toISOString().replace(/\.(\d{3})Z$/, ".$1000Z");
}

export function utcToLocalInput(value: string, timeZone: string) {
  const ms = Date.parse(value);
  const local = new Date(ms + zoneOffsetMs(ms, timeZone));
  return local.toISOString().slice(0, 16);
}

export function formatInZone(value: string, timeZone: string) {
  return new Intl.DateTimeFormat("pt-BR", {
    timeZone,
    dateStyle: "short",
    timeStyle: "medium",
  }).format(new Date(Date.parse(value)));
}

function instantMicros(value: string) {
  const fraction = /\.(\d{1,6})Z$/.exec(value)?.[1] ?? "";
  const submillisecondMicros = BigInt(fraction.padEnd(6, "0").slice(3) || "0");
  return BigInt(Date.parse(value)) * 1000n + submillisecondMicros;
}

export function durationDays(startsAtUtc: string, endsAtUtc: string) {
  return (
    Number(instantMicros(endsAtUtc) - instantMicros(startsAtUtc)) /
    Number(dayMicros)
  );
}

export function registrationPayload(
  commandId: string,
  startsAtUtc: string,
  endsAtUtc: string | null,
  spaceLimit: number,
  evidenceReference: string,
): RegisterCyclePayload | null {
  if (
    !uuid.test(commandId) ||
    !validInstant(startsAtUtc) ||
    endsAtUtc === null ||
    !validInstant(endsAtUtc) ||
    !spaceLimits.includes(spaceLimit as 5 | 10 | 20) ||
    !validEvidence(evidenceReference)
  )
    return null;
  const duration = instantMicros(endsAtUtc) - instantMicros(startsAtUtc);
  if (duration < dayMicros || duration > 366n * dayMicros) return null;
  return {
    commandId,
    startsAtUtc,
    endsAtUtc,
    spaceLimit: spaceLimit as 5 | 10 | 20,
    evidenceReference,
  };
}
