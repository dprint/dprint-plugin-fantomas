# dprint-plugin-fantomas

[![npm version](https://img.shields.io/npm/v/@dprint/fantomas.svg)](https://www.npmjs.com/package/@dprint/fantomas) [![CI](https://github.com/dprint/dprint-plugin-fantomas/workflows/CI/badge.svg)](https://github.com/dprint/dprint-plugin-fantomas/actions?query=workflow%3ACI)

Wrapper around [Fantomas](https://github.com/fsprojects/fantomas) in order to use it as a dprint plugin for F# code formatting.

## Install

1. Install [dprint](https://dprint.dev/install/) 0.61.0 or later
1. Run `dprint init`
1. Run `dprint add fantomas`

It formats _.fs_, _.fsx_, and _.fsi_ files, with _.fsi_ files parsed as signature files like the Fantomas CLI does. Unlike the Fantomas CLI, it doesn't format _.ml_ and _.mli_ files, since those are usually OCaml. Use dprint's [`"associations"`](https://dprint.dev/config/#associations) property to change this, as in the [configuration example](#configuration).

Like the Fantomas CLI, it leaves a file as it was when the formatted code would no longer be valid F#.

## Configuration

Specify a "fantomas" configuration property in _dprint.json_ if desired:

```jsonc
{
  // etc...
  "fantomas": {
    "lineWidth": 100,
    "multilineBracketStyle": "stroustrup",
    // also format .ml and .mli files
    "associations": ["**/*.ml", "**/*.mli"]
  }
}
```

The properties are Fantomas' settings in camel case (ex. `fsharp_space_before_colon` is `spaceBeforeColon`), except for these, which use dprint's names and the global configuration when not specified:

| Property      | Fantomas setting  | Default                                         |
| ------------- | ----------------- | ----------------------------------------------- |
| `lineWidth`   | `max_line_length` | `120`                                           |
| `indentWidth` | `indent_size`     | `4`                                             |
| `newLineKind` | `end_of_line`     | `"auto"` (the last newline in the file is used) |

The values of `recordMultilineFormatter` and `arrayOrListMultilineFormatter` are also in camel case (`"characterWidth"` or `"numberOfItems"`). Fantomas only indents with spaces, so the global `useTabs` is ignored. See the [configuration schema](https://plugins.dprint.dev/dprint/dprint-plugin-fantomas/latest/schema.json) for every property.

The plugin doesn't read _.editorconfig_ files because dprint plugins don't have access to the file system, so configure it in the dprint configuration file instead.

## Development

The plugin is compiled to a Wasm module using [NativeAOT-LLVM](https://github.com/dotnet/runtimelab/tree/feature/NativeAOT-LLVM).

1. Run the tests with `dotnet test`
1. Install version 29 of the [WASI SDK](https://github.com/WebAssembly/wasi-sdk/releases) and set the `WASI_SDK_PATH` environment variable to its directory.
1. Run `dotnet publish DprintPluginFantomas -c Release -r wasi-wasm`, which creates _DprintPluginFantomas/bin/Release/net10.0/wasi-wasm/publish/dprint-plugin-fantomas.wasm_
1. Reference the path to the _.wasm_ file in the `"plugins"` array of a dprint configuration file to try it out.
1. Update the generated configuration schema at _deployment/schema.json_ by running `dotnet test` with the `UPDATE=1` environment variable.
1. Run the tests that format with the _.wasm_ file in dprint by setting the `DPRINT_FANTOMAS_WASM_PATH` environment variable to its absolute path and running `dotnet test --filter TestCategory=Wasm`. These use the `dprint` on the path or the executable at the `DPRINT_PATH` environment variable.

Things to know about the Wasm module:

- dprint only provides the WASI preview 1 functions to Wasm plugins, so the module must not import anything else. The feature switches in the project file keep code that would import other functions out of the module.
- The module has no threads, so the plugin calls the synchronous functions underneath Fantomas' asynchronous API (exposed with [Krafs.Publicizer](https://github.com/krafs/Publicizer)). `Async.RunSynchronously` and `Async.Parallel` would wait forever.
- The publish step compiles a copy of `Fantomas.FCS` whose lexer table initializers were split into small methods by _tools/SplitArrayInitializers_. As one method each, wasmtime takes over twenty minutes to compile them when dprint first loads the plugin.

### Releasing

Run the [release workflow](https://github.com/dprint/dprint-plugin-fantomas/actions/workflows/release.generated.yml), which bumps the version and pushes a tag. The CI workflow then publishes the GitHub release and the npm package for the tag.
