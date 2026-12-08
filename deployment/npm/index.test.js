// @ts-check
const assert = require("assert");
const createFromBuffer = require("@dprint/formatter").createFromBuffer;
const getPath = require("./index").getPath;

const buffer = require("fs").readFileSync(getPath());
const formatter = createFromBuffer(buffer);

assert.strictEqual(
  formatter.formatText({
    filePath: "file.fs",
    fileText: "let   add x   y=x+y\n",
  }),
  "let add x y = x + y\n",
);
assert.strictEqual(
  formatter.formatText({
    filePath: "file.fsi",
    fileText: "module A\nval   add : int->int->int\n",
  }),
  "module A\n\nval add: int -> int -> int\n",
);
