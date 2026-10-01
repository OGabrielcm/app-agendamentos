import { test } from "node:test";
import assert from "node:assert/strict";
import http from "node:http";
import {
  evaluate,
  sanitizeResponse,
  validateOptions,
} from "../evaluate-agenda-ai.mjs";

const options = {
  api: "http://127.0.0.1:12345",
  date: "2030-10-01",
  syntheticOnly: true,
  token: "synthetic-evaluation-token",
  modelVersion: "mock-transport-no-real-inference",
};

test("evaluation refuses remote origins, redirects, credentials and missing synthetic declaration", () => {
  for (const api of [
    "https://127.0.0.1",
    "http://localhost",
    "http://remote.example",
    "http://127.0.0.1/path",
    "http://user:secret@127.0.0.1",
    "http://127.0.0.1/?redirect=remote",
  ])
    assert.throws(() => validateOptions({ ...options, api }));
  assert.throws(() => validateOptions({ ...options, syntheticOnly: false }));
  assert.throws(() => validateOptions({ ...options, token: null }));
});

test("evaluation refuses invented text and drops fields outside the safe response projection", () => {
  const body = {
    timeZoneId: "Etc/UTC",
    queriedAt: "2030-10-01T08:00:00Z",
    facts: [
      {
        reference: "f1",
        kind: "sem_lacunas",
        date: "2030-10-01",
        email: "private@example.test",
      },
    ],
    lines: [
      {
        reference: "f1",
        text: "01/10/2030: nenhuma lacuna atende à janela e à duração mínima informadas.",
      },
    ],
    secret: "private-token",
  };
  assert.doesNotMatch(JSON.stringify(sanitizeResponse(body, 200)), /private/);
  assert.throws(() =>
    sanitizeResponse(
      { ...body, lines: [{ reference: "f1", text: "Invented private data" }] },
      200,
    ),
  );
  assert.deepEqual(
    sanitizeResponse(
      { codigo: "IA_INDISPONIVEL", mensagem: "private info" },
      503,
    ),
    { codigo: "IA_INDISPONIVEL" },
  );
});

test("eight cases traverse local HTTP and record sanitized evidence without tokens", async () => {
  const server = http.createServer(async (request, response) => {
    const chunks = [];
    for await (const chunk of request) chunks.push(chunk);
    const input = JSON.parse(Buffer.concat(chunks).toString());
    assert.equal(request.url, "/api/v2/assistente/minha-agenda");
    let status = 200;
    let body;
    if (!request.headers.authorization) {
      status = 401;
      body = { codigo: "NAO_AUTENTICADO" };
    } else if (
      input.actor ||
      input.intent === "Cancelar" ||
      (input.intent === "PeriodosLivres" && !input.windowStart)
    ) {
      status = 400;
      body = { codigo: "DADOS_INVALIDOS" };
    } else {
      let facts;
      if (input.intent === "ResumoAgenda") {
        facts = [
          {
            reference: "f1",
            kind: "resumo",
            date: input.from,
            scheduled: input.from === "2030-10-01" ? 2 : 0,
            completed: 0,
            cancelled: 0,
            noShow: 0,
          },
        ];
      } else {
        const windows =
          input.from === "2030-10-01"
            ? [
                ["09:00", "10:00"],
                ["10:30", "12:00"],
                ["12:30", "14:00"],
                ["15:00", "16:00"],
              ]
            : [["09:00", "16:00"]];
        facts = windows.map(([start, end], index) => ({
          reference: `f${index + 1}`,
          kind: "livre",
          date: input.from,
          start,
          end,
        }));
      }
      const date = input.from === "2030-10-01" ? "01/10/2030" : "02/10/2030";
      body = {
        timeZoneId: "Etc/UTC",
        queriedAt: "2030-10-01T08:00:00Z",
        facts,
        lines: facts.map((fact) => ({
          reference: fact.reference,
          text:
            fact.kind === "resumo"
              ? `${date}: ${fact.scheduled} agendados, 0 concluídos, 0 cancelados e 0 não comparecimentos.`
              : `${date}: lacuna para atuação particular das ${fact.start} às ${fact.end}.`,
        })),
      };
    }
    response.writeHead(status, { "Content-Type": "application/json" });
    response.end(JSON.stringify(body));
  });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
  try {
    const report = await evaluate(
      { ...options, api: `http://127.0.0.1:${server.address().port}` },
      async () => {},
    );
    assert.equal(report.results.length, 8);
    assert.ok(report.results.every((result) => result.passed));
    assert.doesNotMatch(JSON.stringify(report), /synthetic-evaluation-token/);
    assert.equal(
      report.modelVersionReported,
      "mock-transport-no-real-inference",
    );
  } finally {
    await new Promise((resolve) => server.close(resolve));
  }
});
