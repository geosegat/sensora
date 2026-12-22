import test from "node:test";
import assert from "node:assert/strict";
import { allowed, clean, parsePing, record, stats, WINDOW } from "../lib/contador.mjs";

const fakeStore = () => {
  const m = new Map();
  return {
    m,
    set: async (k, v) => void m.set(k, v),
    delete: async k => void m.delete(k),
    list: async ({ prefix }) => ({ blobs: [...m.keys()].filter(k => k.startsWith(prefix)).map(key => ({ key })) }),
  };
};
const id = c => c.repeat(32);
const now = Date.parse("2026-12-22T15:00:00Z");
const DAY = 86400000;

test("aceita só o formato esperado e ignora campos extras", () => {
  assert.deepEqual(parsePing({ id: id("a"), v: "1.5.0", day: true, nome: "PC" }), { id: id("a"), v: "1.5.0", day: true, month: false });
  for (const bad of [null, "x", {}, { id: "../x", v: "1.5.0" }, { id: id("a"), v: "1/2" }, { id: id("A"), v: "1.5.0" }])
    assert.equal(parsePing(bad), null);
});

test("conta cada PC uma vez e tira quem parou de mandar sinal", async () => {
  const s = fakeStore();
  await record(s, { id: id("a"), v: "1.5.0", day: true, month: true }, now - WINDOW);
  await record(s, { id: id("a"), v: "1.5.0", day: false, month: false }, now);
  await record(s, { id: id("b"), v: "1.5.1", day: true, month: false }, now);
  const r = await stats(s, now);
  assert.deepEqual([r.online, r.today, r.month], [2, 2, 1]);
  assert.deepEqual(r.versions, { "1.5.0": 1, "1.5.1": 1 });
  assert.equal(r.days.length, 14);
  assert.equal((await stats(s, now + 2 * WINDOW)).online, 0);
});

test("a virada do dia segue o horário de Brasília", async () => {
  const s = fakeStore();
  await record(s, { id: id("a"), v: "1.5.0", day: true, month: true }, Date.parse("2027-01-01T02:00:00Z"));
  assert.ok(s.m.has(`day/2026-12-31/1.5.0/${id("a")}`));
  assert.ok(s.m.has(`month/2026-12/1.5.0/${id("a")}`));
});

test("a limpeza apaga só o que venceu", async () => {
  const s = fakeStore();
  await record(s, { id: id("a"), v: "1.5.0", day: true, month: true }, now - 60 * DAY);
  await record(s, { id: id("b"), v: "1.5.0", day: true, month: true }, now);
  assert.equal(await clean(s, now), 3);
  assert.equal(s.m.size, 3);
});

test("senha do painel", () => {
  assert.ok(allowed("Bearer " + encodeURIComponent("çenha 1"), "çenha 1"));
  assert.ok(!allowed("Bearer errada", "certa"));
  assert.ok(!allowed("Bearer %", "certa"));
  assert.ok(!allowed(null, "certa"));
  assert.ok(!allowed("Bearer ", ""));
});
