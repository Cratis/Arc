---
title: "Troubleshoot Cratis Arc MCP errors"
description: Find the cause and fix for Cratis Arc MCP startup errors, HTTP statuses and tool errors, including Origin, PAT scope and capability hosting problems.
---

Look up the error text or HTTP status, then follow the fix.

## Startup errors

MCP serving needs all of these. Registration order does not matter; the check runs when the host starts.

- Capability hosting: `WithCapabilities(...)`.
- A port for the capabilities endpoint group.
- A verified caller installation: `WithPersonalAccessTokens(...)` or `WithVerifiedCallers(...)`. Startup fails without a usable one.

Startup stops at the first error. Fix it, then start again.

| Message or exception | Cause | Fix |
|---|---|---|
| `MCP serving requires WithCapabilities() (registration order does not matter), and a port assigned to its endpoint group. Install verified callers with WithPersonalAccessTokens() or WithVerifiedCallers(). See ...` | `WithMcp` without capability hosting. | Add `WithCapabilities(...)`, in any order relative to `WithMcp(...)`. |
| `Capability endpoint group '<group>' has no port. Assign one with ArcOptions.EndpointGroups.Assign("<group>", <port>).` | The capabilities endpoint group has no port. | `options.EndpointGroups.Assign("capabilities", port)` in the `AddCratisArc` options. |
| `Capability hosting cannot admit callers: <what is missing>. ...` | No usable verified caller installation: no resource and environment, no single audience for the resource, or no credential verifier. | Add `WithPersonalAccessTokens(...)` or `WithVerifiedCallers(...)`, and name the resource, audience and environment with `ForResource(...)`. |
| `Capability endpoint selection matches no registered route endpoints. ...` or `... contains duplicate or case-colliding route patterns, ...` | `CapabilitiesOptions.GatedEndpoints` has a rule that matches nothing, or rules that overlap. | Fix the selector; see [Select gated endpoints on a shared listener](../capability-hosting.md#select-gated-endpoints-on-a-shared-listener). |
| `McpOptions.<option> is missing or invalid for the <profile> profile.` | An option is invalid. `<option>` names it. | See the rules in the [options reference](reference.md). For `OAuthOnly` and `Combined`, set `PublicOrigin`, `Resource` (= `PublicOrigin` + `Path`) and `AuthorizationServers`. |
| `MCP tool name '<name>' is invalid. Names must match ^[a-z][a-z0-9_]{0,63}$.` | Bad tool name. | Use lowercase letters, digits and underscores, starting with a letter. |
| `MCP tool name '<name>' is declared more than once.` | Duplicate name. | Rename one. |
| `MCP tool '<name>' has no description.` | Missing description. | Add `Description` or the builder argument. |
| `MCP tool '<name>' exposes '<op>', which is not a command or query known to Arc.` | A wrong query name or an operation without a handler. | For `ExposeQuery`, use `ExposeQuery<TReadModel>(nameof(TReadModel.Method), ...)`. Make sure the command has a handler. |
| `... which requires approval. Approval-required commands are never exposed over MCP.` | The command has `[RequiresApproval]`. | Do not expose it. |
| `MCP tool '<name>' requires no scope. Configure McpOptions.ApplicationName, ReadScope and WriteScope.` | No application name and no explicit scope. | Set `ApplicationName`, or `ReadScope` and `WriteScope`. |
| `MCP tool '<name>' declares a blank required scope.` | A scope in the tool's declaration is empty. | Remove it or name the scope. |
| `Query parameter '<parameter>' cannot be exposed over MCP on a pageable query, ...` | The parameter has the name of a paging input that Arc adds to pageable queries. | Rename the query parameter. |
| `MCP tool '<name>' has an output schema that is not a JSON schema of type 'object'.` | A curated tool declares another kind of output schema. | Wrap the value in an object. |
| `... may change state, so every scope set it declares must require McpOptions.WriteScope or one of McpOptions.WriteScopes.` | A write tool, usually a curated source, requires only read scopes. | Require `WriteScope` or add the scope to `WriteScopes`. |
| `MCP tool name '<name>' is used both by a tool registered on the MCP server and by an exposed tool.` | Name clash with a server-registered tool. | Rename one. |
| Warning 5103: `MCP requires scope '<scope>', which PatOptions.AllowedScopes does not allow. PATs cannot satisfy this tool scope. ...` | A tool needs a scope that `PatOptions.AllowedScopes` lacks, and no scope set of that tool (required or alternative) is fully allowed, so no PAT can call it. Startup still succeeds; the warning is logged once per missing scope. It is not raised when no PAT installation is present. | Add the scope to `PatOptions.AllowedScopes`, or adjust `McpOptions.ReadScope`/`WriteScope` and the tool's scope declarations. Scopes with an `admin` or `approve` segment can never be allowed for a PAT. |
| Startup fails for a command you did not expose | Arc validates authorization for every discovered command and query. | Fix the missing or invalid authorization policy it names. |

## HTTP errors

| Status and body | Cause | Fix |
|---|---|---|
| 403 `origin_not_allowed` | The request has an `Origin` header that is not `PublicOrigin` or in `AllowedOrigins`. Typical for a browser-based client. | Add the exact origin to `AllowedOrigins`; see [Test with MCP Inspector](test-with-inspector.md). At Debug level, `McpAdmission` logs the refused origin and why (not allowed, malformed, or several `Origin` values). |
| 401 `unauthorized` | No caller, or a caller of a kind the profile does not accept. | Send `Authorization: Bearer <PAT>`. A PAT-only endpoint rejects OAuth grants. Check the token has not expired or been revoked. |
| 401 for a PAT that looks right | The token holds a scope that is not in `PatOptions.AllowedScopes`. | Add every MCP scope to `AllowedScopes`, then issue a new token. |
| 403 `insufficient_scope` | The tool needs a scope the caller does not hold. The `WWW-Authenticate` header lists every scope the tool requires. | Issue a token with those scopes. |
| 403 `forbidden` | A registered `IMcpToolAuthorizer` denied the call. | Check the authorizer's rule. |
| 404 `not_found` on `/.well-known/oauth-protected-resource/mcp` | The profile is `PatOnly`, which serves no metadata. | Use `OAuthOnly` or `Combined` if a client needs it. |
| 405 `method_not_allowed` (`Allow: POST`) | A GET or DELETE on the MCP path. | Clients must POST. |
| 413 `request_too_large` | The body is over `MaxRequestBodySize` (1 MiB by default). | Send less, or raise the option. |
| 400 `invalid_request` | Invalid JSON, duplicate members, or a JSON-RPC batch array. | Send one JSON-RPC message per request. |
| Not found or refused on the default port | MCP is served only on the capabilities port. | Use the capabilities port in the URL, and bind a listener on it. |

## A call is refused

Work down the list; the status tells you which layer refused. Each row names what to check, in the order Arc checks them.

| You see | Layer | Check |
|---|---|---|
| 401 with a PAT you expect to work | Caller | The token is expired or revoked, the endpoint is not on the capabilities port, or the profile does not accept the credential kind. A browser session is never accepted. |
| 403 `origin_not_allowed` | Origin | Browser-based client: add its origin to `AllowedOrigins`. Enable Debug logging for `McpAdmission` to see the refused origin. |
| 403 `insufficient_scope` | Scopes | Read `scope=` in `WWW-Authenticate`. The token lacks one. A PAT can only hold scopes on `PatOptions.AllowedScopes`; add the scope and issue a new token. |
| Warning 5103 at startup | Scopes | A tool needs a scope no PAT can hold. |
| 403 `forbidden` | Authorizer | A registered `IMcpToolAuthorizer` denied the call. If the audit log has no entry for it, the capability gate refused the caller's principal kind or tenant membership. |
| Tool error `isAuthorized: false` | Operation | The command's or query's own authorization refused. |

To see which caller and tool a refusal belongs to, use the [audit log](audit-log.md): scope and authorizer refusals are recorded with their outcome. A 401 has no identity and is not recorded.

## Tool errors

A tool failure returns a result with `isError` set, not an HTTP error. The result also carries `structuredContent` with the same `outcome`. Each call is recorded in the audit log (`Cratis.Arc.Mcp.McpCallAudit`, Information) with its outcome; see the [reference](reference.md#logging).

| Text | Cause | Fix |
|---|---|---|
| `The arguments are not valid for this tool.` | An argument is missing, has the wrong type, or is not in the schema. | Match the tool's `inputSchema`. Undeclared arguments are refused. |
| `The caller lacks a scope this tool requires.` | The scope check failed at the tool. | See `insufficient_scope`. |
| `The caller is not allowed to call this tool.` | An `IMcpToolAuthorizer` refused the call. | Check the authorizer's rule. |
| Result with `isAuthorized: false` | The command's or query's own authorization refused. | Check authorization on the command or query. |
| `The tool failed.` | The operation threw. | Check the server log. |
| `The tool is not available on this host.` | A streaming query, or a replaced command or query pipeline. | Expose a non-streaming query. Use Arc's own pipelines. |
| Result with `isValid: false` | Command validation failed. | Read `validationResults` and fix the input. |

Streaming query return types (`ISubject<T>` and `IAsyncEnumerable<T>`) are refused before the performer runs, including when wrapped in `Task<T>`, `ValueTask<T>` or MVC `ActionResult<T>`. Non-streaming `ActionResult<T>` queries still work. Opaque declared return types such as `object` cannot be checked before execution; if the result is a stream, the existing post-execution check refuses it.

## The tool list is empty or missing a tool

`tools/list` shows only tools the caller's scopes and the authorizers allow, and that are [available](../availability.md) to the caller. An empty list has four likely causes: the token holds none of the tools' scopes, the registered authorizers hide every tool, the availability gate decides that the tools' parts are not available, or no tools are exposed. A gate that cannot decide does not hide a tool; calling it returns a retryable tool error. A missing write tool means the token lacks the write scope or an authorizer denies it. A request without an accepted caller gets 401, not an empty list.
