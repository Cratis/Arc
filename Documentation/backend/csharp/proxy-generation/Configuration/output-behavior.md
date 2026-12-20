---
title: Output behavior
description: Cratis Arc proxy output settings cover incremental discovery, directory deletion, index files, and orphan-cleanup limitations for MSBuild and CLI.
---

## Defaults by entry point

| Entry point               | Output deletion default                                                               |
| ------------------------- | ------------------------------------------------------------------------------------- |
| NuGet MSBuild integration | `CratisProxiesSkipOutputDeletion=true`: retain the directory and update incrementally |
| Direct executable         | Deletes the output directory unless `--skip-output-deletion` is supplied              |
| Direct executable with `--check` | Compares without writing or deleting the output tree |

Use a dedicated, generated-only directory with one generation owner. Incremental mode does **not** disable orphan cleanup or guarantee preservation of a mixed source tree.

For a non-mutating CI comparison, use [`--check`](../file-index-tracking.md#checking-for-drift). It always discovers artifacts, ignores `--state-file`, and returns `2` for drift (`0` clean, `1` error).

## Incremental discovery

The MSBuild integration defaults `CratisProxiesIncremental` to `true`. It stores `cratis-proxies.state.json` under the project's framework- and configuration-specific `$(IntermediateOutputPath)`. On an unchanged build, the executable checks a content fingerprint and the recorded outputs before loading project assemblies or discovering types. A cache hit prints `Proxies are up to date; skipping discovery` and does not change proxy bytes or timestamps.

The fingerprint includes the target and every managed dependency resolved by the generator, including non-project and local-package assemblies and the resolved Fundamentals assembly, together with their adjacent XML documentation and PDB files. It also includes the dependency manifest, generator identity, resolved runtime paths, command-line settings and file-header template. Replacing a dependency's bytes invalidates the shortcut even when its package version and dependency manifest stay unchanged. Missing or unreadable inputs disable the shortcut.

Every recorded proxy and managed index must still have its saved size, last-write time and SHA-256 content hash. A modified output invalidates the incremental state and reruns generation, even for a same-length edit with a preserved timestamp. Validation reads only the recorded outputs; it does not scan the source tree. Detection does **not** guarantee byte-for-byte restoration: the existing write shortcut trusts inline generated-content hashes and may leave a manual edit in place when that metadata still matches the newly generated content.

Deleting the state file forces discovery on the next build. `dotnet clean` removes it too. To disable the shortcut and always run discovery:

```xml
<PropertyGroup>
    <CratisProxiesIncremental>false</CratisProxiesIncremental>
</PropertyGroup>
```

This does not disable the existing content-hash write shortcut described below. Full generation refreshes state only on success; a failed run never leaves a successful state for its new inputs. A failed or interrupted run keeps the previous run's output inventory in the state file, marked not up to date, so the next successful run still removes proxies it generated before.

## Incremental generation

This fragment belongs inside your existing project:

```xml
<PropertyGroup>
    <CratisProxiesSkipOutputDeletion>true</CratisProxiesSkipOutputDeletion>
</PropertyGroup>
```

The generator compares generated content hashes with inline metadata on existing files. A matching hash lets it skip the write and preserve both filesystem and inline timestamps. Renamed or removed artifacts are still cleaned up by [file tracking](../file-index-tracking.md).

Do not edit generated files manually. The metadata/hash shortcut is not a merge tool, and changes to generated content can be overwritten on later builds.

## Full regeneration

To rebuild a **disposable output directory** from scratch:

```xml
<PropertyGroup>
    <CratisProxiesIncremental>false</CratisProxiesIncremental>
    <CratisProxiesSkipOutputDeletion>false</CratisProxiesSkipOutputDeletion>
</PropertyGroup>
```

:::danger[Full regeneration deletes the entire output directory]
This recursively deletes the entire output directory, including handwritten files and indexes, before writing proxies. Never point this mode at your frontend source root.
:::

Generated metadata embeds the generation time in file content. Deleting existing files prevents the hash shortcut from preserving that timestamp, so unchanged backend contracts can still produce Git diffs on regeneration.

## Index file generation

By default, the generator manages `index.ts` exports for generated files. Disable that update phase with:

```xml
<PropertyGroup>
    <CratisProxiesSkipIndexGeneration>true</CratisProxiesSkipIndexGeneration>
</PropertyGroup>
```

This skips barrel creation/update, **not deletion**. Full output deletion still removes indexes, and orphan-directory cleanup can delete an `index.ts` that holds only comments and relative re-exports even when this property is true. Cleanup keeps an `index.ts` with any other statement. Keep a handwritten public barrel outside the generator's output tree if you need ownership isolation.

## File tracking limitation

`CratisProxiesSkipFileIndexTracking` is still exposed by the build package and forwards `--skip-file-index-tracking`. The current executable **does not parse that flag**. Setting it to `true` does not disable metadata scanning or stale-file deletion. There is no supported orphan-cleanup opt-out in the current executable.

The old JSON file index and `--project-directory` setting are not used by current tracking. See [file tracking and preservation limits](../file-index-tracking.md) before changing cleanup settings.

## Direct executable

CLI examples in this section assume `proxygenerator` is an application-provided alias or wrapper for the packaged .NET executable; the build package does not install that shell command. The first arguments are the compiled assembly path, output path, and optional namespace segment count.

```bash
proxygenerator assembly.dll output-path --skip-output-deletion --skip-index-generation
```

This retains the output directory and skips barrel updates. Without `--state-file` the generator owns nothing it did not write in this run, so orphaned proxies are kept; this protects output trees shared with other projects.

For a dedicated, generated-only output root, add `--owns-output-directory` to remove every orphaned proxy carrying the generated marker, with or without a state file:

```bash
proxygenerator assembly.dll output-path --skip-output-deletion --owns-output-directory
```

:::danger
`--owns-output-directory` deletes every marked proxy under `output-path` that this run did not generate. Barrel cleanup still requires a creation record from `--state-file`. Never use this option in a shared or frontend source tree.
:::

The MSBuild equivalent is opt-in and defaults to `false`:

```xml
<PropertyGroup>
    <CratisProxiesOwnsOutputDirectory>true</CratisProxiesOwnsOutputDirectory>
</PropertyGroup>
```

Direct executable calls always discover types unless given `--state-file=<path>`. To opt in explicitly:

```bash
proxygenerator assembly.dll output-path --skip-output-deletion --state-file=obj/proxies.state.json
```

Choose a state file outside the generated output directory and use a separate file for each target framework, configuration and generation owner. Calls without `--state-file` cannot record barrel creation, so orphan cleanup leaves barrels in place.
