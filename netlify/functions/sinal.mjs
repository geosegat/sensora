// Recebe o sinal anônimo do app. O que é gravado está em ../lib/contador.mjs.
import { getStore } from "@netlify/blobs";
import { parsePing, record } from "../lib/contador.mjs";

export default async req => {
  const text = await req.text();
  let body = null;
  if (text.length <= 300) try { body = JSON.parse(text); } catch { /* cai no 400 */ }
  const ping = parsePing(body);
  if (!ping) return new Response(null, { status: 400 });
  await record(getStore("uso"), ping, Date.now());
  return new Response(null, { status: 204 });
};

export const config = {
  path: "/api/sinal",
  method: "POST",
  rateLimit: { windowLimit: 20, windowSize: 60, aggregateBy: ["ip", "domain"] },
};
