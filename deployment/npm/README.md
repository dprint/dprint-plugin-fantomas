# @dprint/fantomas

npm distribution of [dprint-plugin-fantomas](https://github.com/dprint/dprint-plugin-fantomas), which formats F# code with [Fantomas](https://github.com/fsprojects/fantomas).

## Use with the dprint CLI

Requires [dprint](https://dprint.dev/install/) 0.61.0 or later.

Run `dprint add fantomas` or add the package to the `"plugins"` array of a dprint configuration file:

```jsonc
{
  // ...etc...
  "plugins": [
    "npm:@dprint/fantomas@<version>"
  ]
}
```

## Use with @dprint/formatter

Requires [@dprint/formatter](https://github.com/dprint/js-formatter) 0.6.0 or later.

```ts
import { getPath } from "@dprint/fantomas";
import { createFromBuffer } from "@dprint/formatter";
import * as fs from "fs";

const buffer = fs.readFileSync(getPath());
const formatter = createFromBuffer(buffer);

console.log(formatter.formatText({
  filePath: "file.fs",
  fileText: "let   add x   y=x+y",
}));
```
