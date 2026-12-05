---
title: Localize request UI culture in Cratis Arc.Core
description: Negotiate the request language in the Arc.Core HTTP listener and pick a UI culture per request, while formatting stays on the invariant culture by default.
---

`ArcApplication` can select a UI culture per HTTP request without changing its default formatting culture. The self-hosted listener applies the same [culture negotiation, provider order, and HTTP response headers](../asp-net-core/localization.md#how-arc-picks-a-language) as the ASP.NET Core host. No additional middleware call is needed.

```csharp
using Cratis.Arc;

var builder = ArcApplication.CreateBuilder(args);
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

You can also configure `Cratis:Arc:Localization` in [configuration](../configuration/keys.md#core). Without that section or a code override, the request pipeline doesn't negotiate a language or change the response headers. With localization enabled, `Accept-Language` selects a supported UI culture for resource lookup and validation. For example, an `Accept-Language: nb-NO` request results in `Content-Language: nb-NO`. Requests that do not match a language use the configured default unless it is excluded and another supported language is eligible. Formatting remains invariant unless `FormattingCulture` pins a different culture for all requests.

On observable-query WebSocket and SSE connections, the Arc client can send one UI language hint through the reserved `_cratisUiCulture` transport selector. It uses the same tag matching as `Accept-Language`, takes precedence when it resolves to a supported language, and does not bind as a query argument.

The listener restores both cultures after each request. Background work still uses the host's culture defaults; see [Invariant culture](invariant-culture.md) to configure those independently.
