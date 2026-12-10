---
uid: Arc.Testing.Localization
title: Test localized behavior
description: Set the culture of a C# test or send an Accept-Language preference on an HTTP test request.
---

Use `CultureScope.For("nb")` when your test calls C# code that reads the current formatting or UI culture. Both cultures stay set across `await` in that flow and return to their previous values when the `using` block exits, even if the test throws.

Use `WithAcceptLanguage("nb")` when you want the host to negotiate the language from an HTTP request. It appends to the request's `Accept-Language` header without changing the test's cultures or the client's default headers. The host's localization configuration determines which language it selects.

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
