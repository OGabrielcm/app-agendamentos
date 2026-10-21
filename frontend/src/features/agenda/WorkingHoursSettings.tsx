import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import type { WorkingHours } from "./agendaModel";
import { workingHoursPath } from "./agendaModel";

type Interval = { startTime: string; endTime: string };

const dayNames = [
  "Domingo",
  "Segunda",
  "Terça",
  "Quarta",
  "Quinta",
  "Sexta",
  "Sábado",
];
const order = [1, 2, 3, 4, 5, 6, 0];
const steps = Array.from({ length: 96 }, (_, index) => {
  const minutes = index * 15;
  return `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
});
const hhmm = (value: string) => value.slice(0, 5);

function problem(days: Interval[][]) {
  for (const day of order) {
    const intervals = days[day];
    for (let index = 0; index < intervals.length; index++) {
      const item = intervals[index];
      if (item.startTime >= item.endTime)
        return `${dayNames[day]}: o fim precisa ser depois do início.`;
      if (index && item.startTime < intervals[index - 1].endTime)
        return `${dayNames[day]}: o segundo intervalo precisa começar depois do fim do primeiro.`;
    }
  }
  return "";
}

export default function WorkingHoursSettings({ api }: { api: Api }) {
  const stored = useQuery<WorkingHours>("working-hours", (signal) =>
    api(workingHoursPath, { signal }),
  );
  const [days, setDays] = useState<Interval[][]>(() =>
    Array.from({ length: 7 }, () => []),
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => {
    if (stored.data)
      setDays(
        stored.data.days.map((day) =>
          day.intervals.map((item) => ({
            startTime: hhmm(item.startTime),
            endTime: hhmm(item.endTime),
          })),
        ),
      );
  }, [stored.data]);

  const change = (day: number, next: Interval[]) => {
    setNotice("");
    setDays((current) =>
      current.map((item, index) => (index === day ? next : item)),
    );
  };

  async function save(event: FormEvent) {
    event.preventDefault();
    const invalid = problem(days);
    if (invalid) {
      setError(invalid);
      return;
    }
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        workingHoursPath,
        json("PUT", {
          days: days
            .map((intervals, dayOfWeek) => ({ dayOfWeek, intervals }))
            .filter((day) => day.intervals.length),
        }),
      );
      setNotice("Horário de atendimento salvo.");
      stored.reload();
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      stored.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel access-panel">
      <h2>Horário de atendimento</h2>
      <p>
        Define os horários livres, a ocupação e os avisos da agenda. Mudar o
        horário não move nem cancela atendimentos já marcados.
      </p>
      {stored.loading ? <Spinner /> : null}
      {stored.error ? (
        <ErrorBox retry={stored.reload}>{stored.error}</ErrorBox>
      ) : null}
      {stored.data && !stored.data.configured ? (
        <p className="agenda-hours-default">
          Padrão: segunda a sábado, 09:00 às 19:00. Ajuste e salve.
        </p>
      ) : null}
      <form
        className="agenda-hours"
        onSubmit={(event) => void save(event)}
        noValidate
      >
        {order.map((day) => {
          const intervals = days[day];
          const open = intervals.length > 0;
          return (
            <fieldset key={day} className="agenda-hours-day">
              <legend>{dayNames[day]}</legend>
              <label className="agenda-hours-open">
                <input
                  type="checkbox"
                  checked={open}
                  onChange={(event) =>
                    change(
                      day,
                      event.target.checked
                        ? [{ startTime: "09:00", endTime: "19:00" }]
                        : [],
                    )
                  }
                />
                {open ? "Aberto" : "Fechado"}
              </label>
              {intervals.map((item, index) => (
                <div className="agenda-hours-interval" key={index}>
                  <label>
                    {index ? "Volta" : "Início"}
                    <select
                      value={item.startTime}
                      onChange={(event) =>
                        change(
                          day,
                          intervals.map((entry, position) =>
                            position === index
                              ? { ...entry, startTime: event.target.value }
                              : entry,
                          ),
                        )
                      }
                    >
                      {steps.map((step) => (
                        <option key={step}>{step}</option>
                      ))}
                    </select>
                  </label>
                  <label>
                    {index || intervals.length === 1 ? "Fim" : "Pausa"}
                    <select
                      value={item.endTime}
                      onChange={(event) =>
                        change(
                          day,
                          intervals.map((entry, position) =>
                            position === index
                              ? { ...entry, endTime: event.target.value }
                              : entry,
                          ),
                        )
                      }
                    >
                      {steps.slice(1).map((step) => (
                        <option key={step}>{step}</option>
                      ))}
                    </select>
                  </label>
                  {index ? (
                    <button
                      className="button secondary"
                      type="button"
                      onClick={() => change(day, intervals.slice(0, 1))}
                    >
                      Remover intervalo
                    </button>
                  ) : null}
                </div>
              ))}
              {intervals.length === 1 ? (
                <button
                  className="button secondary"
                  type="button"
                  onClick={() => {
                    const first = intervals[0];
                    change(day, [
                      { startTime: first.startTime, endTime: "12:00" },
                      { startTime: "13:00", endTime: first.endTime },
                    ]);
                  }}
                >
                  + intervalo
                </button>
              ) : null}
            </fieldset>
          );
        })}
        <button className="button primary" disabled={busy || stored.loading}>
          {busy ? "Salvando…" : "Salvar horário"}
        </button>
      </form>
      <ErrorBox>{error}</ErrorBox>
      {notice ? <p role="status">{notice}</p> : null}
    </div>
  );
}
