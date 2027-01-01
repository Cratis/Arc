---
title: Tenancy Configuration
description: Cratis Arc configures tenant resolution through code or appsettings.json, with separate membership checks for request-selected tenants.
---

You can configure tenancy programmatically or through configuration files. Both approaches map to the same options and resolver types.

## Programmatic configuration

This is a configuration fragment for an existing `ArcApplicationBuilder` (Core) or `WebApplicationBuilder` (ASP.NET Core), before `Build()`. Import `Cratis.Arc` and `Cratis.Arc.Tenancy`; each host uses `builder.AddCratisArc(...)`, followed by `app.UseCratisArc()` on the built app.

```csharp
builder.AddCratisArc(options =>
{
    options.UseHeaderTenancy("X-Custom-Tenant");

    // options.UseQueryTenancy("tenant");
    // options.UseClaimTenancy("tenant_id");
    // options.UseSubdomainTenancy("myapp.com", "X-Custom-Tenant");
    // options.UseFixedTenancy("acme");
    // options.UseDevelopmentTenancy("test-tenant");
});
```

## Configuration File (appsettings.json)

```json
{
  "Cratis": {
    "Arc": {
      "Tenancy": {
        "ResolverType": "Header",
        "HttpHeader": "X-Custom-Tenant"
      }
    }
  }
}
```

## Membership and trusted ingress

Register an application-owned [`ITenantMembership`](membership.md) when Arc must verify that the effective caller may use a request-selected tenant. There is no default implementation. By default, without a hook or a declared validating ingress, the built-in header, query and subdomain resolvers log one startup warning and keep their existing behavior.

Set `Cratis:Arc:Tenancy:RequireTenantMembership` to `true` to refuse request-selected tenants unless a hook is registered or a validating ingress is declared. This setting defaults to `false`. When enabled, the host logs an error instead of a warning if neither is configured for a request-selected resolver, including custom resolvers. The host still starts.

Set `Cratis:Arc:Tenancy:IngressValidatesTenant` to `true` only when a trusted ingress confirms caller-to-tenant membership on every path into the application and callers cannot reach the backend around it. Cratis AuthProxy's optional tenant-existence check does not establish caller membership; deploying behind it alone does not satisfy this condition. Otherwise, register an `ITenantMembership`. The ingress setting defaults to `false`; when set, it suppresses the startup diagnostic and satisfies `RequireTenantMembership` when no hook is registered. It does not validate requests, change resolution or bypass a registered hook. See [tenant membership](membership.md).

## Resolver-specific settings

The following JSON fragments belong inside `Cratis:Arc`, not at the root of `appsettings.json`. The [complete options tree](../configuration/index.md) lists defaults. Resolver configuration selects a tenant; [membership authorization and storage isolation](index.md) remain separate responsibilities.

### Header Resolver

```json
{
  "Tenancy": {
    "ResolverType": "Header",
    "HttpHeader": "X-Custom-Tenant"
  }
}
```

### Query Resolver

```json
{
  "Tenancy": {
    "ResolverType": "Query",
    "QueryParameter": "tenant"
  }
}
```

### Claim Resolver

```json
{
  "Tenancy": {
    "ResolverType": "Claim",
    "ClaimType": "tenant_id"
  }
}
```

### Subdomain Resolver

`BaseDomain` is the domain the application itself is served from. A host resolves a tenant only when it is exactly one label in front of it; every other host falls back to `HttpHeader`.

`BaseDomain` is **required** and must be the registrable domain you own — at least two letter-digit-hyphen labels, never an address literal. Leaving it out, or setting it to something no host could be matched against, throws `BaseDomainIsNotADomainName` and the host does not start — `UseSubdomainTenancy` throws where you call it, and a value that arrives from configuration is validated while the host is starting. Neither one lets a request through to take its tenant from the client-supplied `HttpHeader` instead. See [the subdomain resolver](./resolvers.md) for the full rules.

```json
{
  "Tenancy": {
    "ResolverType": "Subdomain",
    "BaseDomain": "myapp.com",
    "HttpHeader": "X-Custom-Tenant"
  }
}
```

### Fixed Resolver

```json
{
  "Tenancy": {
    "ResolverType": "Fixed",
    "FixedTenantId": "acme"
  }
}
```

### Development Resolver

```json
{
  "Tenancy": {
    "ResolverType": "Development",
    "DevelopmentTenantId": "local-tenant"
  }
}
```

`FixedTenantId` and `DevelopmentTenantId` are two names for the same value, so either key configures either resolver
type. Set only one of them - when a configuration source supplies both, whichever key the binder visits last wins.
