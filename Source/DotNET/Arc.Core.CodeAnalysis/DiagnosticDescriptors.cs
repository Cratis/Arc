// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.CodeAnalysis;

/// <summary>
/// Diagnostic descriptors for Arc analyzers.
/// </summary>
static class DiagnosticDescriptors
{
    /// <summary>
    /// ARC0001: Incorrect Query method signature on ReadModel.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0001_IncorrectQueryMethodSignature = new(
        id: "ARC0001",
        title: "Incorrect Query method signature on ReadModel",
        messageFormat: "Query method '{0}' on ReadModel '{1}' returns '{2}'. Change it to return '{1}', a collection of '{1}', Task<{1}>, Task<IEnumerable<{1}>>, IAsyncEnumerable<{1}>, or ISubject<{1}>.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Fix by changing the query method return type so it returns the read model itself or one of the allowed wrappers/collections of the same read model type.");

    /// <summary>
    /// ARC0002: Missing [Command] attribute on command-like type.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0002_MissingCommandAttribute = new(
        id: "ARC0002",
        title: "Missing [Command] attribute on command-like type",
        messageFormat: "Type '{0}' has a Handle method but is missing [Command]. Add [Command] to '{0}' or rename/remove Handle if it is not a command.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Fix by annotating the type with [Command] when it is intended to be a model-bound command. If not a command, avoid a public Handle pattern that looks like a command handler.");

    /// <summary>
    /// ARC0003: Handle() must be on [Command] type.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0003_HandleMustBeOnCommandType = new(
        id: "ARC0003",
        title: "Handle() must be on [Command] type",
        messageFormat: "Type '{0}' defines Handle() for command '{1}'. Move this logic to a public instance Handle() method on '{1}'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Fix by placing command handling logic on the [Command] type itself. External handler classes should not define public Handle methods that take a [Command] parameter.");

    /// <summary>
    /// ARC0004: [Command] type must have public Handle().
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0004_CommandMustHavePublicHandle = new(
        id: "ARC0004",
        title: "[Command] type must have public Handle() method",
        messageFormat: "Command type '{0}' must declare a public instance Handle() method. Add public Handle() on '{0}' or remove [Command] if it is not a command.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Fix by adding a public instance Handle() method to the [Command] type. Non-public Handle methods do not satisfy the model-bound command contract.");

    /// <summary>
    /// ARC0005: Value produced by Provide is not consumed by Handle.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0005_ProvidedValueNotConsumed = new(
        id: "ARC0005",
        title: "Value produced by Provide is not consumed by Handle",
        messageFormat: "Value of type '{0}' produced by the Provide method on command '{1}' is not consumed by any Handle parameter. Add a matching Handle parameter or remove the value from Provide.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Fix by adding a Handle parameter that consumes the value the Provide method returns, or by removing the unused value from Provide. Control values (ValidationResult, AuthorizationResult, CommandResult) are exempt because they short-circuit execution rather than feed Handle.");

    /// <summary>
    /// ARC0006: Command-scoped read model can be missing.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0006_CommandScopedReadModelCanBeMissing = new(
        id: "ARC0006",
        title: "Command-scoped read model can be missing",
        messageFormat: "Read model parameter '{0}' on '{1}' is non-nullable, but command-scoped read models can be missing",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Make the read model parameter nullable when absence is part of the command's valid behavior. Keep it non-nullable when absence should fail as a required dependency, or inject IReadModels for explicit existence checks.");

    /// <summary>
    /// ARC0007: Command should be declared as a record.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0007_CommandShouldBeRecord = new(
        id: "ARC0007",
        title: "Command should be declared as a record",
        messageFormat: "Command '{0}' is declared as a class. Declare it as a record for value equality, immutability, and concise syntax.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Commands are immutable data structures and should be declared as records. Records give value equality, immutability, and concise positional syntax that the model-bound command pipeline relies on. Change the 'class' declaration to 'record'.");

    /// <summary>
    /// ARC0008: ReadModel should be declared as a record.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0008_ReadModelShouldBeRecord = new(
        id: "ARC0008",
        title: "ReadModel should be declared as a record",
        messageFormat: "ReadModel '{0}' is declared as a class. Declare it as a record for value equality, immutability, and concise syntax.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Read models are immutable projections of events and should be declared as records. Records give value equality, immutability, and concise positional syntax. Change the 'class' declaration to 'record'.");

    /// <summary>
    /// ARC0009: Concept should be declared as a record.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0009_ConceptShouldBeRecord = new(
        id: "ARC0009",
        title: "Concept should be declared as a record",
        messageFormat: "Concept '{0}' inherits ConceptAs<T> but is declared as a class. Declare it as a record so value equality and immutability work as intended.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Concepts inherit ConceptAs<T> to wrap a primitive in a strongly-typed domain value. They must be declared as positional records so that value equality, immutability, and the implicit conversions behave correctly. Change the 'class' declaration to 'record'.");

    /// <summary>
    /// ARC0010: Command Handle() wraps a synchronous result in a Task.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0010_CommandHandleWrapsSynchronousResultInTask = new(
        id: "ARC0010",
        title: "Command Handle() wraps a synchronous result in a Task",
        messageFormat: "Handle() on command '{0}' returns a Task but never awaits anything. Return the synchronous shape directly instead of wrapping it in a Task.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The command pipeline accepts the synchronous return shape directly. A Handle() that returns Task<T>/Task without awaiting — whether declared 'async' with no await, or wrapping the value in Task.FromResult/Task.CompletedTask — is pure noise. Unwrap it to return the event or result shape directly.");

    /// <summary>
    /// ARC0011: [Roles] argument should use nameof instead of a string literal.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0011_RolesArgumentShouldUseNameof = new(
        id: "ARC0011",
        title: "[Roles] argument should use nameof instead of a string literal",
        messageFormat: "[Roles] argument \"{0}\" is a string literal. Use nameof(...) so it stays in sync with the role definition.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A string literal role silently desynchronizes from the role enum on rename — the authorization check then never matches and the endpoint is effectively locked, or worse, matches a stale role. Use nameof(<EnumType>.<Member>) so a rename is a compile error rather than a silent authorization failure.");

    /// <summary>
    /// ARC0012: Arc artifact throws a built-in exception type.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0012_ArcArtifactThrowsBuiltInException = new(
        id: "ARC0012",
        title: "Arc artifact throws a built-in exception type",
        messageFormat: "'{0}' is a built-in exception type thrown from an Arc artifact. Throw a domain-named exception type instead so the failure carries domain meaning.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Domain failures raised from Arc artifacts — command Handle() methods, CommandValidator<T>/ConceptValidator<T> validators, and reactor handlers — should be expressed as domain-named exception types (or validator rejections). Built-in exceptions like InvalidOperationException, ArgumentException, or Exception carry no domain meaning to the caller or the log.");

    /// <summary>
    /// ARC0013: Validator rule dereferences a possibly-null concept member.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0013_ValidatorDereferencesNullConcept = new(
        id: "ARC0013",
        title: "Validator rule dereferences a possibly-null concept member",
        messageFormat: "Concept '{0}' may be null at validation time; dereferencing its member in a validator rule throws instead of producing a validation error. Validate '{0}' first, or guard the rule with '.When(...)'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A FluentValidation rule selector that dereferences a member of a ConceptAs<T> property assumes the concept is non-null. Because model-bound input can be deserialized with a null concept, the rule throws a NullReferenceException at validation time instead of producing a validation error. Validate the concept itself first (when it is required) or guard the rule with a null check (when it is optional), so invalid input is reported as a validation failure rather than crashing.");

    /// <summary>
    /// ARC0014: Generic query method on ReadModel.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0014_QueryMethodCannotBeGeneric = new(
        id: "ARC0014",
        title: "Generic query method on ReadModel",
        messageFormat: "Method '{0}' on ReadModel '{1}' returns a query shape but is generic, so it can never be invoked as a query. Make it non-generic, or move it off the ReadModel if it is a composition helper.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A static method on a read model is discovered as a query by its return type alone, so a generic composition helper that happens to return the read model's query shape is registered and routed as an endpoint. A query is invoked with arguments resolved from the request, which leaves nothing to close the method's type parameters with, so every call fails. Make the method non-generic, or move it off the read model.");

    /// <summary>
    /// ARC0015: Query parameter converted to a concept in the method body.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0015_QueryParameterShouldBeConcept = new(
        id: "ARC0015",
        title: "Query parameter converted to a concept in the method body",
        messageFormat: "Parameter '{0}' is declared as '{1}' and converted to '{2}' inside the method, so Arc never runs {2}'s validator on the incoming value. Declare the parameter as '{2}'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Arc coerces a query argument to the declared parameter type before validation runs, and resolves a ConceptAs<T>'s validator by the value's runtime type — so a parameter declared as the concept is validated, and one declared as a raw string or Guid is not. Converting inside the body produces the concept the query wanted while skipping the rules that guard it, silently and with nothing in the build, the lint step or the spec suite to notice. Declare the parameter as the concept. Two things change when you do: an omitted argument deserializes to null rather than to the concept's NotSet, so a null-safe guard over the raw value has to be made null-aware rather than deleted; and the concept's validator becomes reachable, which is what is wanted for a keyed lookup and may be too strict for free-text search — suppress the rule at those sites.");

    /// <summary>
    /// ARC0019: [AllowAnonymous] declared together with [Authorize] or [Roles] on one declaration.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0019_ConflictingAuthorizationOnDeclaration = new(
        id: "ARC0019",
        title: "[AllowAnonymous] conflicts with [Authorize] or [Roles] on the same declaration",
        messageFormat: "'{0}' is marked both [AllowAnonymous] and [{1}]. The two contradict each other, and Arc rejects the declaration. Keep one of them.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A single declaration that both opens itself to anonymous callers and restricts itself to authenticated or role-holding ones has no defensible reading. Arc rejects it with AmbiguousAuthorizationLevel regardless of evaluator order. Declare one or the other. Overriding a class-level declaration on one query method is a different, supported thing and is not reported.");

    /// <summary>
    /// ARC0020: ASP.NET Core authorization attribute on a model-bound Arc artifact without Arc's ASP.NET Core integration.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0020_AspNetAuthorizationAttributeOnModelBoundArtifact = new(
        id: "ARC0020",
        title: "ASP.NET Core authorization attribute is not enforced without Arc's ASP.NET Core integration",
        messageFormat: "[{0}] on '{1}' comes from Microsoft.AspNetCore.Authorization, and this project does not use Arc's ASP.NET Core integration, which is what enforces it. Use Cratis.Arc.Authorization.{2}Attribute instead.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Arc's ASP.NET Core integration (the Cratis.Arc package) enforces ASP.NET Core's [Authorize] and [AllowAnonymous] on model-bound commands and read models alongside Arc's own attributes. A project hosted without it - on Arc Core's own HTTP host, for example - has nothing that reads the ASP.NET Core attributes, so a command marked with one stays open to every caller. Use the Arc attribute of the same name, which every Arc host enforces.");

    /// <summary>
    /// ARC0021: Authentication scheme that requires the ASP.NET Core host.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0021_AuthorizationSettingNotEvaluated = new(
        id: "ARC0021",
        title: "Authentication scheme requires the ASP.NET Core host",
        messageFormat: "[{0}] on '{1}' sets {2}, which requires Arc's ASP.NET Core integration. The standalone Arc host rejects this setting at startup.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Named policies are supported on both Arc hosts. AuthenticationSchemes requires the ASP.NET Core host's authentication service; the standalone Arc host rejects explicit schemes at startup. Use Arc's ASP.NET Core integration for scheme-specific authentication.");

    /// <summary>
    /// ARC0022: Invalid generated value parameter type.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0022_InvalidGeneratedValueType = new(
        id: "ARC0022",
        title: "Invalid generated value parameter type",
        messageFormat: "Generated parameter '{0}' of type '{1}' must be non-nullable and implement Cratis.Concepts.IGeneratable<TSelf> or IGeneratableInContext<TSelf> for itself. Use a non-nullable generatable type.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Generated Handle parameters must implement IGeneratable<TSelf> or IGeneratableInContext<TSelf> with their own type as TSelf. Parameters whose runtime nullable read state is Nullable, and by-reference parameters, cannot be generated.");

    /// <summary>
    /// ARC0023: Generated value declared outside a command Handle method.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0023_GeneratedValueOutsideHandle = new(
        id: "ARC0023",
        title: "Generated value declared outside a command Handle method",
        messageFormat: "Parameter '{0}' uses [GeneratedValue] on a method other than a non-static Handle(), or on a read-model or controller method. Move the generated parameter to a command's Handle() method or remove [GeneratedValue].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "GeneratedValue is invalid on methods not named Handle, static methods, read-model methods, and controller methods. Unused instance Handle declarations are not reported; the runtime never reads them.");

    /// <summary>
    /// ARC0024: Generated value names must be non-empty and unique.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0024_InvalidGeneratedValueName = new(
        id: "ARC0024",
        title: "Generated value names must be non-empty and unique",
        messageFormat: "Generated parameter '{0}' on command '{1}' has an empty or duplicate generated value name. Use a non-empty name unique within Handle(); names are case-sensitive.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The explicit GeneratedValue name, or the parameter name when no explicit name is supplied, must be non-empty and unique within the command using ordinal comparison.");

    /// <summary>
    /// ARC0025: Provide supplies a generated value type.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0025_ProvidedGeneratedValue = new(
        id: "ARC0025",
        title: "Provide supplies a generated value type",
        messageFormat: "Provide() on command '{2}' supplies type '{1}', but generated parameter '{0}' always uses generation instead. Remove the redundant provided value, or remove [GeneratedValue] if Provide should supply this parameter.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Generated parameters are resolved before matching Provide values, so Provide cannot override them. Other unmarked Handle parameters can still consume provided values of the same type.");

    /// <summary>
    /// ARC0027: Generated value implements both generation contracts.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0027_DualGeneratedValueContracts = new(
        id: "ARC0027",
        title: "Generated value implements both generation contracts",
        messageFormat: "Generated parameter '{0}' of type '{1}' implements both generation contracts. Arc uses the context form; the plain New() is never called by Arc.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Arc prefers IGeneratableInContext<TSelf> when a generated parameter implements both interfaces. Remove the plain contract if it has no other callers.");

    /// <summary>
    /// ARC0028: Move inline generation to a generated parameter.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0028_InlineGeneratedValue = new(
        id: "ARC0028",
        title: "Move inline generation to a generated parameter",
        messageFormat: "Move inline generation of '{0}' to a [GeneratedValue] Handle parameter so scenarios can pin it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "A generated parameter keeps generation outside the command's decision and allows scenario pinning. The concept must own its generation strategy.");

    /// <summary>
    /// ARC0029: Non-public static method is not exposed as a query.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0029_NonPublicQuery = new(
        id: "ARC0029",
        title: "Non-public static method is not exposed as a query",
        messageFormat: "Non-public static method '{0}' on ReadModel '{1}' is not exposed as a query; make it public to expose it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Only public static methods can become query endpoints. Non-public query-shaped methods and non-public methods marked [Query] are never exposed, regardless of the read-model type's visibility.");

    /// <summary>
    /// ARC0033: Specification file is not completely wrapped in a Debug guard.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0033_SpecificationDebugGuard = new(
        id: "ARC0033",
        title: "Specification file is not completely wrapped in a Debug guard",
        messageFormat: "Specification file '{0}' is compiled into the shipping assembly '{1}' without a complete '#if DEBUG' guard; wrap the entire file content in '#if DEBUG' and '#endif' or move it to a dedicated specification project",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false,
        description: "Specifications colocated with application code must not ship in Release builds. Wrap everything after the file header in a single '#if DEBUG' region with no '#else' or '#elif', or move the file to a dedicated specification project, which is exempt. This check is opt-in: enable it with 'dotnet_diagnostic.ARC0033.severity'.");

    /// <summary>
    /// ARC0034: Command or exposed query method without an explicit authorization decision.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0034_MissingAuthorizationDecision = new(
        id: "ARC0034",
        title: "Command or query does not declare an explicit authorization decision",
        messageFormat: "The {0} '{1}' does not declare an explicit authorization decision; declare one with [Authorize] or [AllowAnonymous] on it or on its type",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false,
        description: "Applications that want every model-bound command and exposed read-model query method to state its authorization intent can require an explicit [Authorize] (including [Roles]) or [AllowAnonymous] declaration on the member or its type. This is a declaration policy only: Arc's runtime fallback authorization baselines remain supported, and this check is opt-in via 'dotnet_diagnostic.ARC0034.severity'.");

    /// <summary>
    /// ARC0035: Service locator used in a slice.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0035_NoServiceLocatorInSlice = new(
        id: "ARC0035",
        title: "Service locator used in a slice",
        messageFormat: "'{0}' is a service locator; declare the services this slice needs as parameters instead",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A command, read model, reactor, reducer or projection must state what it depends on. Resolving services from IServiceProvider or IServiceScopeFactory (GetService, GetRequiredService, CreateScope) hides the dependencies and makes the slice impossible to specify with its collaborators.");

    /// <summary>
    /// ARC0036: A handler has too many dependencies.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0036_TooManyHandlerDependencies = new(
        id: "ARC0036",
        title: "Handler has too many dependencies",
        messageFormat: "{0} '{1}' has {2} dependencies (maximum is {3}); split the slice by the question each part answers",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A command Handle method, a read model query method or a reactor constructor takes at most six dependencies. Parameters that carry data are not counted: generated values, value types, strings, records (concepts included) and collections of these. Neither are a CancellationToken and parameters with a default value. More means the slice answers more than one question.");

    /// <summary>
    /// ARC0037: HTTP request types used in a slice.
    /// </summary>
    public static readonly DiagnosticDescriptor ARC0037_NoHttpRequestInSlice = new(
        id: "ARC0037",
        title: "HTTP request type used in a slice",
        messageFormat: "'{0}' ties the slice to the HTTP request; take the tenant, identity and values from Arc instead",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A command, read model, reactor, reducer or projection runs in a context where Arc has already set the tenant and the identity. Reading IHttpContextAccessor, HttpContext, HttpRequest or IHeaderDictionary brings back resolving the tenant from a header.");

    const string Category = "Arc";
}
