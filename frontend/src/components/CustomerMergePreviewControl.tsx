import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message } from "../api";
import type { Api } from "../api";
import { ErrorBox } from "./UI";

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Review = {
  id: string;
  fingerprint: string;
  firstCustomer: Customer;
  secondCustomer: Customer;
};
type Source = "First" | "Second";
type Field = "name" | "email" | "mobile" | "active";
type Choices = Record<Field, Source | "">;
type Preview = {
  contractVersion: string;
  reviewId: string;
  survivorCustomerId: string;
  sourceCustomerId: string;
  result: Customer;
  differingFields: string[];
  associations: {
    customerId: string;
    bookings: number;
    proposals: number;
    links: number;
    notifications: number;
    failedNotifications: number;
    inboxEntries: number;
    reviews: number;
  }[];
  conflicts: { code: string; count: number; message: string }[];
  fingerprint: string;
};
type Props = {
  api: Api;
  basePath: string;
  review: Review;
  onClose: () => void;
  onUnavailable: (failure: ApiError) => void;
};
const labels: Record<Field, string> = {
  name: "Nome",
  email: "E-mail",
  mobile: "Celular",
  active: "Situação do cadastro",
};
const fieldNames: Field[] = ["name", "email", "mobile", "active"];
const emptyChoices = (): Choices => ({
  name: "",
  email: "",
  mobile: "",
  active: "",
});
function value(customer: Customer, field: Field) {
  return field === "active"
    ? customer.active
      ? "Ativo"
      : "Inativo"
    : customer[field];
}
export default function CustomerMergePreviewControl({
  api,
  basePath,
  review,
  onClose,
  onUnavailable,
}: Props) {
  const request = useRef<AbortController | null>(null);
  const [survivor, setSurvivor] = useState("");
  const [fields, setFields] = useState<Choices>(emptyChoices);
  const [preview, setPreview] = useState<Preview | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const complete = !!survivor && fieldNames.every((field) => fields[field]);
  useEffect(() => {
    setSurvivor("");
    setFields(emptyChoices());
    setPreview(null);
    setBusy(false);
    setError("");
    return () => request.current?.abort();
  }, [api, basePath, review.id, review.fingerprint]);
  function invalidate() {
    request.current?.abort();
    setPreview(null);
    setBusy(false);
    setError("");
  }
  function current(controller: AbortController) {
    return !controller.signal.aborted && request.current === controller;
  }
  async function consult(event: FormEvent) {
    event.preventDefault();
    if (!complete || busy) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setPreview(null);
    setError("");
    setBusy(true);
    try {
      const result = await api<Preview>(
        `${basePath}/revisoes/${review.id}/previa-unificacao`,
        {
          ...json("POST", {
            fingerprint: review.fingerprint,
            survivorCustomerId: survivor,
            fields,
          }),
          signal: controller.signal,
        },
      );
      if (current(controller)) setPreview(result);
    } catch (failure) {
      if (!current(controller)) return;
      if (
        failure instanceof ApiError &&
        [401, 403, 404, 409].includes(failure.status)
      ) {
        onUnavailable(failure);
      } else setError(message(failure));
    } finally {
      if (current(controller)) setBusy(false);
    }
  }
  const customerName = (id: string) =>
    id === review.firstCustomer.id
      ? review.firstCustomer.name
      : review.secondCustomer.name;
  return (
    <div role="group" aria-label="Escolhas para prévia de unificação">
      <h3>Prévia de unificação</h3>
      <p>
        Escolha o cadastro que sobreviveria e a origem de cada campo. Esta
        consulta não altera clientes, revisões, atendimentos ou histórico.
      </p>
      <form className="form-grid" onSubmit={(event) => void consult(event)}>
        <label>
          Cadastro sobrevivente
          <select
            required
            value={survivor}
            onChange={(event) => {
              invalidate();
              setSurvivor(event.target.value);
            }}
          >
            <option value="">Escolha o cadastro</option>
            <option value={review.firstCustomer.id}>
              Primeiro cadastro: {review.firstCustomer.name}
            </option>
            <option value={review.secondCustomer.id}>
              Segundo cadastro: {review.secondCustomer.name}
            </option>
          </select>
        </label>
        {fieldNames.map((field) => (
          <label key={field}>
            Origem de {labels[field]}
            <select
              required
              value={fields[field]}
              onChange={(event) => {
                invalidate();
                setFields((previous) => ({
                  ...previous,
                  [field]: event.target.value as Source | "",
                }));
              }}
            >
              <option value="">Escolha a origem</option>
              <option value="First">
                Primeiro cadastro: {value(review.firstCustomer, field)}
              </option>
              <option value="Second">
                Segundo cadastro: {value(review.secondCustomer, field)}
              </option>
            </select>
          </label>
        ))}
        <button className="button" disabled={busy || !complete}>
          {busy ? "Consultando prévia…" : "Consultar prévia de unificação"}
        </button>
        <button className="button secondary" type="button" onClick={onClose}>
          Voltar às revisões
        </button>
      </form>
      {busy ? <p role="status">Consultando prévia sem alterar dados…</p> : null}
      {error ? <ErrorBox>{error}</ErrorBox> : null}
      {preview ? (
        <section role="region" aria-label="Resultado da prévia de unificação">
          <h3>Cadastro resultante proposto</h3>
          <p>
            Cadastro sobrevivente: {customerName(preview.survivorCustomerId)}.
          </p>
          <dl className="detail-list">
            {fieldNames.map((field) => (
              <div key={field}>
                <dt>{labels[field]}</dt>
                <dd>{value(preview.result, field)}</dd>
              </div>
            ))}
          </dl>
          <p>
            Campos divergentes:{" "}
            {preview.differingFields.length
              ? preview.differingFields
                  .map((field) => labels[field as Field] ?? field)
                  .join(", ")
              : "nenhum"}
            .
          </p>
          <h3>Associações a preservar</h3>
          <ul>
            {preview.associations.map((item) => (
              <li key={item.customerId}>
                <strong>{customerName(item.customerId)}</strong>: atendimentos{" "}
                {item.bookings}; propostas {item.proposals}; links {item.links};
                avisos {item.notifications}; avisos falhos{" "}
                {item.failedNotifications}; entradas na caixa local{" "}
                {item.inboxEntries}; revisões {item.reviews}.
              </li>
            ))}
          </ul>
          <h3>Conflitos que exigiriam resolução</h3>
          {preview.conflicts.length ? (
            <ul>
              {preview.conflicts.map((item) => (
                <li key={item.code}>
                  {item.message} · Quantidade: {item.count}.
                </li>
              ))}
            </ul>
          ) : (
            <p>Nenhum conflito identificado nesta consulta.</p>
          )}
          <p>
            A prévia não confirma identidade nem autoriza unificação. Nenhum
            dado foi alterado; a confirmação de unificação ainda não está
            disponível.
          </p>
        </section>
      ) : null}
    </div>
  );
}
