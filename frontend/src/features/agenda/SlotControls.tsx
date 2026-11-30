import type { Check } from "./slotModel";
import { quarterSteps } from "./agendaModel";

export function TimeOptions({
  ready,
  slot,
}: {
  ready: boolean;
  slot: (step: string) => string;
}) {
  return (
    <>
      <option value="">Escolha o horário</option>
      {quarterSteps.map((step) => {
        const state = ready ? slot(step) : "";
        return (
          <option
            key={step}
            value={step}
            className={state ? `ag-slot-${state}` : undefined}
          >
            {state === "free"
              ? `${step} · livre`
              : state === "busy"
                ? `${step} · ocupado`
                : step}
          </option>
        );
      })}
    </>
  );
}

export function CheckBox({ check }: { check: Check }) {
  if (!check) return null;
  return (
    <p className={`ag-check ${check.kind}`} role="status">
      {check.text}
    </p>
  );
}
