export const digits = (value: string) => value.replace(/\D/g, "");

export function phoneDigits(value: string) {
  const all = digits(value);
  const international =
    /^\s*(\+|\d+\s*$)/.test(value) && all.length > 11 && all.startsWith("55");
  return (international ? all.slice(2) : all).slice(0, 11);
}

export function formatPhone(value: string) {
  const d = phoneDigits(value);
  if (d.length <= 2) return d ? `(${d}` : "";
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`;
  if (d.length <= 10)
    return `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
  return `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
}

export const validPhone = (value: string) =>
  [10, 11].includes(phoneDigits(value).length);

export const phonePlaceholder = "(00) 00000-0000";
export const phoneError = "Informe um número de WhatsApp válido";
