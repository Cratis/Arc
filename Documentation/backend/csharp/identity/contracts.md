---
title: Identity Contracts
description: IdentityProviderContext and IdentityDetails define the identity input, authorization decision and domain details for Cratis Arc identity providers.
---

Identity providers work with two key contracts: `IdentityProviderContext` as input and `IdentityDetails` as output.

## IdentityProviderContext

`IdentityProviderContext` contains the incoming identity data.

| Property | Description |
| -------- | ----------- |
| Id | The identity identifier from the identity provider |
| Name | The display name of the identity |
| Claims | Collection of `KeyValuePair<string, string>` claims from the authenticated request principal, not a token parsed by this provider |

## IdentityDetails

`IdentityDetails` represents the provider result.

| Property | Description |
| -------- | ----------- |
| IsUserAuthorized | Whether the user is authorized to enter the application |
| Details | Domain-specific details as an object payload |
| Roles | Roles the provider grants the user, in addition to the principal's roles. An `init` property that defaults to empty. |

`/.cratis/me` reports the union of the principal's roles and `Roles`: each role once, in ordinal order, blank names left out. The strongly typed `IIdentityProvider.Get<TDetails>()` returns the same union. The roles are presentation data, like the details: Arc does not add them to the principal, so `[Roles]` and policies on commands and queries do not see them.

On `/.cratis/me`, a result marked unauthenticated yields HTTP 401; one marked authenticated but unauthorized yields 403; an authenticated and authorized result yields 200. These flags come from the authenticated principal and a fresh provider invocation. `IsUserAuthorized` does not add claims or authorize commands/queries; see [provider flow](provider-flow.md).

> Note: Providers can use constructor dependencies via dependency inversion.
