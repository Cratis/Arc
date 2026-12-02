---
title: Localize request UI culture in Cratis Arc
description: Negotiate the language of validation messages and other resources without changing the formatting culture for an ASP.NET Core Arc host.
---

Arc can choose the UI culture for each HTTP request while keeping number and date formatting invariant. This is opt-in. Without `ArcOptions.Localization`, Arc does not negotiate a culture or add a `Content-Language` header.

## Configure request localization

```csharp
using Cratis.Arc;

var builder = WebApplication.CreateBuilder(args);
builder.AddCratisArc(configureOptions: options =>
{
    options.Localization = new()
    {
        SupportedUICultures = ["en", "nb-NO"],
        DefaultUICulture = "en"
    };
});

var app = builder.Build();
app.UseCratisArc();
await app.RunAsync();
```

You can also set `Cratis:Arc:Localization` in [configuration](../configuration/keys.md#core):

```json
{
  "Cratis": {
    "Arc": {
      "Localization": {
        "SupportedUICultures": ["en", "nb-NO"],
        "DefaultUICulture": "en"
      }
    }
  }
}
```

Use distinct, canonical .NET culture names, such as `nb-NO`, and include the default in the supported list. Invalid options stop startup. Formatting uses `CultureInfo.InvariantCulture` unless you set `FormattingCulture` to a canonical culture name. Even then, that culture is fixed for every request: a client's language never selects a formatting culture or a time zone. JSON formats still follow the serializer's contract.

## How Arc picks a language

By default Arc reads only `Accept-Language`, in descending quality (`q`) order with header order breaking ties. It skips malformed values, zero weights, and the wildcard. It looks for an exact match (case-insensitive), a supported parent, or a unique supported regional match. For example, `nb` can select `nb-NO` when `nb-NO` is the only supported `nb` variant. If nothing matches, Arc uses `DefaultUICulture`.

For explicit overrides, set `Providers` to a nonempty list in priority order, for example `["QueryString", "Cookie", "AcceptLanguage"]`. In C#, the identifiers are members of `Cratis.Arc.Localization.RequestCultureProvider`. An unsupported value falls through to the next provider.

| Provider | Request value |
| --- | --- |
| `QueryString` | The `ui-culture` parameter, for example `?ui-culture=nb-NO`. |
| `Cookie` | The `.AspNetCore.Culture` cookie, for example `c%3Den%7Cuic%3Dnb-NO`. Arc uses `uic` (or `c` if `uic` is empty) for UI culture only, not formatting. |
| `AcceptLanguage` | The `Accept-Language` header. |

The Arc client uses the reserved `_cratisUiCulture` query parameter on observable-query WebSocket and SSE URLs because browser stream APIs cannot set `Accept-Language`. When localization is enabled, a tag that exactly matches a supported culture (ignoring case) takes precedence for the stream; other values fall through to the configured providers. The parameter does not bind as a query argument.

Arc sends the selected `Content-Language`, sets `Vary: Accept-Language` when that provider is enabled, and prevents caches from storing responses when the cookie provider is enabled.

## Middleware placement and validation

`UseCratisArc()` installs localization before Arc endpoints. If earlier middleware or non-Arc routes need the culture, call `app.UseCratisRequestLocalization()` before them. A later `UseCratisArc()` call won't install it twice. Use this in place of the [invariant request middleware](invariant-culture.md) or any other request localization middleware; do not run two policies in the same pipeline.

During the request, the selection becomes `CultureInfo.CurrentUICulture`. FluentValidation's built-in messages use that culture unless the application overrides FluentValidation's language. For app-specific messages, let .NET find the localized `.resx` resources at validation time:

```csharp
RuleFor(command => command.Name)
    .NotEmpty()
    .WithMessage(_ => ValidationMessages.NameRequired);
```

Passing a lambda keeps a shared validator from resolving the message before the request culture is known. The request's UI and formatting cultures are restored when it ends. Arc does not change the host's default thread cultures. For the self-hosted HTTP listener, see [Request localization in Arc.Core](../core/localization.md).
