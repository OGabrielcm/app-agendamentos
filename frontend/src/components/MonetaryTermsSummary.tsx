import {
  financialPeriodLabels,
  formatBrlCents,
  formatCommissionPercent,
} from "../financialTerms";
import type { MonetaryTerms } from "../financialTerms";

export default function MonetaryTermsSummary({
  terms,
}: {
  terms: MonetaryTerms | null;
}) {
  return (
    <>
      {terms ? (
        <>
          <p>
            {terms.rentCents !== null && terms.rentPeriod !== null
              ? `Aluguel: ${formatBrlCents(terms.rentCents)} · ${financialPeriodLabels[terms.rentPeriod]}.`
              : "Aluguel não informado nesta versão; não presume valor zero."}
          </p>
          <p>
            {terms.commissionPercent !== null && terms.commissionBasis !== null
              ? `Comissão: ${formatCommissionPercent(terms.commissionPercent)} sobre ${terms.commissionBasis === "Concluded" ? "atendimentos concluídos" : "valores recebidos"}.`
              : "Comissão não informada nesta versão; não presume percentual zero."}
          </p>
          <p>Acerto: {financialPeriodLabels[terms.settlementPeriod]}.</p>
        </>
      ) : (
        <p>
          Condições monetárias não incluídas nesta versão. Os valores são
          desconhecidos; não presuma aluguel ou comissão zero.
        </p>
      )}
      <p className="hint">
        Dias de corte dos acertos ainda pendentes. Esta versão não calcula
        cobrança, comissão ou aluguel, nem registra pagamento automaticamente.
      </p>
    </>
  );
}
