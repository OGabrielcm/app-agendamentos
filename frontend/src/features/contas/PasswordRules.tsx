import { Icon } from "../../shared/components/UI";

// Regras da senha iguais às do servidor (Identity: 12 caracteres, maiúscula, minúscula, número e símbolo).
export const passwordRules = [
  {
    id: "length",
    label: "12 caracteres ou mais",
    test: (p: string) => p.length >= 12,
  },
  {
    id: "upper",
    label: "Uma letra maiúscula",
    test: (p: string) => /\p{Lu}/u.test(p),
  },
  {
    id: "lower",
    label: "Uma letra minúscula",
    test: (p: string) => /\p{Ll}/u.test(p),
  },
  { id: "digit", label: "Um número", test: (p: string) => /\p{Nd}/u.test(p) },
  {
    id: "symbol",
    label: "Um símbolo (por exemplo ! @ # $)",
    test: (p: string) => /[^\p{L}\p{N}]/u.test(p),
  },
] as const;

export function passwordIsStrong(password: string) {
  return passwordRules.every((rule) => rule.test(password));
}

/** Mensagem em português para mostrar ao enviar, ou "" quando está tudo certo. */
export function passwordProblem(password: string, repeat?: string) {
  if (!password) return "Crie uma senha.";
  const missing = passwordRules.filter((rule) => !rule.test(password));
  if (missing.length)
    return `A senha ainda precisa de: ${missing
      .map((rule) => rule.label.toLowerCase())
      .join(", ")}.`;
  if (repeat !== undefined && password !== repeat)
    return "As duas senhas precisam ser iguais.";
  return "";
}

export function PasswordChecklist({
  password,
  repeat,
}: {
  password: string;
  repeat?: string;
}) {
  const items: { id: string; label: string; ok: boolean }[] = passwordRules.map(
    (rule) => ({
      id: rule.id,
      label: rule.label,
      ok: rule.test(password),
    }),
  );
  if (repeat !== undefined)
    items.push({
      id: "same",
      label: "As duas senhas iguais",
      ok: Boolean(repeat) && repeat === password,
    });
  return (
    <ul className="pw-rules" aria-label="Regras da senha">
      {items.map((item) => (
        <li key={item.id} className={item.ok ? "ok" : ""}>
          <Icon name={item.ok ? "check" : "circle"} size={16} />
          {item.label}
          <span className="sr-only">
            {item.ok ? " (cumprido)" : " (pendente)"}
          </span>
        </li>
      ))}
    </ul>
  );
}
