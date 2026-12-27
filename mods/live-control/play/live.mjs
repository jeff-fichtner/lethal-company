// Client for the live control inside the bot's game. The address, the token and the folder come from .env.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../..");
const lines = fs.readFileSync(path.join(root, ".env"), "utf8").split(/\r?\n/);

function setting(name) {
  const line = lines.find((l) => l.startsWith(`${name}=`));
  const value = line?.slice(name.length + 1).trim();
  if (!value) {
    throw new Error(`${name} is not set in .env`);
  }
  return value;
}

const address = `http://127.0.0.1:${setting("LC_LIVE_PORT")}`;
const token = setting("LC_LIVE_TOKEN");
export const botGame = setting("LC_BOT_GAME");

// The game closes a connection now and then while it loads; the same request goes through on a new one.
async function send(url, request) {
  for (let attempt = 1; ; attempt++) {
    try {
      return await fetch(url, request);
    } catch (error) {
      if (attempt === 3 || !["ECONNABORTED", "ECONNRESET"].includes(error.cause?.code)) {
        throw error;
      }
      await new Promise((done) => setTimeout(done, 1000));
    }
  }
}

/** Calls one live tool; a tool's error is thrown. Pictures come back as { picture: Buffer }. */
export async function call(name, args = {}) {
  const response = await send(`${address}/mcp`, {
    method: "POST",
    headers: {
      "content-type": "application/json",
      accept: "application/json, text/event-stream",
      authorization: `Bearer ${token}`,
    },
    body: JSON.stringify({ jsonrpc: "2.0", id: 1, method: "tools/call", params: { name, arguments: args } }),
  });
  const answer = await response.json();
  if (answer.error) {
    throw new Error(`${name}: ${answer.error.message}`);
  }
  const image = answer.result.content.find((c) => c.type === "image");
  if (image) {
    return { picture: Buffer.from(image.data, "base64") };
  }
  const text = answer.result.content.map((c) => c.text).join("\n");
  if (answer.result.isError) {
    throw new Error(`${name}: ${text}`);
  }
  try {
    return JSON.parse(text);
  } catch {
    return text;
  }
}

/** What the mod tells of itself without a token. */
export async function health() {
  return (await send(`${address}/health`)).json();
}
