# AtomUI Agent Docs

Use `atomui-agent-docs` to extract per-assembly knowledge from a product repository, merge product knowledge bundles, and maintain translated member descriptions. It also renders and publishes versioned Agent Docs libraries. The tool runs separately from the product build.

Install the first preview with:

```sh
dotnet tool install AtomUI.Tools.Agent.Docs --version 1.0.0-preview.1
```

```text
atomui-agent-docs extract <repository> [--work-dir <path>] [--project <path>]... [--target-framework <tfm>]
atomui-agent-docs tokens capture <repository> [--work-dir <path>] [--product <id>]...
atomui-agent-docs tokens <repository> [--build-receipt <file>] [--product <id>]...
atomui-agent-docs plan <repository> <library> [--work-dir <path>] [--product <id>]... [--product-version <version>] [--publish]
atomui-agent-docs bundle <repository> [<library>] [--work-dir <path>] [--product <id>]... [--product-version <version>] [--source-commit <hash>] [--plan <json>]
atomui-agent-docs generate <repository> <library> [--plan <json>] [--allow-dirty | --force]
atomui-agent-docs generate --rerender <library> --product <id> --product-version <version>
atomui-agent-docs verify <repository> <library>
atomui-agent-docs run <library> <repository>...
atomui-agent-docs i18n sync --pending <dir|file.tsv> --xlf <path> --culture <culture>
atomui-agent-docs i18n check --xlf <path> --manifest <knowledge.json>
```

Product projects reference `AtomUI.Tools.Agent.Annotations` as a private dependency and use `Properties/LLMsExports.cs` for export declarations. Restore the product's normal dependencies before extraction. The tool loads the product's configured SDK and projects using `docs/agent/agent.config.json` and writes manifests under `.agent-docs/knowledge/` by default.

`bundle` reads extracted manifests from `<work-dir>/knowledge/` and Token snapshots from
`<work-dir>/tokens/<Product>/token-values.json`. It writes `<work-dir>/bundles/<Product>/<version>/bundle.json`.
Omit the library path for an offline first release.

For sparse checkout, provide the library root manifest and each registered product manifest, then capture the JSON from
`plan`. Check out its `readPaths` from the same library revision and pass the saved JSON to `bundle --plan`.
The `writeDirectories` are reserved for publication.

For sparse publication use the read paths from `plan --publish` as well as its merge paths. Re-render and force
rebuild require the complete target version directory. Use `--allow-dirty` for a local rehearsal with no recorded
source commit. For Token products, run `extract` and `tokens capture` on the same clean checkout before `run`. The capture command reuses matching evidence or builds the selected projects with their resolved framework and configuration.
