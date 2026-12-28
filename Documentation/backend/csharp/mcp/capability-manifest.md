---
title: "Arc MCP capability manifest: one allowlist for MCP and REST"
description: Read the screenplay-capability-manifest/1 format that Screenplay exports for agents, and see what Arc does and does not do with it today.
---

> **Arc does not read this file yet.** Screenplay exports the manifest today, but the shipped Arc packages have no option or builder method that loads it. MCP tools are exposed only through `[ExposeOverMcp]`, `Expose` and `ExposeQuery`. Placing a manifest next to your application changes nothing and protects nothing.

A capability manifest is a JSON allowlist of the commands and queries that agents may reach in an application. Screenplay writes it from the [`agents` block](/screenplay/agents/) of a model. The format identifier is `screenplay-capability-manifest/1`.

The purpose is to keep the model and the running application in step, so that what the model declares for agents is also what the application exposes.

## Export a manifest

```bash
screenplay export path/to/model --format capability-manifest --output capabilities.json
```

The export needs a model that compiles without errors and has an `agents` block. Otherwise nothing is exported, and an existing target file is removed, so you cannot continue with an outdated allowlist by accident.

## Read a manifest

This model exposes one query and one command. The query `Unlisted` is not in the `agents` block:

```play
concept InvoiceId : Uuid
policy Staff
  require role "Staff"
module Sales
  authorize Staff
  feature Invoices
    slice StateChange Creating
      command Create
        invoiceId InvoiceId identifier
    feature History
      slice StateView Listing
        readmodel Invoice
          invoiceId InvoiceId
        query All => Invoice[]
        query Unlisted => Invoice[]
agents
  tokens personal
  query Sales.Invoices.History.Listing.All
    scope read
    description "List invoices"
  command Sales.Invoices.Creating.Create
    scope write
    description "Create an invoice"
```

The exported manifest contains only the two listed operations:

```json
{
  "contract": "screenplay-capability-manifest/1",
  "tokenKind": "personal",
  "operations": [
    {
      "operation": "Sales.Invoices.Creating.Create",
      "module": "Sales",
      "features": ["Invoices"],
      "slice": "Creating",
      "name": "Create",
      "kind": "command",
      "scope": "write",
      "description": "Create an invoice",
      "approvalRequired": false
    },
    {
      "operation": "Sales.Invoices.History.Listing.All",
      "module": "Sales",
      "features": ["Invoices", "History"],
      "slice": "Listing",
      "name": "All",
      "kind": "query",
      "scope": "read",
      "description": "List invoices",
      "approvalRequired": false
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `contract` | The format identifier. A reader must refuse any other value. |
| `tokenKind` | Always `personal`: the allowlist is for personal access tokens. |
| `operation` | The module, features, slice and name joined with `.`. |
| `module`, `features`, `slice`, `name` | The same identity in parts. `features` runs from the outermost to the innermost feature. |
| `kind` | `command` or `query`. |
| `scope` | `read` or `write`. A command is always `write`. |
| `description` | What the agent is told about the operation, at most 1024 Unicode code points. |
| `approvalRequired` | Always `false` in this version. It does not mean that a caller is authorized. |

The [JSON Schema](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/capability-manifest-v1.schema.json) allows no other fields. It cannot check that `operation` matches its parts, or that the same operation is not listed twice with different details. A reader must check both.

## What a manifest does not do

- **It does not authorize a call.** The token's scopes and the authorization on the command or query still decide.
- **It does not make descriptions safe.** They are text written by the model's author. Treat them as untrusted input, not as instructions.
- **It does not name C# types.** `operation` is the identity in the model. Linking it to a command or query in the application is up to the reader.

## What is planned in Arc

[Cratis/Arc#3750](https://github.com/Cratis/Arc/issues/3750) covers loading the manifest in Arc for MCP and REST. The requirement is that the application refuses to start when the manifest does not match the registered operations, and that it never falls back to exposing everything. The configuration and error names are not decided.

Until then, declare each tool in code as described in [Expose safely](expose-safely.md). If you also keep an `agents` block, compare the two yourself: Arc does not report a difference.

## Related

- [Expose safely](expose-safely.md)
- [Scopes and descriptions](scopes-and-descriptions.md)
- [Troubleshooting](troubleshooting.md)
