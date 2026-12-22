// Números do painel. Só responde com a senha da variável de ambiente PAINEL_SENHA do Netlify.
import { getStore } from "@netlify/blobs";
import { allowed, stats } from "../lib/contador.mjs";

const headers = { "Cache-Control": "no-store" };

export default async req => {
  const password = process.env.PAINEL_SENHA;
  if (!password) return Response.json({ error: "sem-senha" }, { status: 503, headers });
  if (!allowed(req.headers.get("authorization"), password))
    return Response.json({ error: "senha-errada" }, { status: 401, headers });
  return Response.json(await stats(getStore({ name: "uso", consistency: "strong" }), Date.now()), { headers });
};

export const config = {
  path: "/api/painel",
  method: "GET",
  rateLimit: { windowLimit: 10, windowSize: 60, aggregateBy: ["ip", "domain"] },
};
