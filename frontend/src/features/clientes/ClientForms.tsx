import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import { json, failureMessage } from "../../shared/api";
import { ErrorBox, Modal } from "../../shared/components/UI";
import { centsInput } from "../../shared/format";
import { duration as durationLabel } from "../agenda/agendaModel";
import {
  digits,
  formatPhone,
  phoneDigits,
  phoneError as invalidPhone,
  phonePlaceholder,
  validPhone,
} from "../../shared/phone";

import { durations, customersPath, servicesPath } from "./clientsModel";
import type { Customer, Service } from "./clientsModel";

export function CustomerForm({
  api,
  customer,
  others,
  close,
  saved,
  failed,
}: {
  api: Api;
  customer: Customer | null;
  others: Customer[];
  close: () => void;
  saved: (text: string) => void;
  failed: () => void;
}) {
  const [name, setName] = useState(customer?.name ?? "");
  const [phone, setPhone] = useState(formatPhone(customer?.mobile ?? ""));
  const [email, setEmail] = useState(customer?.email ?? "");
  const [active, setActive] = useState(customer?.active ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [nameError, setNameError] = useState(false);
  const [phoneError, setPhoneError] = useState(false);
  const [emailError, setEmailError] = useState(false);
  const mobile = phoneDigits(phone);
  const normalizedEmail = email.trim().toLowerCase();
  const duplicates = others.filter(
    (item) =>
      (mobile.length >= 10 && phoneDigits(item.mobile) === mobile) ||
      (normalizedEmail.length > 0 &&
        item.email.trim().toLowerCase() === normalizedEmail),
  );

  async function submit(event: FormEvent) {
    event.preventDefault();
    const missingName = !name.trim();
    const shortPhone = !validPhone(phone);
    const badEmail = !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim());
    setNameError(missingName);
    setPhoneError(shortPhone);
    setEmailError(badEmail);
    if (missingName || shortPhone || badEmail) return;
    setBusy(true);
    setError("");
    try {
      const body = {
        name: name.trim(),
        email: email.trim(),
        mobile,
      };
      await api(
        customer ? `${customersPath}/${customer.id}` : customersPath,
        json(customer ? "PUT" : "POST", customer ? { ...body, active } : body),
      );
      saved(customer ? "Cliente atualizado." : "Cliente cadastrado.");
    } catch (cause) {
      setError(failureMessage(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      side
      title={customer ? "Editar cliente" : "Novo cliente"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body pro-form"
        noValidate
        onSubmit={(e) => void submit(e)}
      >
        <label className={nameError ? "pro-field bad" : "pro-field"}>
          Nome
          <input
            required
            maxLength={150}
            autoComplete="off"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
          {nameError ? (
            <span className="pro-error">Informe o nome do cliente.</span>
          ) : null}
        </label>
        <label className={phoneError ? "pro-field bad" : "pro-field"}>
          WhatsApp
          <input
            inputMode="numeric"
            autoComplete="off"
            placeholder={phonePlaceholder}
            value={phone}
            onChange={(event) => setPhone(formatPhone(event.target.value))}
          />
          {phoneError ? (
            <span className="pro-error">{invalidPhone}</span>
          ) : (
            <span className="pro-help">Usado para falar com o cliente.</span>
          )}
        </label>
        <label className={emailError ? "pro-field bad" : "pro-field"}>
          E-mail
          <input
            type="email"
            required
            maxLength={256}
            autoComplete="off"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
          {emailError ? (
            <span className="pro-error">Informe um e-mail válido.</span>
          ) : null}
        </label>
        {customer ? (
          <label className="pro-check">
            <input
              type="checkbox"
              checked={active}
              onChange={(event) => setActive(event.target.checked)}
            />
            Cliente ativo
          </label>
        ) : null}
        {!customer && duplicates.length ? (
          <div className="notice" role="status">
            Já existe cliente com este WhatsApp ou e-mail:{" "}
            {duplicates.map((item) => item.name).join(", ")}. Confira antes de
            cadastrar outro.
          </div>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        <div className="pro-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy}>
            {busy
              ? "Salvando…"
              : !customer && duplicates.length
                ? "Cadastrar mesmo assim"
                : "Salvar cliente"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function ServiceForm({
  api,
  service,
  close,
  saved,
  failed,
}: {
  api: Api;
  service: Service | null;
  close: () => void;
  saved: (text: string) => void;
  failed: () => void;
}) {
  const [name, setName] = useState(service?.name ?? "");
  const [duration, setDuration] = useState(service?.durationMinutes ?? 45);
  const [cents, setCents] = useState(
    service ? Math.round(service.price * 100) : 0,
  );
  const [active, setActive] = useState(service?.active ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [nameError, setNameError] = useState(false);
  const [durationError, setDurationError] = useState(false);
  const options =
    !duration || durations.includes(duration)
      ? durations
      : [...durations, duration].sort((left, right) => left - right);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const missingName = !name.trim();
    const badDuration = duration < 1 || duration > 1439;
    setNameError(missingName);
    setDurationError(badDuration);
    if (missingName || badDuration) return;
    setBusy(true);
    setError("");
    try {
      const body = {
        name: name.trim(),
        durationMinutes: duration,
        price: cents / 100,
      };
      await api(
        service ? `${servicesPath}/${service.id}` : servicesPath,
        json(service ? "PUT" : "POST", service ? { ...body, active } : body),
      );
      saved(service ? "Serviço atualizado." : "Serviço cadastrado.");
    } catch (cause) {
      setError(failureMessage(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      side
      title={service ? "Editar serviço" : "Novo serviço"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body pro-form"
        noValidate
        onSubmit={(e) => void submit(e)}
      >
        <label className={nameError ? "pro-field bad" : "pro-field"}>
          Nome do serviço
          <input
            required
            maxLength={150}
            autoComplete="off"
            placeholder="Ex.: Corte masculino"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
          {nameError ? (
            <span className="pro-error">Informe o nome do serviço.</span>
          ) : null}
        </label>
        <fieldset className="pro-field">
          <legend>Duração</legend>
          <div className="pro-durations">
            {options.map((option) => (
              <button
                key={option}
                type="button"
                aria-pressed={option === duration}
                onClick={() => setDuration(option)}
              >
                {durationLabel(option)}
              </button>
            ))}
          </div>
          <label className="pro-duration-custom">
            Ou digite em minutos
            <input
              type="number"
              inputMode="numeric"
              min={1}
              max={1439}
              value={duration || ""}
              onChange={(event) =>
                setDuration(
                  Math.min(1439, Math.max(0, Number(event.target.value) || 0)),
                )
              }
            />
          </label>
          {durationError ? (
            <span className="pro-error">
              Informe uma duração entre 1 e 1439 minutos.
            </span>
          ) : null}
        </fieldset>
        <label className="pro-field">
          Preço
          <span className="pro-money">
            <span aria-hidden="true">R$</span>
            <input
              inputMode="numeric"
              placeholder="0,00"
              value={centsInput(cents)}
              onChange={(event) =>
                setCents(Number(digits(event.target.value) || "0"))
              }
            />
          </span>
        </label>
        {service ? (
          <label className="pro-check">
            <input
              type="checkbox"
              checked={active}
              onChange={(event) => setActive(event.target.checked)}
            />
            Disponível para agendar
          </label>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        <div className="pro-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy}>
            {busy ? "Salvando…" : "Salvar serviço"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
