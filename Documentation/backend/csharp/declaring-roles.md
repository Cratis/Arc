---
title: "Cratis Arc roles: declare roles and read the authorization manifest"
description: Declare the roles a Cratis Arc application uses, and read the authorization manifest that lists them with the roles, policies and scopes of every command and query.
---

Cratis Arc can describe who may do what in an application: the roles it uses, and what each command and query requires. Declare the roles your application uses when something outside it manages role assignments, such as Cratis Identity, and needs to know which roles exist and what they mean.

A declaration describes a role. It grants the role to nobody and changes no authorization check: `[Roles]`, `[Authorize]` and policies on commands and queries keep deciding, as described in [authorizing commands and queries](authorizing-commands-and-queries.md).

## Declare a role

Apply `[DeclareRole]` from `Cratis.Arc.Authorization` to an assembly that holds commands or queries, or to the entry assembly. It can be applied more than once:

```csharp
using Cratis.Arc.Authorization;

[assembly: DeclareRole("Maintainer", Description = "Runs the workspace", Carries = ["cratis-identity:access-administrator"])]
[assembly: DeclareRole("Reader", Description = "Reads the workspace")]
[assembly: DeclareRole("Operator", Description = "Operates the service", OperatorOnly = true)]
```

| Value | Meaning |
| --- | --- |
| Name | The role, as `[Roles]` names it. Role names are case-sensitive. |
| `Description` | What the role is for, for whoever assigns it. |
| `Carries` | Other roles a holder of this role also holds. A role cannot carry itself. |
| `OperatorOnly` | Only the operator of the application may assign the role. |

You can also declare a role while composing the application, through `arc.Authorization`:

```csharp
builder.AddCratisArc(configureBuilder: arc => arc.Authorization
    .DeclareRole(new RoleDeclaration("Maintainer", "Runs the workspace", ["cratis-identity:access-administrator"]))
    .DeclareRole(new RoleDeclaration("Reader", "Reads the workspace")));
```

Both forms produce a `RoleDeclaration`. Declaring the same role twice with the same content counts once; the order of `Carries` does not matter.

## Read the authorization manifest

Arc builds an `AuthorizationManifest` from the declared roles and the discovered commands and queries. Resolve `IAuthorizationManifest` and read `Current`:

```csharp
using Cratis.Arc.Authorization;

public class RoleCatalog(IAuthorizationManifest manifest)
{
    public IEnumerable<string> RoleNames => manifest.Current.Roles.Select(role => role.Name);
}
```

The manifest holds:

- `Roles`: every declared role, and every role a command or query names in `[Roles]` or `[Authorize(Roles = ...)]` without declaring it. A role that is only named gets an empty description, carries nothing and is not operator-only.
- `Operations`: one `OperationAuthorization` per command and query, with its `Kind` (`Command` or `Query`), its `Name`, and the `Roles`, `Policies` and `Scopes` it declares, and whether it `AllowsAnonymous`. A model-bound command is named by its full type name, a query by its fully qualified query name, and a controller action by its controller's full name and the action's name.

Everything is in a fixed order, so the same application always produces an equal manifest: roles by name, operations by kind and then name, and every list of names in ordinal order. Two manifests compare equal when their contents are equal, which lets a consumer tell a changed manifest from an unchanged one.

`Roles` on an operation lists every role it names. Whether a caller needs one of them or several follows from the attributes, as described in [the attribute reference](attributes.md#authorization).

## Invalid declarations stop the application

Arc builds the manifest while it validates authorization at startup, before the host accepts traffic. These declarations stop the application with `InvalidAuthorizationConfiguration`:

- A role with a blank name, or carrying a role with a blank name.
- A role that carries itself.
- The same role declared twice with a different description, different carried roles or a different operator restriction.

## See also

- [Authorizing commands and queries](authorizing-commands-and-queries.md): the attributes that protect operations.
- [Identity contracts](identity/contracts.md): roles a details provider adds to `/.cratis/me`.
- [Attribute reference](attributes.md#authorization).
