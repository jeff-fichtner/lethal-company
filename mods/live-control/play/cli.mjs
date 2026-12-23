// node cli.mjs <tool> [json arguments] [picture file]: calls one tool and prints its answer.
import fs from "node:fs";
import { call } from "./live.mjs";

const [tool, args = "{}", file] = process.argv.slice(2);
const answer = await call(tool, JSON.parse(args));
if (answer?.picture) {
  if (!file) {
    throw new Error("Name a file for the picture");
  }
  fs.writeFileSync(file, answer.picture);
  console.log(file);
} else {
  console.log(typeof answer === "string" ? answer : JSON.stringify(answer, null, 1));
}
