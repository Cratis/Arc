---
title: Proxy generator configuration
description: Configure the Cratis Arc C# proxy generator with MSBuild properties and mapping items, including defaults and direct executable differences.
---

Configure generation through properties and items **inside the existing `.csproj`'s `Project` element**. The examples in these reference pages are project fragments, not standalone project files. Item `Include` values supply MSBuild identities; the generator consumes each item's named metadata.

## Choose a topic

- [Basic options](basic.md): output path, namespace segments, source-file grouping, decorators.
- [Library mode](library-mode.md): collect models beyond endpoint references; separate CLI interface output.
- [Emit interfaces](emit-interfaces.md): plain interfaces with no decorators and no runtime dependency.
- [Proxy file suffix](proxy-file-suffix.md): name generated files `Name.proxy.ts` to tell them apart from hand-written TypeScript.
- [Type exclusions](type-exclusions.md): omit types or namespace patterns.
- [Namespace roots](namespace-roots.md): remap output folders without changing API routes.
- [Slice location](slice-location.md): the module, feature and slice of each command and query, on the backend and on generated proxies.
- [Assembly-to-package mappings](assembly-package-mappings.md): import shared model packages.
- [Type mapping](../type-mapping.md): primitive mappings and `TypeToTsType` overrides.
- [Routing](routing.md): conventional model-bound route options and runtime alignment.
- [Output behavior](output-behavior.md): incremental writes, full deletion, and cleanup limitations.

## Framework selection

React output is the default and is unchanged when this setting is omitted. For a non-React client, set:

```xml
<PropertyGroup>
  <CratisProxiesFramework>none</CratisProxiesFramework>
</PropertyGroup>
```

The executable accepts `--framework=none` or `--framework=react`; other values fail before generation. An MSBuild command-line override such as `-p:CratisProxiesFramework=none` takes precedence over the project setting.

`none` emits the same command, query and observable-query classes, metadata, routes, validation and models, but without React imports or hook helpers (`use`, paging, suspense and change-stream hooks). Use their imperative `execute()`, `perform()` and `subscribe()` APIs with `@cratis/arc`; `@cratis/arc.react` is not required by these proxies. Changing the selection invalidates incremental generation state. This setting is independent of `CratisProxiesEmitInterfaces` and does not turn runtime proxy classes into interfaces.

## MSBuild reference

| Property or item | Default / required metadata | Topic |
| --- | --- | --- |
| `CratisProxiesOutputPath` | Empty disables generation | [Basic](basic.md) |
| `CratisProxiesSuppressOutputPathMessage` | Off unless `true`; silences the build message printed when `CratisProxiesOutputPath` is empty | [Basic](basic.md) |
| `CratisProxiesEndpointGroup` | Empty generates the default group; a name generates that group's model-bound commands and queries instead | [Endpoint groups](../../endpoint-groups.md#discovery-and-proxies) |
| `CratisProxiesSkip` (alias `DisableProxyGenerator`) | Off unless `true`; skips generation for that build, for example on the command line with `-p:CratisProxiesSkip=true` | [Basic](basic.md) |
| `CratisProxiesSegmentsToSkip` | Empty resolves to `0` | [Basic](basic.md) |
| `CratisProxiesUseSourceFileAsOutputFile` | Off unless `true` | [Basic](basic.md) |
| `CratisProxiesLibraryMode` | `false` | [Library mode](library-mode.md) |
| `CratisProxiesEmitInterfaces` | `false` | [Emit interfaces](emit-interfaces.md) |
| `CratisProxiesFramework` | `react`; `none` omits framework adapters | [Framework selection](#framework-selection) |
| `CratisProxiesUseProxyFileSuffix` | `false` | [Proxy file suffix](proxy-file-suffix.md) |
| `ExcludeType` item | `Include`, `TypeName` | [Exclusions](type-exclusions.md) |
| `ExcludeNamespace` item | `Include`, `Namespace` | [Exclusions](type-exclusions.md) |
| `NamespaceRoot` item | `Include`, `Namespace`, `Folder` (may be empty) | [Namespace roots](namespace-roots.md) |
| `AssemblyToPackageMapping` item | `Include`, `Assembly`, `Package` | [Package mappings](assembly-package-mappings.md) |
| `TypeToTsType` item | `Include`, `TypeName`, `TsType`; optional `Package` | [Type mapping](../type-mapping.md) |
| `CratisProxiesSkipCommandNameInRoute` | `false` | [Routing](routing.md) |
| `CratisProxiesSkipQueryNameInRoute` | `false` | [Routing](routing.md) |
| `CratisProxiesApiPrefix` | `api` | [Routing](routing.md) |
| `CratisProxiesIncremental` | `true`; skip discovery when inputs and recorded outputs match | [Output behavior](output-behavior.md) |
| `CratisProxiesSkipIndexGeneration` | Off unless `true` | [Output behavior](output-behavior.md) |
| `CratisProxiesSkipOutputDeletion` | `true` in MSBuild; direct executable differs | [Output behavior](output-behavior.md) |
| `CratisProxiesOwnsOutputDirectory` | `false` | [Output behavior](output-behavior.md) |
| `CratisProxiesSkipFileIndexTracking` | `false`; setting `true` is currently ignored by the executable | [Output behavior](output-behavior.md) |
