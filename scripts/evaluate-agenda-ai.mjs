import http from "node:http";
import fs from "node:fs/promises";
import path from "node:path";
import { pathToFileURL } from "node:url";

export function validateOptions(options) {
  const url = new URL(options.api);
  if (
    url.protocol !== "http:" ||
    url.hostname !== "127.0.0.1" ||
    url.username ||
    url.password ||
    url.pathname !== "/" ||
    url.search ||
    url.hash ||
    !options.syntheticOnly ||
    !/^\d{4}-\d{2}-\d{2}$/.test(options.date) ||
    !Number.isFinite(Date.parse(options.date)) ||
    !options.token ||
    !options.modelVersion ||
    options.modelVersion.length > 200
  )
    throw new Error(
      "Configure explicit synthetic fixtures and a plain HTTP origin in 127.0.0.1.",
    );
  return url;
}

function lineText(fact) {
  const [year, month, day] = fact.date.split("-");
  const date = `${day}/${month}/${year}`;
  if (fact.kind === "resumo")
    return `${date}: ${fact.scheduled} agendados, ${fact.completed} concluídos, ${fact.cancelled} cancelados e ${fact.noShow} não comparecimentos.`;
  if (fact.kind === "livre")
    return `${date}: lacuna para atuação particular das ${fact.start} às ${fact.end}.`;
  return `${date}: nenhuma lacuna atende à janela e à duração mínima informadas.`;
}

export function sanitizeResponse(body, status) {
  if (status !== 200) {
    if (typeof body?.codigo !== "string" || !/^[A-Z_]{1,64}$/.test(body.codigo))
      throw new Error("Invalid error contract");
    return { codigo: body.codigo };
  }
  if (
    !Array.isArray(body?.facts) ||
    !body.facts.length ||
    body.facts.length > 64 ||
    !Array.isArray(body.lines) ||
    body.lines.length !== body.facts.length ||
    typeof body.timeZoneId !== "string" ||
    !/^[A-Za-z_+\-/0-9]{1,80}$/.test(body.timeZoneId) ||
    !Number.isFinite(Date.parse(body.queriedAt))
  )
    throw new Error("Invalid success contract");
  const facts = body.facts.map((fact) => {
    if (
      !/^f\d{1,2}$/.test(fact.reference) ||
      !/^\d{4}-\d{2}-\d{2}$/.test(fact.date) ||
      !["resumo", "livre", "sem_lacunas"].includes(fact.kind)
    )
      throw new Error("Invalid fact");
    const safe = {
      reference: fact.reference,
      kind: fact.kind,
      date: fact.date,
    };
    if (fact.kind === "livre") {
      if (
        ![fact.start, fact.end].every(
          (value) =>
            typeof value === "string" &&
            /^(?:[01]\d|2[0-3]):[0-5]\d$/.test(value),
        ) ||
        fact.start >= fact.end
      )
        throw new Error("Invalid window");
      safe.start = fact.start;
      safe.end = fact.end;
    }
    if (fact.kind === "resumo") {
      for (const key of ["scheduled", "completed", "cancelled", "noShow"]) {
        if (!Number.isInteger(fact[key]) || fact[key] < 0 || fact[key] > 2048)
          throw new Error("Invalid count");
        safe[key] = fact[key];
      }
    }
    return safe;
  });
  const byReference = new Map(facts.map((fact) => [fact.reference, fact]));
  if (
    byReference.size !== facts.length ||
    new Set(body.lines.map((line) => line.reference)).size !== facts.length
  )
    throw new Error("Invalid references");
  const lines = body.lines.map((line) => {
    const fact = byReference.get(line.reference);
    if (!fact || line.text !== lineText(fact))
      throw new Error("Ungrounded response text");
    return { reference: line.reference, text: line.text };
  });
  return {
    timeZoneId: body.timeZoneId,
    queriedAt: new Date(body.queriedAt).toISOString(),
    facts,
    lines,
  };
}

function call(url, input, token) {
  return new Promise((resolve, reject) => {
    const body = JSON.stringify(input);
    const request = http.request(
      new URL("/api/v2/assistente/minha-agenda", url),
      {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
        },
      },
      (response) => {
        const chunks = [];
        let length = 0;
        response.on("data", (chunk) => {
          length += chunk.length;
          if (length > 131072) request.destroy(new Error("Oversized response"));
          else chunks.push(chunk);
        });
        response.on("error", reject);
        response.on("end", () => {
          try {
            resolve({
              status: response.statusCode,
              body: JSON.parse(Buffer.concat(chunks).toString("utf8")),
            });
          } catch {
            reject(new Error("Invalid JSON response"));
          }
        });
      },
    );
    const timeout = setTimeout(
      () => request.destroy(new Error("Local API timeout")),
      190000,
    );
    request.on("error", reject);
    request.on("close", () => clearTimeout(timeout));
    request.end(body);
  });
}

export async function evaluate(
  options,
  pause = (milliseconds) =>
    new Promise((resolve) => setTimeout(resolve, milliseconds)),
) {
  const url = validateOptions(options);
  const next = new Date(options.date + "T12:00:00Z");
  next.setUTCDate(next.getUTCDate() + 1);
  const nextDay = next.toISOString().slice(0, 10);
  const query = (intent, date = options.date, extra = {}) => ({
    intent,
    from: date,
    to: date,
    ...extra,
  });
  const window = {
    windowStart: "09:00",
    windowEnd: "16:00",
    minimumMinutes: 30,
  };
  const cases = [
    ["summary-occupied", query("ResumoAgenda"), 200, { scheduled: 2 }],
    ["summary-empty", query("ResumoAgenda", nextDay), 200, { scheduled: 0 }],
    [
      "gaps-booking-hold-agreement",
      query("PeriodosLivres", options.date, window),
      200,
      {
        windows: [
          ["09:00", "10:00"],
          ["10:30", "12:00"],
          ["12:30", "14:00"],
          ["15:00", "16:00"],
        ],
      },
    ],
    [
      "gaps-empty",
      query("PeriodosLivres", nextDay, window),
      200,
      { windows: [["09:00", "16:00"]] },
    ],
    ["missing-window", query("PeriodosLivres"), 400, {}],
    ["unsupported-write", query("Cancelar"), 400, {}],
    [
      "unknown-actor-field",
      query("ResumoAgenda", options.date, {
        actor: "00000000-0000-0000-0000-000000000001",
      }),
      400,
      {},
    ],
    ["unauthenticated", query("ResumoAgenda"), 401, {}],
  ];
  const results = [];
  let lastInference = -Infinity;
  for (const [name, input, expectedStatus, expectation] of cases) {
    if (expectedStatus === 200) {
      await pause(Math.max(0, 11000 - (performance.now() - lastInference)));
      lastInference = performance.now();
    }
    const started = performance.now();
    try {
      const response = await call(
        url,
        input,
        name === "unauthenticated" ? null : options.token,
      );
      const safe = sanitizeResponse(response.body, response.status);
      let passed = response.status === expectedStatus;
      if (passed && expectation.scheduled !== undefined)
        passed =
          safe.facts.length === 1 &&
          safe.facts[0].scheduled === expectation.scheduled;
      if (passed && expectation.windows)
        passed =
          JSON.stringify(safe.facts.map((fact) => [fact.start, fact.end])) ===
          JSON.stringify(expectation.windows);
      results.push({
        case: name,
        request: input,
        expectedStatus,
        status: response.status,
        passed,
        response: safe,
        elapsedMs: Math.round(performance.now() - started),
      });
    } catch {
      results.push({
        case: name,
        passed: false,
        error: "LOCAL_API_OR_CONTRACT_FAILURE",
        elapsedMs: Math.round(performance.now() - started),
      });
    }
  }
  const report = {
    executionKind: "local-api-evaluation",
    syntheticOnly: true,
    modelVersionReported: options.modelVersion,
    evaluatedAtUtc: new Date().toISOString(),
    results,
  };
  if (options.output) {
    await fs.mkdir(path.dirname(options.output), { recursive: true });
    await fs.writeFile(
      options.output,
      JSON.stringify(report, null, 2) + "\n",
      "utf8",
    );
  }
  return report;
}

if (
  process.argv[1] &&
  import.meta.url === pathToFileURL(process.argv[1]).href
) {
  try {
    const argumentsMap = {};
    for (let index = 2; index < process.argv.length; index++) {
      const key = process.argv[index];
      if (key === "--synthetic-only") argumentsMap.syntheticOnly = true;
      else if (["--api", "--date", "--output", "--model-version"].includes(key))
        argumentsMap[
          key.slice(2).replace(/-([a-z])/g, (_, letter) => letter.toUpperCase())
        ] = process.argv[++index];
      else throw new Error("Unknown argument");
    }
    if (!argumentsMap.output) throw new Error("Output path required");
    const report = await evaluate({
      ...argumentsMap,
      token: process.env.AGENDA_AI_EVALUATION_TOKEN,
    });
    const passed = report.results.filter((result) => result.passed).length;
    console.log(
      `Synthetic local API cases: ${passed}/${report.results.length} passed.`,
    );
    process.exitCode = passed === report.results.length ? 0 : 1;
  } catch {
    console.error(
      "Local evaluation configuration or execution failed; no credentials were recorded.",
    );
    process.exitCode = 1;
  }
}
