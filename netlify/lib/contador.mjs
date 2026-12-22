// Contador anônimo de uso. Cada sinal vira uma chave vazia no Netlify Blobs:
//   on/<janela de 10 min>/<versão>/<código>   PC com o Sensora aberto
//   day/<AAAA-MM-DD>/<versão>/<código>        primeiro sinal do PC no dia
//   month/<AAAA-MM>/<versão>/<código>         primeiro sinal do PC no mês
// O código é sorteado cada vez que o app abre e não fica salvo no PC. IP, nome e hardware nunca são gravados.
import { createHash, timingSafeEqual } from "node:crypto";

export const WINDOW = 10 * 60 * 1000;
const DAY = 24 * 60 * 60 * 1000;
const KEEP_DAYS = 40;

const windowOf = now => Math.floor(now / WINDOW);
export const dayOf = now => new Date(now).toLocaleDateString("en-CA", { timeZone: "America/Sao_Paulo" });

/** Valida o sinal. Só estes quatro campos são lidos; o resto é ignorado. */
export function parsePing(body) {
  if (!body || typeof body !== "object") return null;
  const { id, v, day, month } = body;
  if (typeof id !== "string" || !/^[0-9a-f]{32}$/.test(id)) return null;
  if (typeof v !== "string" || !/^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(v)) return null;
  return { id, v, day: day === true, month: month === true };
}

export async function record(store, ping, now) {
  const tail = `${ping.v}/${ping.id}`;
  const date = dayOf(now);
  const keys = [`on/${windowOf(now)}/${tail}`];
  if (ping.day) keys.push(`day/${date}/${tail}`);
  if (ping.month) keys.push(`month/${date.slice(0, 7)}/${tail}`);
  await Promise.all(keys.map(k => store.set(k, "1")));
}

async function keysOf(store, prefix) {
  return (await store.list({ prefix })).blobs.map(b => b.key);
}

export async function stats(store, now) {
  const w = windowOf(now), today = dayOf(now);
  const [current, previous, days, month] = await Promise.all([
    keysOf(store, `on/${w}/`), keysOf(store, `on/${w - 1}/`),
    keysOf(store, "day/"), keysOf(store, `month/${today.slice(0, 7)}/`),
  ]);

  // O app manda um sinal a cada 10 minutos, então quem está aberto aparece nesta janela ou na anterior.
  const online = new Map();
  for (const key of [...previous, ...current]) {
    const [, , version, id] = key.split("/");
    online.set(id, version);
  }
  const versions = {};
  for (const version of online.values()) versions[version] = (versions[version] ?? 0) + 1;

  const perDay = {};
  for (const key of days) { const d = key.split("/")[1]; perDay[d] = (perDay[d] ?? 0) + 1; }
  const last = Array.from({ length: 14 }, (_, i) => dayOf(now - i * DAY)).map(d => ({ day: d, count: perDay[d] ?? 0 }));

  return { online: online.size, today: perDay[today] ?? 0, month: month.length, versions, days: last };
}

/** Apaga o que já não entra na conta. */
export async function clean(store, now) {
  const oldestDay = dayOf(now - KEEP_DAYS * DAY), thisMonth = dayOf(now).slice(0, 7);
  const [on, days, months] = await Promise.all([keysOf(store, "on/"), keysOf(store, "day/"), keysOf(store, "month/")]);
  const old = [
    ...on.filter(k => Number(k.split("/")[1]) < windowOf(now) - 1),
    ...days.filter(k => k.split("/")[1] < oldestDay),
    ...months.filter(k => k.split("/")[1] < thisMonth),
  ];
  for (let i = 0; i < old.length; i += 50) await Promise.all(old.slice(i, i + 50).map(k => store.delete(k)));
  return old.length;
}

/** Compara a senha sem revelar, pelo tempo de resposta, quanto dela estava certo. */
export function allowed(header, password) {
  if (!password || !header?.startsWith("Bearer ")) return false;
  let given;
  try { given = decodeURIComponent(header.slice(7)); } catch { return false; }
  const hash = s => createHash("sha256").update(s).digest();
  return timingSafeEqual(hash(given), hash(password));
}
