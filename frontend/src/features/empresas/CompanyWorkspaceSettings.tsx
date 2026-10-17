import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";
import PrivacyInventoryPreview from "../privacidade/PrivacyInventoryPreview";
import CompanyOperationalDataExport from "./CompanyOperationalDataExport";

type Space = { id: string; nome: string; ativo: boolean };
type Company = {
  id: string;
  modoCatalogo: string;
  acesso: string;
  podeGerirCatalogo: boolean;
};
type BookingSettings = {
  allowCustomerOverlap: boolean;
  cancellationNoticeHours: number;
};
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

export function CompanySpaceEditor({
  api,
  companyId,
  space,
  onSaved,
}: {
  api: Api;
  companyId: string;
  space: Space;
  onSaved: () => void;
}) {
  const [name, setName] = useState(space.nome);
  const [confirmActive, setConfirmActive] = useState<boolean | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function save(active: boolean, nameToSave: string) {
    setBusy(true);
    setError("");
    try {
      await api(
        `/api/v2/empresas/${companyId}/espacos/${space.id}`,
        json("PUT", { nome: nameToSave, ativo: active }),
      );
      setName(nameToSave);
      setConfirmActive(null);
      onSaved();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }

  return (
    <li>
      <form
        className="form-grid"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void save(space.ativo, name.trim());
        }}
      >
        <label>
          Nome do espaço <span className="sr-only">{space.nome}</span>
          <input
            required
            maxLength={150}
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </label>
        <span>{space.ativo ? "Ativo" : "Inativo"}</span>
        <div className="form-actions">
          <button
            className="button"
            disabled={busy || !name.trim() || name.trim() === space.nome}
          >
            Salvar nome
          </button>
          <button
            type="button"
            className="button"
            disabled={busy}
            onClick={() => setConfirmActive(!space.ativo)}
          >
            {space.ativo ? "Desativar" : "Ativar"}
          </button>
        </div>
        {confirmActive === null ? <ErrorBox>{error}</ErrorBox> : null}
      </form>
      {confirmActive !== null ? (
        <Modal
          title={confirmActive ? "Ativar espaço" : "Desativar espaço"}
          close={() => setConfirmActive(null)}
          busy={busy}
        >
          <div className="modal-body">
            <p>
              {confirmActive
                ? `Ativar ${space.nome} dentro do limite de espaços da empresa?`
                : `Desativar ${space.nome}? A ação será recusada se houver atendimento futuro, convite vigente ou período contratado ativo.`}
            </p>
            <ErrorBox>{error}</ErrorBox>
          </div>
          <footer className="modal-footer">
            <button
              type="button"
              className="button"
              disabled={busy}
              onClick={() => setConfirmActive(null)}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button primary"
              disabled={busy}
              onClick={() => void save(confirmActive, space.nome)}
            >
              {busy ? "Salvando…" : "Confirmar"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </li>
  );
}

export function CompanyWorkspaceSettings({
  api,
  company,
  onCompanyUpdated,
}: {
  api: Api;
  company: Company;
  onCompanyUpdated: () => void;
}) {
  const booking = useQuery<BookingSettings>(
    `company-booking-settings:${company.id}`,
    (signal) =>
      api(`/api/v2/empresas/${company.id}/agenda/configuracao`, { signal }),
  );
  const [mode, setMode] = useState(company.modoCatalogo);
  const [allowOverlap, setAllowOverlap] = useState(false);
  const [noticeHours, setNoticeHours] = useState(12);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => {
    if (booking.data) {
      setAllowOverlap(booking.data.allowCustomerOverlap);
      setNoticeHours(booking.data.cancellationNoticeHours);
    }
  }, [booking.data]);
  useEffect(() => setMode(company.modoCatalogo), [company.modoCatalogo]);

  async function saveCatalog(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        `/api/v2/empresas/${company.id}/catalogo/configuracao`,
        json("PUT", { modoCatalogo: mode }),
      );
      setNotice("Modelo de catálogo atualizado.");
      onCompanyUpdated();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }

  async function saveBooking(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        `/api/v2/empresas/${company.id}/agenda/configuracao`,
        json("PUT", {
          allowCustomerOverlap: allowOverlap,
          cancellationNoticeHours: noticeHours,
        }),
      );
      setNotice("Política da agenda atualizada.");
      booking.reload();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }

  if (!company.podeGerirCatalogo && company.acesso !== "Proprietario")
    return null;
  return (
    <div className="panel access-panel">
      <h2>Configurações da empresa</h2>
      {company.podeGerirCatalogo ? (
        <form
          className="form-grid"
          onSubmit={(event) => void saveCatalog(event)}
        >
          <label>
            Modelo do catálogo
            <select
              value={mode}
              onChange={(event) => setMode(event.target.value)}
            >
              <option value="Centralizado">Serviços da empresa</option>
              <option value="PorProfissional">Serviços por profissional</option>
            </select>
          </label>
          <p className="hint">
            O modelo só pode mudar enquanto não houver serviços cadastrados.
          </p>
          <button
            className="button"
            disabled={busy || mode === company.modoCatalogo}
          >
            Salvar catálogo
          </button>
        </form>
      ) : null}
      {company.acesso === "Proprietario" ? (
        booking.loading ? (
          <Spinner />
        ) : booking.error ? (
          <ErrorBox retry={booking.reload}>{booking.error}</ErrorBox>
        ) : (
          <form
            className="form-grid"
            onSubmit={(event) => void saveBooking(event)}
          >
            <label>
              Prazo mínimo para cancelamento (horas)
              <input
                type="number"
                required
                min={0}
                max={168}
                step={1}
                value={noticeHours}
                onChange={(event) => setNoticeHours(Number(event.target.value))}
              />
            </label>
            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={allowOverlap}
                onChange={(event) => setAllowOverlap(event.target.checked)}
              />
              Permitir exceção de atendimentos simultâneos para o mesmo cliente
            </label>
            <button
              className="button"
              disabled={
                busy ||
                !Number.isInteger(noticeHours) ||
                noticeHours < 0 ||
                noticeHours > 168
              }
            >
              Salvar política da agenda
            </button>
          </form>
        )
      ) : null}
      <ErrorBox>{error}</ErrorBox>
      {notice ? <p role="status">{notice}</p> : null}
      {company.acesso === "Proprietario" ? (
        <CompanyOperationalDataExport api={api} companyId={company.id} />
      ) : null}
      {company.acesso === "Proprietario" ? (
        <PrivacyInventoryPreview
          api={api}
          scope="empresa"
          subjectId={company.id}
        />
      ) : null}
    </div>
  );
}
