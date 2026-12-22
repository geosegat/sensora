// De hora em hora, apaga os sinais antigos.
import { getStore } from "@netlify/blobs";
import { clean } from "../lib/contador.mjs";

export default async () => { await clean(getStore("uso"), Date.now()); };

export const config = { schedule: "@hourly" };
