---
uid: Arc.Testing.Localization
title: Test localized behavior
description: Set the culture of a C# test or send an Accept-Language preference on an HTTP test request.
---

Use `CultureScope.For("nb")` when your test calls C# code that reads the current formatting or UI culture. Both cultures stay set across `await` in that flow and return to their previous values when the `using` block exits, even if the test throws.

Use `WithAcceptLanguage("nb")` when you want the host to negotiate the language from an HTTP request. It appends to the request's `Accept-Language` header without changing the test's cultures or the client's default headers. The host's localization configuration determines which language it selects.

## Choose a helper

| You are testing | Use | What it changes |
| --- | --- | --- |
| C# code that formats values or looks up text using `CultureInfo.CurrentCulture` or `CurrentUICulture` | `CultureScope.For` | The test flow's two ambient cultures |
| How the host picks a language for a request | `WithAcceptLanguage` | One `Accept-Language` header on one request |

`CultureScope.For` sets `CurrentCulture` and `CurrentUICulture` to the same culture. Use it for a formatter, a validator message or any class you call directly. It does not talk to a host.

`WithAcceptLanguage` only edits the request message. It adds a language and keeps values already on the request, so `en;q=0.5` followed by `WithAcceptLanguage("nb")` sends both. It does not change the test's own cultures, so code in the test method still formats with whatever culture was current before.

The two do not stand in for each other. A `CultureScope` around a `SendAsync` call does not choose the response language. When [request localization](../asp-net-core/localization.md) is configured, the host negotiates a culture per request and sets its own cultures for that request. The negotiation then uses the request's `Accept-Language` header, and the cookie and query-string providers if you enabled them. To see which language the host chose, assert the `Content-Language` response header. If request localization is not configured, Arc does not negotiate a culture or add that header, and the header you send has no effect.

## Behavior to know

- `CultureScope.For` throws `CultureNotFoundException` for a name .NET does not know, so a typo fails the test at the call.
- Dispose the scope in the flow that created it. A `using` declaration at the top of the test does this.
- Scopes in separate async flows do not see each other. Arc's own specs run an `nb` flow and an `fr` flow concurrently, and each reads its own culture. Tests that run in parallel can therefore each use a scope.
- Nested scopes restore in reverse order. Disposing the inner scope brings back the outer culture, not the original one.

## Try both helpers

Copy this into an xUnit test project that references `Cratis.Arc.Testing` with the localization helpers. No host is needed for these checks.

```csharp
using System.Globalization;
using System.Net.Http;
using Cratis.Arc.Testing.Localization;
using Xunit;

public class LocalizationTests
{
    [Fact]
    public void UsesNorwegianCulturesInTheTest()
    {
        using var culture = CultureScope.For("nb");

        Assert.Equal("nb", CultureInfo.CurrentCulture.Name);
        Assert.Equal("nb", CultureInfo.CurrentUICulture.Name);
    }

    [Fact]
    public void RequestsNorwegianOverHttp()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/products")
            .WithAcceptLanguage("nb");

        Assert.Equal("nb", Assert.Single(request.Headers.AcceptLanguage).Value);
    }
}
```

Run `dotnet test`: both facts should pass. In a hosted test, pass the configured request to your test client's `SendAsync` and assert the localized response. The header assertion above does not exercise the host's language negotiation.
