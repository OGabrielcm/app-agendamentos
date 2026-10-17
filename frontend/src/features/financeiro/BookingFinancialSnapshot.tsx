import { useState } from "react";
import { useQuery } from "../../shared/api";
import type { Api } from "../../shared/api";
import { formatBrlCents } from "./financialTerms";
import type { MonetaryTerms } from "./financialTerms";
import { dateLabel } from "../../shared/time";
import MonetaryTermsSummary from "./MonetaryTermsSummary";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type FinancialSnapshot = {
  bookingId: string;
  state: "Known" | "Unknown" | "Personal" | "LegacyUnknown";
  originalServiceDate: string | null;
  priceCents: number | null;
  currency: "BRL";
  companyId: string | null;
  personalOwnerId: string | null;
  originalProfessionalId: string | null;
  agreementInvitationId: string | null;
  financialTermsVersionId: string | null;
  financialTermsVersionNumber: number | null;
  financialTermsEffectiveFrom: string | null;
  requiresAbsenceApproval: boolean | null;
  monetaryTerms: MonetaryTerms | null;
  capturedAtUtc: string | null;
  attributionNeedsReview: boolean;
};

export default function BookingFinancialSnapshot({
  api,
  bookingId,
}: {
  api: Api;
  bookingId: string;
}) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <button className="button" type="button" onClick={() => setOpen(true)}>
        Consultar condições da marcação
      </button>
      {open ? (
        <SnapshotDialog
          api={api}
          bookingId={bookingId}
          close={() => setOpen(false)}
        />
      ) : null}
    </>
  );
}

function SnapshotDialog({
  api,
  bookingId,
  close,
}: {
  api: Api;
  bookingId: string;
  close: () => void;
}) {
  const snapshot = useQuery<FinancialSnapshot>(
    `booking-financial-snapshot:${bookingId}`,
    (signal) =>
      api(`/api/v2/financeiro/atendimentos/${bookingId}/snapshot`, { signal }),
  );
  const current = snapshot.data;
  return (
    <Modal title="Condições capturadas na marcação" close={close}>
      <div className="modal-body">
        {snapshot.loading ? (
          <Spinner label="Consultando condições capturadas…" />
        ) : snapshot.error ? (
          <ErrorBox retry={snapshot.reload}>{snapshot.error}</ErrorBox>
        ) : current ? (
          <>
            {current.state === "LegacyUnknown" ? (
              <p>
                Atendimento anterior à captura financeira. Os dados originais
                não foram registrados e não são reconstruídos pelos termos
                atuais.
              </p>
            ) : current.state === "Personal" ? (
              <p>
                Atendimento particular; não existe acordo empresarial nesta
                marcação.
              </p>
            ) : current.state === "Unknown" ? (
              <p>Condições financeiras desconhecidas nesta marcação.</p>
            ) : (
              <p>Condições financeiras registradas na marcação.</p>
            )}
            {current.originalServiceDate ? (
              <p>
                Data original do atendimento:{" "}
                {dateLabel(current.originalServiceDate)}.
              </p>
            ) : null}
            <p>
              {current.priceCents === null
                ? "Preço original não capturado."
                : `Preço capturado: ${formatBrlCents(current.priceCents)}.`}
            </p>
            {current.financialTermsVersionNumber !== null ? (
              <p>Versão capturada: {current.financialTermsVersionNumber}.</p>
            ) : null}
            {current.financialTermsEffectiveFrom ? (
              <p>
                Vigência da versão capturada:{" "}
                {dateLabel(current.financialTermsEffectiveFrom)}.
              </p>
            ) : null}
            {current.requiresAbsenceApproval !== null ? (
              <p>
                {current.requiresAbsenceApproval
                  ? "Ausência exige aprovação da empresa."
                  : "Ausência não exige aprovação da empresa."}
              </p>
            ) : null}
            {current.state === "Known" || current.state === "Unknown" ? (
              <MonetaryTermsSummary terms={current.monetaryTerms} />
            ) : null}
            {current.attributionNeedsReview ? (
              <p className="notice" role="status">
                A atribuição financeira deste atendimento precisa de revisão. As
                condições originais foram preservadas; a transferência não
                confirma o aceite dessas condições pelo destino.
              </p>
            ) : null}
            {current.capturedAtUtc ? (
              <p className="hint">
                Capturado em{" "}
                {new Date(current.capturedAtUtc).toLocaleString("pt-BR", {
                  timeZone: "UTC",
                })}{" "}
                (UTC).
              </p>
            ) : null}
            <p className="hint">
              Estas condições e o preço foram preservados na marcação.
              Alterações posteriores do acordo não recalculam esta captura nem
              comprovam recebimento.
            </p>
          </>
        ) : null}
      </div>
      <footer className="modal-footer">
        <button className="button" type="button" onClick={close}>
          Fechar consulta
        </button>
        <button
          className="button"
          type="button"
          onClick={snapshot.reload}
          disabled={snapshot.loading}
        >
          Atualizar captura
        </button>
      </footer>
    </Modal>
  );
}
