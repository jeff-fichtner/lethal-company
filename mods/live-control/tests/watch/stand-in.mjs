// Stands in for the game in try-watch.ps1: does one thing with the network and ends by itself.
import net from "node:net";
import os from "node:os";
import dgram from "node:dgram";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const LIVES = 25_000;
const kind = process.argv[2];
const outward = Object.values(os.networkInterfaces()).flat().find((a) => a.family === "IPv4" && !a.internal)?.address;
if (!outward) {
  throw new Error("This machine has no address but its own, so nothing here can look like a way out");
}

const act = {
  quiet() {
    const server = net.createServer((c) => c.on("error", () => {}));
    server.listen(0, "127.0.0.1", () => net.connect(server.address().port, "127.0.0.1").on("error", () => {}));
    dgram.createSocket("udp4").bind(0, "127.0.0.1");
    net.createServer().listen(0, "::1");
  },
  listen: () => net.createServer().listen(0, outward),
  connect() {
    const server = net.createServer((c) => c.on("error", () => {}));
    server.listen(0, outward, () => {
      // Without the server the connection stands alone.
      net.connect(server.address().port, outward, () => server.close()).on("error", () => {});
    });
  },
  udp: () => dgram.createSocket("udp4").bind(0, outward),
  child: () => spawn(process.execPath, [fileURLToPath(import.meta.url), "udp", "at-once"], { stdio: "ignore", windowsHide: true }),
}[kind];

// Late enough for the watch to see it well first.
setTimeout(act, process.argv[3] === "at-once" ? 0 : 5000);
setTimeout(() => process.exit(0), LIVES);
