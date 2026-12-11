---
title: Configuration per rehearsal
description: Give an integration its own configuration in a rehearsal, such as a partner's sandbox, while every value it does not set falls back to production.
---

A rehearsal often talks to other systems than production: a partner's sandbox instead of its live API. Its configuration lives beside the production key, under `rehearsals:<Name>:<key>`:

```json
{
  "PartnerApi": {
    "BaseUrl": "https://api.partner.com",
    "Timeout": 30
  },
  "rehearsals": {
    "Staging": {
      "PartnerApi": {
        "BaseUrl": "https://sandbox.partner.com"
      }
    }
  }
}
```

The production key is unchanged. A rehearsal always falls back to production, so `Staging` uses the sandbox URL and production's timeout. A rehearsal that sets nothing behaves like production.

## Options per rehearsal

Bind options for production and every rehearsal with `AddRehearsalOptions`, and read the options of the rehearsal the current work runs in through `IRehearsalOptions<T>`:

```csharp
builder.Services.AddRehearsalOptions<PartnerApiOptions>("PartnerApi");

public class PartnerGateway(IRehearsalOptions<PartnerApiOptions> options)
{
    public Uri BaseUrl => new(options.Current.BaseUrl);
}
```

`IOptions<T>` keeps returning the production options. Pass a bind callback, `AddRehearsalOptions<T>("PartnerApi", (options, section) => ...)`, when the application is trimmed or compiled ahead of time.

## A service per rehearsal

A client that holds its configuration, such as an HTTP client with a base address or credentials, needs one instance per rehearsal. Register it with `AddPerRehearsal`; Arc creates it once for production and once for each rehearsal, from the section as that rehearsal sees it:

```csharp
builder.Services.AddPerRehearsal("PartnerApi", (services, section) => new PartnerClient(section["BaseUrl"]!));
```

Resolving `PartnerClient` gives the instance of the current rehearsal. `IRehearsalInstances<PartnerClient>` gives the instance of any declared rehearsal, which a reactor handling an event of a rehearsal uses. Instances are disposed with the application.

Read raw values through `IRehearsalConfiguration`, which gives the configuration of the current rehearsal or of any rehearsal.

## What is reported at startup

At startup Arc logs, at information level, each integration registered with `AddRehearsalOptions` or `AddPerRehearsal` that has no section of its own in a rehearsal and uses production's configuration there. It is information only: falling back to production is often what you want.
