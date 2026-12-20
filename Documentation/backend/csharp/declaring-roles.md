---
title: "Cratis Arc roles: declare roles and read the authorization manifest"
description: Declare the roles a Cratis Arc application uses as types, or with attributes, and read the authorization manifest that lists them at /.cratis/authorization.
---

Cratis Arc can describe who may do what in an application: the roles it uses, and what each command and query requires. Declare the roles your application uses when something outside it manages role assignments, such as Cratis Identity, and needs to know which roles exist and what they mean.

A declaration describes a role. It grants the role to nobody and changes no authorization check: `[Roles]`, `[Authorize]` and policies on commands and queries keep deciding, as described in [authorizing commands and queries](authorizing-commands-and-queries.md).

## Declare a role as a type

A role is a type that derives from `Role`. Its name is the name of the role, and its XML documentation summary is its description. This is how audiences are declared for [availability](availability.md), and it keeps the role, what it carries and where it is required in one place that the compiler checks:

```csharp
using Cratis.Arc.Authorization;

/// <summary>Reads the workspace.</summary>
public class Reader : Role;

/// <summary>Runs the workspace.</summary>
[Carries<Reader>]
[Carries("cratis-identity:access-administrator")]
public class Maintainer : Role;

/// <summary>Operates the service.</summary>
[Role(OperatorOnly = true)]
public class Operator : Role;
```

Require the role with `[Roles<T>]` instead of a string. Several role types in one attribute mean any one of them, like `[Roles("A", "B")]`, and several attributes mean all of them:

```csharp
[Command]
[Roles<Maintainer>]
public record RenameWorkspace(string Name);

[ReadModel]
[Roles<Maintainer, Reader>]
public record WorkspaceDetails(string Name);
```

Arc finds every concrete type that derives from `Role` with its types discovery, so there is no list to keep in step. The role is in the manifest whether or not an operation requires it.

| Part | Meaning |
| --- | --- |
| The type name | The name of the role. Role names are case-sensitive. |
| Summary | What the role is for, for whoever assigns it. `[Role(Description = "...")]` says it instead. |
| `[Role(Name = "...")]` | Pins the name when it must differ from the type name. Do this when the role already exists as a claim, because renaming the type would otherwise change the role. |
| `[Role(OperatorOnly = true)]` | Only the operator of the application may assign the role. |
| `[SystemOwnerRole]` | The role is for the organization that owns the solution. It is surfaced and assignable only in the system owner tenant, and a holder there holds it in every tenant they enter. See [System owner roles](#system-owner-roles). |
| `[Carries<TRole>]` | Another role of the application that a holder of this role also holds. |
| `[Carries("name")]` | A role by name, for a role that is not a type of this application, such as `cratis-identity:access-administrator`. |

The string forms below, `[DeclareRole]`, `RoleDeclaration` and `[Roles("...")]`, keep working and mean the same. A role declared as a type and again with `[DeclareRole]` under the same name must say the same, otherwise the application stops at startup.

## System owner roles

A solution that serves its customers from one deployment has an organization that owns it: the company running it. Some roles only make sense for that organization's people, such as the support staff who may visit a customer. Mark those roles as system owner roles:

```csharp
using Cratis.Arc.Authorization;

[SystemOwnerRole]
public class Support : Role;
```

The manifest carries `SystemOwner = true` for the role (`systemOwner` over HTTP). Whatever manages role assignments, such as Cratis Identity, surfaces the role and lets it be assigned only in the system owner tenant, and a person who holds it there holds it in every tenant they enter. The marker grants the role to nobody, and it is not the same as `OperatorOnly`, which says who may assign a role rather than where.

## Declare a role with an attribute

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

Use `[DeclareSystemOwnerRole]` instead of `[DeclareRole]` for a [system owner role](#system-owner-roles); it takes the same values.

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

`Roles` lists the roles reported for the operation, not whether a caller needs one or several of them. See [the attribute reference](attributes.md#authorization) and [authorization in controllers](asp-net-core/authorization.md#authorization-in-controllers) for how the requirements compose.

## Read it over HTTP

`GET /.cratis/authorization` answers the same manifest as JSON, so tooling and other services can learn which roles an application has and what each command and query requires without running its code:

```json
{
  "roles": [
    { "name": "Maintainer", "description": "Runs the workspace.", "carries": ["Reader", "cratis-identity:access-administrator"], "operatorOnly": false },
    { "name": "Reader", "description": "Reads the workspace.", "carries": [], "operatorOnly": false }
  ],
  "operations": [
    { "kind": "Command", "name": "Workspaces.RenameWorkspace", "roles": ["Maintainer"], "policies": [], "scopes": [], "allowsAnonymous": false }
  ]
}
```

It is a discovery endpoint like `/.cratis/commands`: anonymous in Development, and authenticated, with the roles set in `Cratis:Arc:Introspection:Roles` when you set them, everywhere else.

## Invalid declarations stop the application

Arc builds the manifest while it validates authorization at startup, before the host accepts traffic. These declarations stop the application with `InvalidAuthorizationConfiguration`:

- A role with a blank name, or carrying a role with a blank name.
- A role that carries itself.
- The same role declared twice with a different description, different carried roles or a different operator restriction.

## See also

- [Authorizing commands and queries](authorizing-commands-and-queries.md): the attributes that protect operations.
- [Declaring availability with types](availability-engine/typed-declarations.md): the same approach for audiences.
- [Identity contracts](identity/contracts.md): roles a details provider adds to `/.cratis/me`.
- [Attribute reference](attributes.md#authorization).
