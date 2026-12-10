<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# UI language selection (v1)

This contract selects the UI language, not formatting, time zone, currency, or identity. It does not change JSON or persisted data. Hosts without a localization policy do not install localization middleware.

1. **Configuration and normalization.** Configure an ordered, nonempty list of distinct BCP 47 UI base tags and a supported default. Use native validation and canonical casing for configuration (including `Intl.getCanonicalLocales` on the client), not native best-fit for matching. Compare ASCII case-insensitively and return the spelling of the supported tag. Before stripping suffixes, reject a concrete tag longer than 35 characters or with more than eight hyphen-separated subtags. Validate the full tag, then strip extensions and private-use suffixes. Private-use-only tags and malformed tags cannot select a UI language. The *candidate base* includes script, region, and other remaining subtags, not just the language.
2. **One concrete candidate.** Try the exact base first. If it doesn't match, try explicit aliases: a whole-tag alias takes precedence over a language alias, which replaces the language and retains the suffix. Follow aliases to their final target; alias configurations must be cycle-free. Try the resulting tag and then RFC 4647 lookup truncation (remove one rightmost subtag at a time, removing any trailing singleton with it). Finally, try a unique eligible supported descendant of the **untruncated** base after aliasing, with a hyphen at the prefix boundary. Excluded tags do not count toward ambiguity; two eligible descendants are ambiguous, so try the next preference. For example, `nb` can select `nb-NO`, and `zh-Hant-HK` can select `zh-Hant`; `fr-CA` cannot select `fr-FR`. There is no automatic `no` → `nb` or conflation with `nn`.
3. **Accept-Language.** Use RFC 9110 quality values. For the combined header, consider at most the first 32 comma-delimited entries (including invalid entries in that limit), and ignore the entire header if it exceeds 8 KiB in UTF-8. Entries without a quality value have weight 1. Ignore invalid entries, including weights outside 0–1 or with more than three fractional digits. The only wildcard is `*`; all other ranges use the same limits, full-tag validation, and stripping as concrete candidates. For example, `fr-u` is invalid and `fr-u-ca` becomes `fr`. Coalesce duplicate ranges by the stripped base, compared case-insensitively and before aliasing, keeping the highest weight and its earliest occurrence. Try positive entries in descending weight, breaking ties by input order. Zero-weight ranges exclude tags with the matching prefix (or all for `*`), unless a more specific positive range covers the tag. Compare the longest prefix at subtag boundaries, considering both the written range and its alias. At equal prefix length, a written match outranks an aliased match; if still tied, the exclusion wins. For example, `no;q=0,nb;q=1` allows `nb` with an alias from `no` to `nb`. Truncation cannot restore an excluded tag. A positive `*` selects the eligible default, then the first eligible supported tag. If no positive entry selects a language, try the next configured provider. After the providers are exhausted, use the eligible default, then the first eligible supported tag, then the configured default if all are excluded. Do not respond with 406. Header exclusions don't veto a separate explicit choice.
4. **Streams and explicit providers.** Accept one decoded `_cratisUiCulture` query value on an SSE or WebSocket handshake, before configured providers. Match it as a concrete tag and exclude the parameter from query argument binding. Ignore invalid, unmatched, or repeated values. With a third-party request context that exposes only the flattened query dictionary, accept its single value if it is a valid tag; repeated values lost by the adapter cannot be detected. Ignore the hint on ordinary HTTP requests and on the built-in SSE subscribe and unsubscribe routes. Arc recognizes the built-in SSE handshake by its route. Request localization runs before a query executes and cannot always know whether it will stream. In other cases Arc uses the host's WebSocket handshake signal or a GET accepting `text/event-stream` with nonzero quality, even if the endpoint ultimately responds without streaming.

   The provider values are `AcceptLanguage`, `QueryString`, and `Cookie`; the default ordered list is `[AcceptLanguage]`. When configured, try providers in the given order, using the first match. `QueryString` reads the decoded `ui-culture` query parameter. `Cookie` reads `.AspNetCore.Culture`, whose value has the format `c=<culture>|uic=<UI culture>` in that order, with no other fields. Percent-encoding is allowed (for example, `c%3Den%7Cuic%3Dfr`); percent-decode the value, without converting `+` to a space. Use `c` only when the `uic` value is empty. Ignore a malformed, unmatched, or repeated culture cookie and try the next provider. If only a parsed cookie dictionary is available, repetitions lost by the adapter cannot be detected.
5. **HTTP metadata.** Localized responses, including errors and SSE handshakes, send `Content-Language` with the selected supported tag. Merge `Accept-Language` into `Vary` when enabled as a provider; preserve existing tokens and `*`. When `Cookie` is enabled, even without a matching cookie, merge `Cookie` into `Vary` and set `Cache-Control: no-store, private`.

## Policy, catalogs, messages, and packs

These sections cover the frontend policy file and the message catalog runtime. A stack without one of them skips its category explicitly, as described under [Conformance cases](#conformance-cases).

### Policy file

The `localization.json` policy is a JSON object. `languages` is an array of BCP 47 tags and `default` is one tag; all are strings. Give each tag canonical casing (`fr-ca` becomes `fr-CA`) and keep the order of `languages`. The canonical tags must be distinct, and the canonical default must be one of them: a parent or a descendant of a supported tag is not enough, so an empty list is invalid. `$schema`, when present, is a string and has no other effect. `aliases`, when present, is an object from requested tags to language tags. Each key and each target is a base tag without extension or private-use subtags, keys are distinct ignoring case, the aliases are cycle-free as in rule 2, and each target equals a supported language ignoring case. `generatedDir`, when present, is a relative path that stays inside the project and is neither the project root nor at or below its top-level `locales` or `node_modules` directory.

Two inputs are outside v1, and this section neither allows nor forbids them: a tag in `languages` or `default` that carries extension or private-use subtags, and a tag whose canonical form replaces a subtag, such as a deprecated language code. Cratis/Arc issue 4111 tracks settling the first.

### Catalog resolution

A catalog is a flat map of full message IDs to templates. It is registered for one canonical tag, either as an app dictionary or as a platform pack. Resolve each message ID on its own. The chain starts with the base of the requested tag (validated and stripped as in rule 1, in canonical casing) and continues with its parents, removing one rightmost subtag at a time. The app default and its parents follow, then `en`; a tag already in the chain is not repeated. A malformed requested tag adds nothing, so the chain starts at the app default. Catalog resolution uses no aliases, siblings or descendants: `fr-CA` never reads `fr-FR`, and `fr` never reads `fr-CA`. At one tag, app dictionaries come before packs, and within each of the two groups a later registration comes first. The tag outranks the source, so a pack for `fr-CA` comes before an app dictionary for `fr`. The stack's built-in English templates come last. The first catalog that contains the message ID and can render its template (see [Message formatting](#message-formatting)) supplies the text, and the result names that catalog's tag. When no catalog does, there is no text and the caller decides what to show.

### Message formatting

Templates use this subset of ICU MessageFormat 1: literal text, `{name}`, `{name, number}`, `{name, plural, …}` with CLDR plural categories, `=n` exact selectors and `#`, `{name, select, …}`, and nesting of these inside `plural` and `select` branches. Arguments are strings and numbers passed by name; arguments a template does not use are ignored. A number is an integer from -9007199254740991 to 9007199254740991, or a non-integer with a magnitude of at least 0.000001. Format with the language of the catalog that supplied the template, not the requested language: a German template falling back to English text uses English plural rules and English number formatting.

- `{name}` inserts a string as is. It inserts a number as the shortest decimal digits that read back as the same double-precision value, with `.` as the decimal separator and no grouping or exponent (`1234.5`), whatever the catalog's language. An argument's text is never parsed as a template.
- `{name, number}` and `#` format the number for the catalog's language, with grouping (`1,234.5` in `en`, `1.234,5` in `de`). The rule covers numbers with at most three fraction digits.
- `plural` selects an `=n` branch that equals the number before the plural category of the catalog's language. A category without a branch uses `other`. `select` compares the argument with the branch names exactly and case-sensitively and otherwise uses `other`. Both require an `other` branch.
- An apostrophe directly before `{` or `}`, or before `#` inside a `plural` branch, starts quoted literal text that ends at the next single apostrophe. Two apostrophes are one literal apostrophe, inside and outside quoted text. An apostrophe directly before any other character except `<` and `>` is literal, and so is an apostrophe at the end of the template. `#` outside `plural` is literal.
- Markup-like text such as `<b>` is literal.

The following are outside v1. These rules neither allow nor forbid them, and a conforming stack may behave differently from the TypeScript client:

- An apostrophe directly before `<` or `>`.
- A boolean argument, in a plain placeholder or anywhere else.
- An integer outside the range above, a non-integer with a magnitude below 0.000001, and a value that is not a finite number.
- A `{name, number}` or `#` value with more than three fraction digits.
- A string passed to `number` or `plural`.
- `selectordinal`, `date`, `time`, number styles and skeletons, and `offset:`.

Cratis/Arc issue 4111 tracks settling the first two. Number cases use only `en` and `de`, whose separators are stable across CLDR versions.

**Missing arguments.** A template cannot be rendered when its syntax is invalid, or when formatting needs an argument that is absent, `null`, or a structured value such as an array or an object. An argument used only in a branch that isn't selected is not needed. A template that cannot be rendered is treated as if its catalog didn't contain the message: resolution continues down the chain described under [Catalog resolution](#catalog-resolution), and when no other catalog renders the message there is no text. Formatting never throws, never returns a partly formatted message, and never leaves a placeholder such as `{name}` in the output.

### Pack manifests

A pack is an object with a `manifest` and `messages`, a flat map of message IDs to strings. The manifest has `catalogFormat` `icu-mf1`, `coverage` `complete` or `partial`, and nonempty strings `product`, `locale`, `coreRange` and `sourceTemplateRevision`. A pack that doesn't have this shape is malformed. `locale` must be a canonical tag and equal the tag the pack is registered for, compared exactly. `coreRange` has exactly the form `>=X.Y.0 <X.(Y+1).0`, with one space and no leading zeros. A known product version must have that major `X` and minor `Y`. Prerelease and build suffixes are ignored, so `25.11.0-pr123.1` is on the `25.11` line. A malformed, mismatched or incompatible pack is refused with one error diagnostic, and resolution continues as if it weren't registered.

For `@cratis/arc`, the checks are unchanged: use the Arc core's version even if the host supplies another Arc version. If a compatible Arc pack's `sourceTemplateRevision` differs from the core's English template revision, report one warning; a compatible Arc pack with the same revision reports nothing.

Any other product uses the version supplied by the host in the optional `products` map on `createCatalogRegistry`, for example `{ '@cratis/event-models': '1.2.3' }`. If the version is missing or cannot be parsed, report one warning and load the pack at pack priority for its locale. The Arc registry does not compare a non-Arc pack's `sourceTemplateRevision` to Arc's. Allowing other products relaxes the former rejection of non-Arc packs and is an additive, minor amendment to v1.

## Conformance cases

Each JSON file is an ordered array of cases with a stable `id` and a `category`. Case IDs are unique across all files, and the filename is not part of the case ID. A consumer keeps two named lists: the categories it runs and the categories it skips because it has no implementation for them. It fails when a case has a category in neither list and when any category in either list loads no case.

| Category | Described by | TypeScript | .NET |
| --- | --- | --- | --- |
| `tag` | Rules 1 and 2 | Runs | Runs |
| `accept-language`, `stream`, `cookie`, `response-headers` | Rules 3 to 5 | Skips | Runs |
| `policy` | Policy file | Runs | Skips |
| `catalog`, `message`, `pack-manifest` | Catalog resolution, Message formatting, Pack manifests | Runs | Skips |

.NET has no reader for `localization.json`, no message catalog runtime and no catalog packs. Its server options (`Cratis:Arc:Localization`) are a separate, stricter artifact that these cases don't describe.

### Language selection cases

Cases in the `tag`, `accept-language`, `stream`, `cookie` and `response-headers` categories have ordered `languages`, a `default`, and the expected selected language in `expect`. `aliases` is an optional map.

- A `tag` case supplies one concrete candidate in `tag`; an unmatched candidate falls back to the configured default.
- `header` is the combined `Accept-Language` value. When `padHeaderToBytes` is present, right-pad the ASCII header with spaces to that size before parsing.
- `transport` defaults to `http`; `sse` and `ws` describe handshakes, `sse-hub` is the built-in SSE GET with no `Accept`, `sse-control` and `sse-control-get` target an SSE control route with POST and GET, and `upgrade-header-only` is not a WebSocket handshake. `hints` lists the decoded values of `_cratisUiCulture` in order; `legacyHint` instead supplies the flattened query dictionary value.
- `providers`, `query`, `cookie`, and `cookieHeader` optionally set the provider order, the decoded `ui-culture` query value, the parsed culture-cookie value, and the raw combined `Cookie` header, respectively.
- `initialHeaders` seeds response headers before localization. `expectHeaders` asserts their final values after localization, including absence when the value is `null`.

### Policy cases

A `policy` case has the parsed content of a `localization.json` file in `policy`. `expect` is `null` for an invalid policy. For a valid one it holds the canonical `languages`, in order, and the canonical `default`.

### Catalog cases

A `catalog` case has the app `default`, the requested `tag`, a `messageId`, optional `args`, and `catalogs` in registration order. Each catalog has a `locale`, a `source` of `app` or `pack`, and its `messages`. Wrap a `pack` catalog in a manifest that is compatible with the running core. `expect` is `null` when there is no text. Otherwise it holds the `text` and the `locale` of the catalog that supplied it. A case without `text` resolves to the built-in English templates, whose wording is not part of the contract: assert only the `locale`.

### Message cases

A `message` case has one template in `message`, the `locale` of the catalog that holds it, and optional `args`. `expect` is the formatted text, or `null` when the template cannot be rendered. Run the case with that catalog alone, so that nothing else can supply the message.

### Pack manifest cases

A `pack-manifest` case has the core's `version` and English `templateRevision` in `core`, the tag the pack is registered for in `locale`, and the `pack`. Optional `products` supplies the host's product versions. `expect.accepted` tells whether the pack's messages are used, and `expect.diagnostic` is `error`, `warning`, or `null` for none. Load the pack through the stack's ordinary pack-loading path with the core's version and template revision set to these values, not to the running package's own. Every pack with a `messages` object carries the `arc.conformance.probe` message with the text `ok`: an accepted pack renders it, and a refused pack renders no text for it.
