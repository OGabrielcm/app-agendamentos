import assert from "node:assert/strict";
import test from "node:test";
import {
  exceptionActionLabel,
  exceptionCommandStorageKey,
  exceptionReasonLabel,
  exceptionStatusLabel,
  listExceptionProposals,
  parseExceptionCommand,
  parseExceptionProposal,
  parseExceptionProposalPage,
  readPendingExceptionCommand,
  writePendingExceptionCommand,
  clearPendingExceptionCommand,
} from "../src/features/agenda/companyBookingExceptions.ts";

const companyId = "00000000-0000-0000-0000-000000000001";
const proposalId = "00000000-0000-0000-0000-000000000002";
const commandId = "00000000-0000-0000-0000-000000000003";
const digest = "A".repeat(64);
const proposal = {
  contractVersion: "m2-write-v0.4",
  id: proposalId,
  companyId,
  status: "AwaitingOwner",
  effectiveStatus: "AwaitingOwner",
  effectiveReason: null,
  professionalId: "00000000-0000-0000-0000-000000000004",
  professionalName: "Profissional Sintético",
  membershipId: "00000000-0000-0000-0000-000000000005",
  currentInvitationId: "00000000-0000-0000-0000-000000000006",
  rootInvitationId: "00000000-0000-0000-0000-000000000007",
  spaceId: "00000000-0000-0000-0000-000000000008",
  spaceName: "Espaço Sintético",
  serviceId: "00000000-0000-0000-0000-000000000009",
  serviceName: "Serviço Sintético",
  durationMinutes: 30,
  price: 75,
  confirmSimultaneous: false,
  customerId: "00000000-0000-0000-0000-000000000010",
  identityCustomerId: "00000000-0000-0000-0000-000000000010",
  customerName: "Cliente Sintético",
  date: "2099-10-07",
  startTime: "19:00:00",
  endTime: "19:30:00",
  timeZoneId: "America/Fortaleza",
  startsAtUtc: "2099-10-07T22:00:00Z",
  endsAtUtc: "2099-10-07T22:30:00Z",
  expiresAtUtc: "2099-10-07T22:00:00Z",
  financialTermsState: "Unknown",
  factsDigest: digest,
  professional: { accepted: true, acceptedAtUtc: "2099-10-01T12:00:00Z" },
  company: { accepted: false, acceptedAtUtc: null },
  createdByViewer: false,
  createdAtUtc: "2099-10-01T11:00:00Z",
  terminalAtUtc: null,
  bookingId: null,
  allowedActions: ["AcceptCompany", "Decline", "Withdraw"],
  reservationHeld: false,
};

test("valida o DTO congelado M2 e recusa versão, digest, contexto e hold divergentes", () => {
  assert.deepEqual(parseExceptionProposal(proposal, companyId), proposal);
  assert.throws(() =>
    parseExceptionProposal(
      { ...proposal, contractVersion: "m2-write-v0.3" },
      companyId,
    ),
  );
  assert.throws(() =>
    parseExceptionProposal({ ...proposal, companyId: commandId }, companyId),
  );
  assert.throws(() =>
    parseExceptionProposal({ ...proposal, factsDigest: "abc" }, companyId),
  );
  assert.throws(() =>
    parseExceptionProposal({ ...proposal, reservationHeld: true }, companyId),
  );
});

test("valida páginas e reconciliação de comando sem inferir resultado", () => {
  assert.deepEqual(
    parseExceptionProposalPage(
      { companyId, items: [proposal], nextCursor: null },
      companyId,
    ),
    { companyId, items: [proposal], nextCursor: null },
  );
  assert.throws(() =>
    parseExceptionProposalPage(
      { companyId: commandId, items: [], nextCursor: null },
      companyId,
    ),
  );
  assert.deepEqual(
    parseExceptionCommand(
      { commandId, state: "Applied", kind: "AcceptProfessional", proposalId },
      commandId,
    ),
    { commandId, state: "Applied", kind: "AcceptProfessional", proposalId },
  );
  assert.deepEqual(
    parseExceptionCommand(
      { commandId, state: "NotFound", kind: null, proposalId: null },
      commandId,
    ),
    { commandId, state: "NotFound", kind: null, proposalId: null },
  );
  assert.throws(() =>
    parseExceptionCommand(
      { commandId, state: "NotFound", kind: "Create", proposalId },
      commandId,
    ),
  );
});

test("arma listagem M2 exata sem cache e aplica os filtros declarados", async () => {
  const calls = [];
  const api = async (path, options) => {
    calls.push({ path, options });
    return { companyId, items: [proposal], nextCursor: "cursor-opaco" };
  };
  const page = await listExceptionProposals(api, companyId, "pending", null);
  assert.equal(page.items[0].id, proposalId);
  assert.equal(
    calls[0].path,
    `/api/v2/empresas/${companyId}/agendamentos/excecoes/propostas?limit=50&status=pending`,
  );
  assert.equal(calls[0].options.cache, "no-store");
  assert.equal(calls[0].options.method, undefined);
});

test("armazena apenas metadados opacos particionados por ator e empresa", () => {
  const values = new Map();
  const storage = {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  };
  const actorKey = exceptionCommandStorageKey(commandId, companyId);
  const otherActorKey = exceptionCommandStorageKey(proposalId, companyId);
  assert.notEqual(actorKey, otherActorKey);
  assert.notEqual(actorKey, exceptionCommandStorageKey(commandId, proposalId));
  writePendingExceptionCommand(storage, actorKey, {
    commandId,
    companyId,
    kind: "AcceptProfessional",
    proposalId,
    factsDigest: digest,
    customerName: "não persistir",
    price: 75,
  });
  const raw = values.get(actorKey);
  assert.deepEqual(Object.keys(JSON.parse(raw)).sort(), [
    "commandId",
    "companyId",
    "factsDigest",
    "kind",
    "proposalId",
  ]);
  assert.doesNotMatch(raw, /não persistir|75/);
  assert.deepEqual(readPendingExceptionCommand(storage, actorKey, companyId), {
    commandId,
    companyId,
    kind: "AcceptProfessional",
    proposalId,
    factsDigest: digest,
  });
  assert.equal(
    readPendingExceptionCommand(storage, otherActorKey, companyId),
    null,
  );
  clearPendingExceptionCommand(storage, actorKey);
  assert.equal(readPendingExceptionCommand(storage, actorKey, companyId), null);
});

test("rotula status, prazo, ações e estado financeiro sem expor versão", () => {
  assert.equal(
    exceptionStatusLabel("AwaitingOwner"),
    "Aguardando o aceite do proprietário da empresa",
  );
  assert.equal(exceptionStatusLabel("Expired"), "Expirada");
  assert.equal(
    exceptionReasonLabel("EXPIRADA"),
    "O prazo terminou no início do atendimento.",
  );
  assert.equal(exceptionReasonLabel("causa-desconhecida"), null);
  assert.equal(exceptionActionLabel("AcceptCompany"), "Aceitar pela empresa");
});
