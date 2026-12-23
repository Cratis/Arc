---
title: Cratis Arc connection resolution for tenant storage
description: "Resolve tenant storage connections in Arc C# applications for MongoDB, Neo4j or EF Core using templates, HTTP endpoints or application code."
---

Cratis Arc connection resolution selects the server, database and connection identity for a tenant when the configured connection is not enough. Use it when tenant databases follow a naming rule, live on different servers, or need credentials supplied by another service.

Without connection resolution, Arc's default MongoDB integration appends the tenant to the configured database name, while Entity Framework Core keeps the same configured connection for every tenant. With resolution enabled, Arc describes the storage type, tenant and connection purpose to a resolver. The resolver returns the parts to replace; omitted parts keep their configured values.

Authorize the caller's use of the tenant before accessing storage. A database credential authenticates the application's connection, not the caller's membership. Register an application-owned [`ITenantMembership` hook](./membership.md) or enforce membership at a trusted ingress.

## Two slots, one shape

Resolution has two optional slots, and both take the same kind of resolver:

- `Connection` supplies destination parts: a connection string, database or schema.
- `Identity` supplies connection credentials: a user name and password, or an access token.

Arc starts from the configured connection, applies the `Connection` result, then applies the `Identity` result. A part set later wins. For example, leave `Connection` at its default and configure only `Identity` to fetch credentials without moving the database. Both slots accept the same response shape, so either can return destination or identity parts; their names describe the intended split.

The storage integration determines which returned parts it applies. In Arc's MongoDB, Neo4j and EF Core integrations, a resolved `Schema` is not applied. Choose a database destination for isolation through connection resolution, or implement schema isolation separately in the application.

```mermaid
flowchart LR
    configured[Configured connection] --> connection[Connection slot]
    connection --> identity[Identity slot]
    identity --> applied[Connection that opens]
```

With no slot configured, nothing changes: Arc uses the configured connection exactly as before.

## Choose a resolver

| Resolver | Use it when |
| --- | --- |
| `Default` | Nothing needs resolving. This is the default for both slots. |
| `Template` | The placement follows a naming rule, such as `Database=app-{tenant}`. It also covers passwordless Entra ID authentication written into the connection string. |
| `Http` | Your platform decides placement or hands out credentials, and you can call it over HTTP. |
| `Custom` | You need code, such as a secret store or an SDK. Your type implements `IConnectionResolver` and is created through dependency injection. |

A template may use any scope value in braces (`{tenant}`), as well as `{purpose}` and `{storage}`. A placeholder with no value fails instead of connecting somewhere unintended.

## What a resolver answers

```csharp
public record ResolvedConnection(
    string? ConnectionString = null,
    string? Database = null,
    string? Schema = null,
    ConnectionIdentity? Identity = null,
    DateTimeOffset? ExpiresAt = null);

public record ConnectionIdentity(string? UserName = null, string? Password = null, string? AccessToken = null);
```

Every part is optional, and `ResolvedConnection.Unchanged` means "keep everything as configured". The identity is replaced as a whole, so a password from one slot never ends up next to an access token from the other.

A custom resolver implements `Resolve`. This fragment assumes an application-owned `ITenantDirectory` whose `Find` method returns a database name and an expiry:

```csharp
using Cratis.Arc.Connections;

public class TenantConnections(ITenantDirectory directory) : IConnectionResolver
{
    public async Task<ResolvedConnection> Resolve(ConnectionRequest request, CancellationToken cancellationToken = default)
    {
        var tenant = request.Scope[WellKnownConnectionScopeKeys.Tenant];
        var placement = await directory.Find(tenant, cancellationToken);
        return new(Database: placement.Database, ExpiresAt: placement.ValidUntil);
    }
}
```

The lookup uses the tenant in `request.Scope`; its returned database replaces default naming. Register your directory service, then select the resolver in code. Arc creates the resolver through dependency injection:

```csharp
builder.AddCratisArc(configureBuilder: arc => arc.WithMongoDB(
    configureOptions: mongo => mongo.ConnectionResolution.Connection.UseCustom<TenantConnections>()));
```

## The HTTP contract

The `Http` resolver posts what it connects for (`storage`, `purpose` and a `scope` holding the `tenant`) as JSON to your endpoint, and your endpoint answers with the parts it knows. The contract is plain REST and the same for MongoDB and every SQL storage, so you can serve it from any language. The [connection resolution contract](../../../connection-resolution-contract.md) specifies the request, the response, the status codes, caching and security, and includes an OpenAPI description.

Configure static headers, such as an API key, under `Http:Headers`. The default timeout is 10 seconds (`Http:Timeout`).

A server can close an idle connection just as Arc reuses it. When a connection closes before all the response headers have arrived, Arc sends the request once more within the same timeout. This applies to your endpoint and to the token endpoint of the built-in client credentials provider. Either endpoint can therefore receive the same `POST` twice, so make sure that repeating it is safe. This is separate from the new attempt after `401 Unauthorized` described below. Arc does not send the request again after it has received a response or followed a redirect, when it cannot connect at all, or for requests sent with an `HttpClient` you supply.

Use an HTTPS endpoint. To enforce HTTPS and refuse redirects for resolution requests, set `Http:StrictTransport` to `true` on the `Connection` or `Identity` slot. For local development only, also set `Http:AllowLoopbackHttp` to `true` to allow HTTP on a loopback host. The strict loopback transport connects directly and does not use a proxy.

In v25, `StrictTransport` defaults to `false`, preserving existing HTTP and redirect behavior. The constructors that take an `HttpClient` remain available. Arc uses the supplied client for requests with strict transport off and its own no-redirect transport for requests with strict transport on. To opt in for the built-in OAuth client credentials provider as well, configure its transport separately as described below. Arc v26 will make strict transport mandatory and remove the constructors that take an `HttpClient`.

## Authenticate to the endpoint

The resolver can call your endpoint with an OAuth 2.0 bearer token instead of, or next to, a static API key. Configure it under `Http:Authentication`, and every request carries `Authorization: Bearer <token>`:

| Setting | Description |
| --- | --- |
| `Type` | `None` (the default), `ClientCredentials` or `AzureCredential`. |
| `Scope` | The scope the token is requested for. For Microsoft Entra ID this is the endpoint's application ID URI with `/.default`, such as `api://<app-id>/.default`. |
| `TokenEndpoint` | The OAuth 2.0 token endpoint, for `ClientCredentials`. |
| `ClientId` | The client id. For `ClientCredentials` it identifies your application; for `AzureCredential` it selects a user-assigned managed identity or the workload identity application. |
| `ClientSecret` | The client secret, for `ClientCredentials`. Keep it in a secret store. |
| `Credential` | For `AzureCredential`: `ManagedIdentity` (the default), `WorkloadIdentity` or `Default`, the default Azure credential chain that also covers a developer sign-in. |
| `RefreshMargin` | How long before it expires a token is renewed. Five minutes by default. |

Arc keeps the token in memory, reuses it until the refresh margin, and fetches one token at a time however many connections ask for it. When your endpoint answers `401 Unauthorized`, Arc drops the token, gets a fresh one and sends the request once more. A `403 Forbidden` is not retried. Tokens and secrets are never logged.

Configuring both `Authentication` and an `Authorization` header under `Http:Headers` is a configuration error, and so is selecting a `Type` nothing can provide; both fail when the resolver is created rather than on the first connection.

### Client credentials

Set `Http:Authentication:StrictTransport` to `true` to enforce HTTPS and refuse redirects at the token endpoint. For local development only, also set `Http:Authentication:AllowLoopbackHttp` to `true` to allow HTTP on a loopback host (such as `localhost`, `127.0.0.1` or `::1`). Strict loopback token requests bypass configured proxies.

With strict transport off, the legacy token endpoint rule still applies: `TokenEndpoint` must use HTTPS or loopback HTTP, with no separate loopback opt-in. The client can follow redirects as before.

`ClientCredentials` works with any OAuth 2.0 provider and needs nothing beyond Arc:

```json
{
  "Cratis": {
    "Arc": {
      "ConnectionResolution": {
        "Identity": {
          "Resolver": "Http",
          "Http": {
            "Endpoint": "https://platform.example/connections",
            "Authentication": {
              "Type": "ClientCredentials",
              "TokenEndpoint": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token",
              "ClientId": "<client-id>",
              "ClientSecret": "from-your-secret-store",
              "Scope": "api://<app-id>/.default"
            }
          }
        }
      }
    }
  }
}
```

### Microsoft Entra ID with a managed identity

On Azure, let a managed identity or workload identity sign in, so there is no secret to keep. Add the `Cratis.Arc.Connections.Azure` package and register it:

```csharp
builder.Services.AddAzureConnectionResolverAuthentication();
```

Then select `AzureCredential`. The client id below selects a user-assigned managed identity; leave it out to use the system-assigned identity. As environment variables:

```bash
Cratis__Arc__ConnectionResolution__Identity__Resolver=Http
Cratis__Arc__ConnectionResolution__Identity__Http__Endpoint=https://platform.example/connections
Cratis__Arc__ConnectionResolution__Identity__Http__Authentication__Type=AzureCredential
Cratis__Arc__ConnectionResolution__Identity__Http__Authentication__Credential=ManagedIdentity
Cratis__Arc__ConnectionResolution__Identity__Http__Authentication__ClientId=<managed-identity-client-id>
Cratis__Arc__ConnectionResolution__Identity__Http__Authentication__Scope=api://<app-id>/.default
```

Without the package registered, selecting `AzureCredential` fails when Arc creates the resolver and tells you to call `AddAzureConnectionResolverAuthentication()`. To get tokens some other way, implement `IConnectionResolverAccessTokenProvider` and register it in the service collection.

Your endpoint must validate the token; see [Security](../../../connection-resolution-contract.md#security) in the contract.

## Caching and credentials

Arc caches each resolution in memory, keyed by storage, purpose and tenant, never by credential. It does not log credentials. An entry expires one minute before its `ExpiresAt`, or after `CacheDuration` when the resolver supplies no expiry. The default duration is five minutes; set it to `00:00:00` to resolve on every connection.

The cache keeps at most `CacheCapacity` resolutions, 10,000 by default. When it is full, Arc drops expired entries first and then the ones that expire soonest. Expired entries are also dropped on a timer, so tenants that connect once do not stay in memory. Concurrent requests for the same tenant still share one resolution.

When a connection fails to authenticate, Arc drops the cached entry, so the next attempt resolves again and picks up rotated credentials. The failed attempt itself is not retried.

## Purpose

Connections resolve for `Runtime` unless code says otherwise. Run schema changes inside a purpose scope to have them resolve, for example, a user that may create tables:

```csharp
using (ConnectionPurposeScope.Begin(ConnectionPurpose.Schema))
{
    await dbContext.Database.MigrateAsync();
}
```

## Configure it once for the whole application

Configure resolution on Arc itself, under `Cratis:Arc:ConnectionResolution`, and both MongoDB and Entity Framework Core use it:

```json
{
  "Cratis": {
    "Arc": {
      "ConnectionResolution": {
        "Identity": {
          "Resolver": "Http",
          "Http": {
            "Endpoint": "https://platform.example/connections",
            "Headers": { "X-Api-Key": "from-your-secret-store" }
          }
        }
      }
    }
  }
}
```

The same in code:

```csharp
builder.AddCratisArc(configureOptions: arc =>
    arc.ConnectionResolution.Identity.UseHttp(new Uri("https://platform.example/connections")));
```

The `storage` in each request tells your endpoint which storage is asking, so one endpoint can serve both.

An integration that configures its own `ConnectionResolution` uses that instead, as a whole: there is no merging between the application-wide and the integration's configuration. Use it when one storage needs a different endpoint.

## Configure it for one storage

- [MongoDB connection resolution](../mongodb/connection-resolution.md)
- [Neo4j connection resolution](../neo4j/connection-resolution.md)
- [Entity Framework Core connection resolution](../entity-framework/connection-resolution.md)

After configuring resolution, verify where a named tenant and both default-tenant aliases actually connect. A resolved database replaces the default name; existing data does not move with the configuration. Continue with [database isolation](./database-resolvers.md) to check the destination and [tenant membership](./membership.md) to enforce who may use it.
