import {
  centsInput,
  financialPeriodLabels,
  parseBrlCents,
  parseCommissionPercent,
} from "../financialTerms";
import type {
  CommissionBasis,
  FinancialPeriod,
  MonetaryTerms,
  MonetaryTermsForm,
} from "../financialTerms";

export default function MonetaryTermsEditor({
  value,
  onChange,
  required,
  previous,
}: {
  value: MonetaryTermsForm;
  onChange: (value: MonetaryTermsForm) => void;
  required: boolean;
  previous: MonetaryTerms | null;
}) {
  const included = required || value.included;
  const rentInvalid =
    value.rentAmount !== "" && parseBrlCents(value.rentAmount) === null;
  const commissionInvalid =
    value.commissionPercent !== "" &&
    parseCommissionPercent(value.commissionPercent) === null;
  function change(update: Partial<MonetaryTermsForm>) {
    onChange({ ...value, ...update });
  }
  function copyPrevious() {
    if (!previous) return;
    onChange({
      included: true,
      rentIncluded: previous.rentCents !== null,
      rentAmount:
        previous.rentCents === null ? "" : centsInput(previous.rentCents),
      rentPeriod: previous.rentPeriod || "",
      commissionIncluded: previous.commissionPercent !== null,
      commissionPercent:
        previous.commissionPercent === null
          ? ""
          : String(previous.commissionPercent).replace(".", ","),
      commissionBasis: previous.commissionBasis || "",
      settlementPeriod: previous.settlementPeriod,
    });
  }
  const periods = Object.entries(financialPeriodLabels).map(
    ([period, label]) => (
      <option key={period} value={period}>
        {label}
      </option>
    ),
  );
  return (
    <div className="invitation-period">
      <label className="checkbox-row">
        <input
          type="checkbox"
          checked={included}
          disabled={required}
          onChange={(event) => change({ included: event.target.checked })}
        />
        Incluir condições monetárias
      </label>
      {required ? (
        <p>
          Este acordo já possui condições monetárias aceitas. A nova proposta
          precisa informar o conjunto completo.
        </p>
      ) : null}
      {included ? (
        <>
          {previous ? (
            <button className="button" type="button" onClick={copyPrevious}>
              Copiar condições monetárias da última versão aceita
            </button>
          ) : null}
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={value.rentIncluded}
              onChange={(event) =>
                change({ rentIncluded: event.target.checked })
              }
            />
            Incluir aluguel
          </label>
          {value.rentIncluded ? (
            <>
              <label>
                Valor do aluguel (R$)
                <input
                  type="text"
                  inputMode="decimal"
                  required
                  maxLength={16}
                  value={value.rentAmount}
                  aria-invalid={rentInvalid}
                  onChange={(event) =>
                    change({ rentAmount: event.target.value })
                  }
                />
              </label>
              <p className="hint">
                Valor em reais, com até duas casas decimais. Máximo R$
                9.999.999.999,99; zero precisa ser informado explicitamente.
              </p>
              {rentInvalid ? (
                <p role="alert">
                  Informe um valor não negativo válido, sem separador de
                  milhares e com até duas casas decimais.
                </p>
              ) : null}
              <label>
                Periodicidade do aluguel
                <select
                  required
                  value={value.rentPeriod}
                  onChange={(event) =>
                    change({
                      rentPeriod: event.target.value as FinancialPeriod | "",
                    })
                  }
                >
                  <option value="">Escolha a periodicidade</option>
                  {periods}
                </select>
              </label>
            </>
          ) : null}
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={value.commissionIncluded}
              onChange={(event) =>
                change({ commissionIncluded: event.target.checked })
              }
            />
            Incluir comissão
          </label>
          {value.commissionIncluded ? (
            <>
              <label>
                Percentual da comissão (%)
                <input
                  type="text"
                  inputMode="decimal"
                  required
                  maxLength={10}
                  value={value.commissionPercent}
                  aria-invalid={commissionInvalid}
                  onChange={(event) =>
                    change({ commissionPercent: event.target.value })
                  }
                />
              </label>
              <p className="hint">
                De 0 a 100%, com até quatro casas decimais.
              </p>
              {commissionInvalid ? (
                <p role="alert">
                  Informe um percentual válido de 0 a 100, com até quatro casas
                  decimais.
                </p>
              ) : null}
              <label>
                Base da comissão
                <select
                  required
                  value={value.commissionBasis}
                  onChange={(event) =>
                    change({
                      commissionBasis: event.target.value as
                        | CommissionBasis
                        | "",
                    })
                  }
                >
                  <option value="">Escolha a base</option>
                  <option value="Concluded">Atendimentos concluídos</option>
                  <option value="Received">Valores recebidos</option>
                </select>
              </label>
            </>
          ) : null}
          <label>
            Periodicidade do acerto
            <select
              required
              value={value.settlementPeriod}
              onChange={(event) =>
                change({
                  settlementPeriod: event.target.value as FinancialPeriod | "",
                })
              }
            >
              <option value="">Escolha a periodicidade</option>
              {periods}
            </select>
          </label>
          {!value.rentIncluded && !value.commissionIncluded ? (
            <p>
              Informe aluguel ou comissão para incluir condições monetárias.
            </p>
          ) : null}
        </>
      ) : (
        <p>
          Sem condições monetárias nesta proposta, valores e percentuais
          continuam desconhecidos.
        </p>
      )}
      <p className="hint">
        Dias de corte dos acertos ainda pendentes. Nenhuma cobrança ou pagamento
        será gerado por esta proposta.
      </p>
    </div>
  );
}
