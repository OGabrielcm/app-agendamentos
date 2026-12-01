export type Profile = {
  nome: string;
  email: string;
  whatsApp: string | null;
  profession: string | null;
};
export type Rights = {
  state: "Paid" | "Free" | "Expired";
  paidCycle: { endsAtUtc: string } | null;
  monthlyBookingLimit: number | null;
};

export const profilePath = "/api/v2/minha-conta/perfil";

export function initials(name: string) {
  return name
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? "")
    .join("");
}
