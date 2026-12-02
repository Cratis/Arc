---
title: Validation extraction
description: Cratis Arc projects a supported subset of FluentValidation rules and DataAnnotations into TypeScript validators; server validation remains authoritative.
---

Generated validators provide early feedback without duplicating simple rules by hand. They are a **projection of a supported subset**, not an equivalent execution of arbitrary backend validation. Keep the server authoritative: missing client rules do not mean a request is valid, and a local validation result does not establish server authorization.

## Prerequisite and extraction flow

First define a discoverable [command](../commands/index.md) or [query](../queries/index.md). A DTO and validator alone do not create an endpoint or a proxy. Controller-based DTOs are supported when used by a discovered controller endpoint; model-bound types need their normal endpoint declarations.

The executable loads the compiled model, finds a matching validator, and instantiates it to inspect its rules. It also reads supported DataAnnotations. For command model/DTO properties and model-bound query parameters, extraction uses this per-member precedence:

1. Extractable rules from the explicit FluentValidation validator take precedence.
2. Direct concept-property/parameter rules are additive, with identical rules deduplicated.
3. DataAnnotations contribute only where neither of the above has contributed rules for that member.

Validator discovery walks the full base-type hierarchy of concrete validators, so direct inheritance from `AbstractValidator<T>` is not required. Supported hierarchies include `AbstractValidator<T>`, `BaseValidator<T>`, `DiscoverableValidator<T>`, `CommandValidator<T>`, `QueryValidator<T>`, and `ConceptValidator<T>`, including your own intermediate base classes. The generator searches the generated assembly, the model's assembly, and managed application dependencies that reference `Cratis.Arc.Core` directly or indirectly; framework assemblies are excluded. Shared validators in those dependencies can therefore contribute rules.

The generator selects one validator per model, not an aggregate. A validator implementing `IDiscoverableValidator<T>` takes precedence over plain validators; more than one discoverable validator for the same model fails generation. If none is discoverable, the generator selects the first matching validator ordered by full type name using ordinal comparison. Validators must have a public constructor and be constructible during extraction, subject to the construction limits below.

Controller-based queries use a separate lookup: the generator selects the first DTO whose properties match **all method parameters**, with the same property count, case-insensitive names, and identical types, preferring DTO names containing `Query` (case-insensitive). This lookup includes all method parameters, not just client-facing ones. It extracts rules from the selected DTO, including its supported annotations and concept-property rules. Direct parameter annotations are extracted only if that DTO contributes **no rules at all** (or no DTO matches), rather than as a per-parameter fallback. For example, one DTO rule on `Name` prevents a direct `[Required]` annotation on another parameter from being projected. Direct concept parameters are not independently projected; matching DTO concept properties can contribute rules through DTO extraction.

## FluentValidation rule reference

| Backend rule              | Emitted TypeScript rule                                 |
| ------------------------- | ------------------------------------------------------- |
| `NotEmpty()`              | `notEmpty()`                                            |
| `NotNull()`               | `notNull()`                                             |
| `EmailAddress()`          | `emailAddress()`                                        |
| `MinimumLength(n)`        | `minLength(n)`                                          |
| `MaximumLength(n)`        | `maxLength(n)`                                          |
| `Length(min, max)`        | `length(min, max)`                                      |
| `Length(n)`               | `length(n, n)`                                          |
| `Matches(pattern)`        | `matches(pattern)` with a JavaScript regular expression |
| `GreaterThan(n)`          | `greaterThan(n)`                                        |
| `GreaterThanOrEqualTo(n)` | `greaterThanOrEqual(n)`                                 |
| `LessThan(n)`             | `lessThan(n)`                                           |
| `LessThanOrEqualTo(n)`    | `lessThanOrEqual(n)`                                    |

Comparisons require **numeric constant** values. Cross-property comparisons and nonnumeric constants, such as date sentinels, are not projected. DateOnly, DateTime, and DateTimeOffset ordering stays server-side: JavaScript dates lose .NET tick precision, and Arc emits no client clock rule. For date-time inputs that must identify an instant, use [explicit-offset binding](../commands/input-binding.md#require-explicit-date-time-offsets). A .NET regex pattern must also be valid and meaningful in JavaScript; extraction is not a regex-language translation.

## A complete command declaration

This C# file can be added to an existing Arc backend with FluentValidation available. It is a minimal response-bearing command, not a persistence example:

```csharp
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Validation;
using Cratis.Concepts;
using FluentValidation;

namespace MyApp.Contacts;

public record ContactName(string Value) : ConceptAs<string>(Value)
{
    public static readonly ContactName NotSet = new(string.Empty);
}

public record ContactAge(int Value) : ConceptAs<int>(Value)
{
    public static readonly ContactAge NotSet = new(0);
}

public record EmailAddress(string Value) : ConceptAs<string>(Value)
{
    public static readonly EmailAddress NotSet = new(string.Empty);
}

public class EmailAddressValidator : ConceptValidator<EmailAddress>
{
    public EmailAddressValidator() => RuleFor(email => email.Value)
        .NotEmpty().WithMessage("Email address is required")
        .EmailAddress();
}

[Command]
public record RegisterContact(ContactName Name, EmailAddress Email, ContactAge Age)
{
    public string Handle() => Name.Value.Trim();
}

public class RegisterContactValidator : CommandValidator<RegisterContact>
{
    public RegisterContactValidator()
    {
        RuleFor(contact => contact.Name).NotEmpty().MinimumLength(2).MaximumLength(50);
        RuleFor(contact => contact.Age).GreaterThanOrEqualTo(18);
    }
}
```

`EmailAddressValidator` owns the email invariant wherever that concept appears; the command validator owns this registration's name-length and minimum-age rules. Arc's `CommandValidator` inherits a concept-aware `RuleFor` overload that unwraps `ContactName` and `ContactAge`, so these FluentValidation chains operate on `string` and `int`. Keep each concept in its own file in your application; they are grouped here to make the example self-contained.

Build with the [generator configured](getting-started.md). A successful checkpoint is a generated `RegisterContact` proxy with an `IRegisterContact` interface and attached `RegisterContactValidator`. The response remains an ordinary string; Chronicle is not involved.

This is an **excerpt from its generated validator constructor**, not a separate file to maintain:

```typescript
this.ruleFor((c) => c.age).greaterThanOrEqual(18);
this.ruleFor((c) => c.email)
    .notEmpty()
    .withMessage('Email address is required');
this.ruleFor((c) => c.email).emailAddress();
this.ruleFor((c) => c.name).notEmpty();
this.ruleFor((c) => c.name).minLength(2);
this.ruleFor((c) => c.name).maxLength(50);
```

Each extracted rule gets its own statement. Rules with Error severity use the client's default and emit no `.withSeverity` call; `.WithSeverity(Severity.Warning)` and `.WithSeverity(Severity.Info)` emit `.withSeverity(2)` and `.withSeverity(1)`. Every generated command uses these rule severities: without `[BlockOnValidationSeverity]`, only Error rules block locally; with it, rules at or above the declared severity block. The generator also reads an assembly-level `[BlockOnValidationSeverity]` on the command's own assembly when neither the command nor a base type declares one. A runtime-dependent `.WithSeverity(...)` delegate cannot be projected faithfully: the generator omits that rule from client validation so it cannot incorrectly block a request, and the server evaluates it on the request. Previously generated proxies without per-rule severities retain their existing Error default. If your application changes FluentValidation's `ValidatorOptions.Global.Severity`, generated proxies still assume Error for rules without explicit severity: extraction runs at build time, not under the request's global settings. The command template attaches the validator automatically, so you do not instantiate a second validator in the component.

## DataAnnotations reference

| Attribute                                  | Emitted rule                                                                             |
| ------------------------------------------ | ---------------------------------------------------------------------------------------- |
| `[Required]`                               | `notEmpty()`                                                                             |
| `[EmailAddress]`                           | `emailAddress()`                                                                         |
| `[MinLength(n)]`                           | `minLength(n)`                                                                           |
| `[MaxLength(n)]`                           | `maxLength(n)`                                                                           |
| `[StringLength(max)]`                      | `maxLength(max)`                                                                         |
| `[StringLength(max, MinimumLength = min)]` | `length(min, max)` for positive limits                                                   |
| `[Range(min, max)]`                        | `greaterThanOrEqual(min)` and `lessThanOrEqual(max)`                                     |
| `[RegularExpression(pattern)]`             | `matches(pattern)`                                                                       |
| `[Url]`                                    | `url()`                                                                                  |
| `[Phone]`                                  | `phone()`                                                                                |
| `[CreditCard]`                             | `creditCard()` is emitted, but the current client rule builder does **not** implement it |

:::caution[CreditCard validation is not generated correctly]
`[CreditCard]` currently exposes a generator/client gap: the emitted call fails TypeScript checking against Arc's current validation API. Do not treat it as supported client validation or manually repair the generated file. Keep server enforcement and account for this limitation before adopting that annotation in a generated endpoint.
:::

These mappings are not full attribute-semantic parity. For example, `Required.AllowEmptyStrings` is not projected. Use the numeric two-argument `Range` overload for these examples; the extractor does not interpret the type/string overload as typed limits. Literal `ErrorMessage` values are read, but resource-based message resolution is not reproduced.

The following alternative deliberately uses primitive properties to demonstrate annotation extraction at an endpoint boundary. Attributes such as `[Url]` and `[Phone]` target primitive values; do not move them unchanged onto concept objects and assume equivalent server behavior. Prefer named concepts with `ConceptValidator<T>` for normal application-domain contracts, as above.

A complete annotation-focused command declaration:

```csharp
using System.ComponentModel.DataAnnotations;
using Cratis.Arc.Commands.ModelBound;

namespace MyApp.Contacts;

[Command]
public record CheckContact(
    [property: Required(ErrorMessage = "Name is required")] string Name,
    [property: Url] string Website,
    [property: Phone] string PhoneNumber)
{
    public string Handle() => Name;
}
```

After generation, its validator constructor contains these statements (an **output excerpt**):

```typescript
this.ruleFor((c) => c.name)
    .notEmpty()
    .withMessage('Name is required');
this.ruleFor((c) => c.phoneNumber).phone();
this.ruleFor((c) => c.website).url();
```

`url()` and `phone()` are dedicated client APIs, not the previously documented handwritten regular expressions.

## Messages and deferred factories

A literal `.WithMessage("Email address is required")` can be emitted as `.withMessage('Email address is required')`. A deferred `.WithMessage(contact => ...)` factory is **not evaluated or projected**. The rule can still be extracted, with the client rule's default message.

The generator runs at build time, outside the request's culture, tenant, and ambient state. Evaluating a factory there would freeze the wrong context into the proxy. If exact server-resolved wording is essential, use [server mode](#choosing-where-rules-run) rather than expecting the client to evaluate a factory.

This distinction matters because a blocking client validation result can suppress the request: the server then has no opportunity to resolve a different message. See [frontend validation](../../../frontend/core/validation/index.md) for rule behavior and severity handling.

## Choosing where rules run

By default, `mirrored` mode generates the same client rule validators as before. A blocking mirrored rule can stop the request and show build-time wording instead of a message resolved in the server's request locale.

To let the server evaluate those rules, set this property in the backend project and regenerate:

```xml
<PropertyGroup>
    <CratisProxiesClientValidation>server</CratisProxiesClientValidation>
</PropertyGroup>
```

For direct tool calls, pass `--client-validation=server`. Both entry points accept `mirrored` and `server`; changing the option invalidates incremental generation.

Server mode removes the generated validator classes, instances, and imports from commands, queries, and observable queries. Before switching, remove or replace any application imports of those generated validator classes. Required-property descriptors, required query parameters, route argument checks, severity policies, and server endpoints do not change. Handwritten client validators still run. Projection reports describe what the generator **can** mirror, even when emission is disabled.

## Query and concept validation

Model-bound query extraction combines a convention-matched argument model's validator, direct concept-parameter validators, and parameter annotations using the same precedence rules. The generated type is `QueryNameParameters`, and its validator derives from `QueryValidator<QueryNameParameters>`. A standalone `SearchUsersQuery` DTO with a validator does not by itself define a query; connect it through the [query argument-model convention](../queries/validation.md).

One-shot queries validate before `perform()`. Observable queries also validate before `subscribe()`; a rejected subscription delivers an invalid `QueryResult` to its callback without opening a connection.

For a direct `ConceptAs<T>` property on an extracted command/query DTO, or a direct model-bound query parameter, the primitive representation receives extractable rules from its concept validator. Controller query parameters require a matching DTO concept property as described above. Nullable concept members omit inferred presence rules (`notEmpty` and `notNull`) unless the property or parameter itself has `[Required]`, but retain other inferred rules, such as `maxLength` and `emailAddress`, which accept null or undefined. Explicit model rules and annotations still apply under the precedence rules above. For both model-bound and controller queries, the actual parameter's optionality governs inferred rules even when its argument model has different nullable-reference annotations. Concepts nested inside deeper object graphs are not recursively projected by this mechanism. See [backend validation](../commands/validation.md) for server enforcement.

## Reporting client validation projection

Use the direct proxy-generator executable to explain the validation available in a generated client. With the packaged tool and compiled backend available at these paths, run:

```bash
dotnet Cratis.Arc.ProxyGenerator.dll bin/Release/net10.0/MyApp.dll frontend/generated --validation-report=text
```

Include your normal generation options. `--validation-report=text` prints the report after normal progress; `--validation-report=json` emits only one JSON document on stdout. Both still generate proxies. To save JSON separately without changing console output, choose a destination outside the proxy output tree:

```bash
dotnet Cratis.Arc.ProxyGenerator.dll bin/Release/net10.0/MyApp.dll frontend/generated --validation-report-file=artifacts/validation.json
```

The destination must not equal or be inside `frontend/generated`, even after path normalization, and must not be an existing directory. Its parent directory is created if needed. The report is written atomically only after generation succeeds; a failed run leaves an existing report untouched. Both report options may be used together. Exit codes remain `0` for success and `1` for errors. Report omissions alone are not errors. Combining `--check` with either report option is a usage error (`1`); run [drift checking](file-index-tracking.md#checking-for-drift) separately. `--state-file` is ignored with a stderr notice so reporting always discovers validation.

JSON uses `schemaVersion: 1` and a `records` array. Each flat record contains `endpoint` (`kind`, `name`, `route`), `member` (camelCase or `null` for a type-level decision), coarse `ruleKind`, `source`, `outcome`, `reason`, and `severity` (known numeric severity or `null`). Records are ordered by endpoint, member, rule kind, outcome, reason, source and severity. Sources are `validator`, `concept`, or `data-annotation`; outcomes are `projected` or `omitted`.

For example, a projected required rule has this shape:

```json
{
  "schemaVersion": 1,
  "records": [{
    "endpoint": { "kind": "command", "name": "RegisterUser", "route": "/api/users/register" },
    "member": "name",
    "ruleKind": "required",
    "source": "validator",
    "outcome": "projected",
    "reason": "projected",
    "severity": 3
  }]
}
```

| Reason | Meaning |
| --- | --- |
| `projected` | A supported validator or annotation contributes a client rule |
| `server-only-block-condition` | A block `When`/`Unless` requires server context |
| `server-only-chained-condition` | A chained synchronous condition cannot be projected |
| `server-only-async-condition` | An asynchronous condition cannot be projected |
| `unsupported-validator` | The validator or comparison value has no client mapping |
| `concept-contribution-projected` | A concept validator contributes a client rule |
| `concept-condition-server-only` | A concept rule has a condition and stays server-side |
| `optional-concept-presence` | Presence rules are omitted for an optional concept member |
| `overridden-annotation` | Explicit or concept rules take precedence over the annotation |
| `no-projectable-rules` | The endpoint has no client-projectable rules |

Unknown runtime-dependent severity is reported as `null`, without invoking its delegate; extraction still emits the descriptor. The report does not claim that a rule was omitted merely because its severity is unknown.

Reports contain no messages, patterns, literal rule arguments, documentation, exception details, or arbitrary validator names. Reporting observes the existing extraction pass without invoking predicates, conditions, message factories, or dynamic severity delegates, and without constructing validators again. Normal extraction still loads trusted assemblies and constructs validators: only use assemblies you would build and run. Reporting does not change generated proxy bytes.

This is a report of inspected extraction decisions, not an exhaustive inventory of server rules or proof of client/server parity. **Server validation remains authoritative**; do not weaken it to match a client report.

## Limitations to account for

- `Must`, `MustAsync`, custom validators, and dependency-backed business checks are not translated into browser logic.
- Conditional rules (`When`/`Unless`, including `WhenAsync`/`UnlessAsync`, block or chained) are omitted from client validation and enforced only on the server. Unconditional components in the same chain can still be projected.
- Rule sets, cascade behavior, runtime-dependent severity, and other FluentValidation execution semantics are not reproduced by the emitted rule statements. Inspect and test generated behavior rather than assuming full server parity.
- Nested object/collection validation is not a general object-graph translation. Keep server-only rules in an appropriate server-only form and test boundary values against both client and server.
- Constructors run during extraction. A parameterless constructor is preferred; otherwise reference dependencies are passed as `null` and value dependencies receive default values. Assemblies that validator code loads are resolved from the application's own `deps.json` and output folder, so a dependency the application can load at runtime is also available during extraction. Generation fails if a discovered validator's rules cannot be extracted, for example because its constructor throws, a dependency or assembly cannot be loaded, or the FluentValidation descriptor API is unsupported. The error names the validator and the root cause. Validators for types excluded from generation are not run. A successful build no longer silently omits rules because extraction failed; the translation limitations above still apply.
- Do not perform I/O or dereference services while constructing rules. Capturing a service for a deferred server predicate is different from calling it in the constructor.

After changing validation, inspect the generated validator and test accepted/rejected values in both layers. Do not manually patch generated files or replace server validation with client checks.
