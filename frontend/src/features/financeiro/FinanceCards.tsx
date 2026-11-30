import { centsLabel } from "../../shared/format";
import { methodLabel, methods } from "./financeModel";
import type { Summary } from "./financeModel";

export function MethodLabel({ method }: { method: string }) {
  return (
    <span className="fin-method">
      <i
        style={{
          background: methods.find((entry) => entry.key === method)?.color,
        }}
      />
      {methodLabel(method)}
    </span>
  );
}

export function MethodsCard({ data }: { data: Summary }) {
  const total = data.byMethod.reduce((sum, item) => sum + item.cents, 0);
  const rows = methods
    .map((method) => ({
      ...method,
      cents:
        data.byMethod.find((item) => item.method === method.key)?.cents ?? 0,
    }))
    .filter((row) => row.key !== "NaoInformado" || row.cents > 0);
  return (
    <section className="fin-card" aria-labelledby="fin-methods">
      <header>
        <h2 id="fin-methods">Como seus clientes pagam</h2>
        {total ? <span>{centsLabel(total)} recebidos</span> : null}
      </header>
      <div
        className="fin-bar"
        role="img"
        aria-label={rows
          .map((row) => `${row.label} ${centsLabel(row.cents)}`)
          .join(", ")}
      >
        {total ? (
          rows
            .filter((row) => row.cents > 0)
            .map((row) => (
              <span
                key={row.key}
                title={`${row.label}: ${centsLabel(row.cents)}`}
                style={{ flex: row.cents, background: row.color }}
              />
            ))
        ) : (
          <span style={{ flex: 1, background: "var(--line)" }} />
        )}
      </div>
      <ul className="fin-legend">
        {rows.map((row) => (
          <li key={row.key}>
            <i style={{ background: row.color }} />
            {row.label}
            <strong>{centsLabel(row.cents)}</strong>
            <em>{total ? Math.round((row.cents / total) * 100) : 0}%</em>
          </li>
        ))}
      </ul>
    </section>
  );
}

export function ServicesCard({ data }: { data: Summary }) {
  const rows = Object.values(
    data.movements
      .filter((item) => item.status === "Pago" && item.amountCents)
      .reduce<Record<string, { name: string; cents: number; count: number }>>(
        (all, item) => {
          const row = (all[item.serviceName] ??= {
            name: item.serviceName,
            cents: 0,
            count: 0,
          });
          row.cents += item.amountCents ?? 0;
          row.count++;
          return all;
        },
        {},
      ),
  ).sort((a, b) => b.cents - a.cents);
  const top = rows[0]?.cents ?? 0;
  return (
    <section className="fin-card" aria-labelledby="fin-services">
      <header>
        <h2 id="fin-services">O que mais rende</h2>
        {rows.length > 5 ? <span>5 de {rows.length} serviços</span> : null}
      </header>
      {rows.length ? (
        <ul className="fin-rank">
          {rows.slice(0, 5).map((row) => (
            <li key={row.name}>
              <div>
                <span>{row.name}</span>
                <strong>
                  {centsLabel(row.cents)} · {row.count}x
                </strong>
              </div>
              <i>
                <b style={{ width: `${(row.cents / top) * 100}%` }} />
              </i>
            </li>
          ))}
        </ul>
      ) : (
        <p className="fin-chart-note">Nenhum atendimento pago neste período.</p>
      )}
    </section>
  );
}
