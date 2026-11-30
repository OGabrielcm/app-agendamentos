export const reais = (value: number) =>
  value.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
export const centsLabel = (cents: number) => reais(cents / 100);
export const plural = (count: number, one: string, many: string) =>
  `${count} ${count === 1 ? one : many}`;
