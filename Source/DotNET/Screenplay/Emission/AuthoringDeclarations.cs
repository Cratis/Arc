// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Commands;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.Emission;

/// <summary>Rejects ambiguous authoring declarations before any command references them.</summary>
public static class AuthoringDeclarations
{
    /// <summary>Retains only uniquely nameable operation systems and compatible source-owned streams.</summary>
    /// <param name="model">The whole application.</param>
    /// <param name="diagnostics">Where ambiguity is reported.</param>
    /// <param name="authoringOnlyConstructs">Whether syntax-only route mappings may be retained.</param>
    /// <returns>The model with ambiguous authoring intent omitted.</returns>
    public static ApplicationModel Resolve(ApplicationModel model, ScreenplayDiagnostics diagnostics, bool authoringOnlyConstructs = true)
    {
        var commands = model.Slices.SelectMany(slice => slice.Commands).ToArray();
        var systems = commands.SelectMany(command => command.Authoring?.Operations ?? []).GroupBy(operation => operation.System, StringComparer.Ordinal)
            .Where(group => group.Select(operation => operation.SystemTypeIdentity).Distinct(StringComparer.Ordinal).Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var routes = commands.SelectMany(ProductionRouteAdmission.Routes).ToArray();
        var conflictingSources = EventSourceDeclarations.Resolve(routes, model.DeclaredEventSources, EventSourceDeclarations.ObservedRoutes(model)).ConflictingSources.ToHashSet(StringComparer.Ordinal);

        var reads = commands.SelectMany(command => command.Authoring?.Reads ?? []).ToArray();
        var projections = model.Slices.SelectMany(slice => slice.Projections.Select(projection => (projection.ReadModel, slice.Namespace))).ToArray();
        var readOwners = reads.GroupBy(read => read.Name, StringComparer.Ordinal)
            .Where(group => group.All(read => read.Properties.Count > 0 && read.Namespace == group.First().Namespace && read.Properties.SequenceEqual(group.First().Properties)) &&
                projections.Count(projection => projection.ReadModel == group.Key) == 1)
            .ToDictionary(group => group.Key, group => projections.Single(projection => projection.ReadModel == group.Key).Namespace, StringComparer.Ordinal);

        var resolution = new AuthoringResolution(systems, conflictingSources, readOwners, model, diagnostics, authoringOnlyConstructs);
        var resolved = model with
        {
            Slices = model.Slices.Select(slice => ResolveSlice(slice, resolution)).ToList()
        };

        return RemoveOrphans(model, CommandProductionPruning.Complete(model, resolved, diagnostics));
    }

    /// <summary>Removes declarations used only by authoring intent that was withheld.</summary>
    /// <param name="original">The model before authoring admission.</param>
    /// <param name="resolved">The model after authoring admission.</param>
    /// <returns>The admitted model without orphan declarations.</returns>
    public static ApplicationModel RemoveOrphans(ApplicationModel original, ApplicationModel resolved)
    {
        var candidates = ReachableTypes(AuthoringTypes(original), original);
        var retained = ReachableTypes(RootTypes(resolved).Concat(resolved.Types.Where(type => !candidates.Contains(type.Name)).Select(type => type.Name)), resolved);
        candidates.ExceptWith(retained);

        return resolved with
        {
            Concepts = resolved.Concepts.Where(concept => !candidates.Contains(concept.Name)).ToList(),
            Types = resolved.Types.Where(type => !candidates.Contains(type.Name)).ToList()
        };
    }

    /// <summary>
    /// Withholds reads of omitted declarations and every authoring mapping depending on them.
    /// </summary>
    /// <param name="command">The command referencing read models.</param>
    /// <param name="application">The event declarations typing required payloads.</param>
    /// <param name="omitted">The omitted declaration names.</param>
    /// <param name="diagnostics">The loss reports.</param>
    /// <param name="location">The command's slice.</param>
    /// <returns>The command without unavailable read dependencies.</returns>
    internal static CommandModel WithoutReadModels(CommandModel command, ApplicationModel application, IReadOnlySet<string> omitted, ScreenplayDiagnostics diagnostics, string location)
    {
        if (command.Authoring is not { } authoring)
        {
            return command;
        }
        var unavailable = authoring.Reads.Where(read => omitted.Contains(read.Name)).Select(read => read.Alias).ToHashSet(StringComparer.Ordinal);

        return WithoutReads(
            command,
            application,
            unavailable,
            diagnostics,
            location,
            $"Command '{command.Name}': an omitted read model or withheld authoring read cannot be read; its dependency, requirements and mappings were left in code");
    }

    /// <summary>
    /// Withholds reads by alias and every authoring mapping depending on them.
    /// </summary>
    /// <param name="command">The command referencing the reads.</param>
    /// <param name="application">The event declarations typing required payloads.</param>
    /// <param name="unavailable">The aliases of the reads to withhold.</param>
    /// <param name="diagnostics">The loss reports.</param>
    /// <param name="location">The command's slice.</param>
    /// <param name="reason">The reason reported for the withheld reads.</param>
    /// <returns>The command without the withheld reads and what depends on them.</returns>
    internal static CommandModel WithoutReads(CommandModel command, ApplicationModel application, IReadOnlySet<string> unavailable, ScreenplayDiagnostics diagnostics, string location, string reason)
    {
        if (command.Authoring is not { } authoring || unavailable.Count == 0)
        {
            return command;
        }

        diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandProvisioning, reason, location);
        var operations = authoring.Operations.Where(operation =>
        {
            if (!operation.Mappings.Any(mapping => mapping.Source is PropertyPathSource path && ReferencesRead(path.Path, unavailable)))
            {
                return true;
            }

            diagnostics.Information(
                ScreenplayDiagnosticCodes.UnreadableCommandOperation,
                $"Command '{command.Name}': operation '{operation.Name}' depends on an omitted read model and was left out",
                location);

            return false;
        }).ToList();

        return RetainGuardedHandler(command, command with
        {
            Produces = PruneReadProductions(command, unavailable, new(application, diagnostics, location)),
            Authoring = authoring with
            {
                Reads = authoring.Reads.Where(read => !unavailable.Contains(read.Alias)).ToList(),
                Requirements = authoring.Requirements.Where(requirement => !ReferencesRead(requirement.Condition, unavailable)).ToList(),
                Operations = operations
            }
        });
    }

    /// <summary>Restores code handlers when admission could not keep all of their reads and requirements.</summary>
    /// <param name="analyzed">The model before admission.</param>
    /// <param name="admitted">The model after admission.</param>
    /// <returns>The admitted model with guarded handlers restored where necessary.</returns>
    internal static ApplicationModel RetainGuardedHandlers(ApplicationModel analyzed, ApplicationModel admitted)
    {
        var guarded = analyzed.Slices.SelectMany(slice => slice.Commands.Where(command => command.HasNoFactBehavior && command.Authoring is { Reads.Count: > 0 })
            .Select(command => (Slice: slice, Command: command))).ToLookup(entry => CommandOrigin(entry.Slice, entry.Command), entry => entry.Command);
        return admitted with
        {
            Slices = admitted.Slices.Select(slice => slice with
            {
                Commands = slice.Commands.Select(command => guarded[CommandOrigin(slice, command)].Aggregate(command, (kept, original) => RetainGuardedHandler(original, kept))).ToList()
            }).ToList()
        };
    }

    static (string Namespace, string Slice, string Command, string? Identity, string? Path, int Position) CommandOrigin(SliceModel slice, CommandModel command) =>
        (slice.Namespace, slice.Name, command.Name, command.DeclaredAt.Identity, command.DeclaredAt.Tree?.FilePath, command.DeclaredAt.Span.Start);

    static CommandModel RetainGuardedHandler(CommandModel original, CommandModel retained)
    {
        if (!original.HasNoFactBehavior || original.Authoring is not { } before ||
            (before.Reads.All(read => retained.Authoring?.Reads.Any(kept =>
                kept.Name == read.Name && kept.Alias == read.Alias && kept.Key == read.Key && kept.Protected == read.Protected) == true) &&
             before.Requirements.All(requirement => retained.Authoring?.Requirements.Contains(requirement) == true)))
        {
            return retained;
        }

        var aliases = before.Reads.Select(read => read.Alias).ToHashSet(StringComparer.Ordinal);
        return retained with
        {
            HasNoFactBehavior = false,
            Authoring = retained.Authoring is { } authoring ? authoring with
            {
                Response = null,
                ResponseFields = [],
                Requirements = authoring.Requirements.Where(requirement =>
                    !requirement.FromRenderedReadGuard || ReferencesRead(requirement.Condition, aliases)).ToList()
            } : null
        };
    }

    static HashSet<string> ReachableTypes(IEnumerable<string> roots, ApplicationModel model)
    {
        var reached = roots.ToHashSet(StringComparer.Ordinal);
        var pending = new Queue<string>(reached);
        while (pending.TryDequeue(out var name))
        {
            foreach (var property in model.Types.Where(type => type.Name == name).SelectMany(type => type.Properties))
            {
                if (reached.Add(property.Type.Name))
                {
                    pending.Enqueue(property.Type.Name);
                }
            }
        }

        return reached;
    }

    static IEnumerable<string> AuthoringTypes(ApplicationModel model) => model.Slices.SelectMany(slice => slice.Commands)
        .SelectMany(command => command.Authoring is { } authoring
            ? authoring.Generated.Select(property => property.Type.Name)
                .Concat(authoring.Reads.SelectMany(read => read.Properties).Select(property => property.Type.Name))
                .Concat(authoring.Operations.SelectMany(operation => operation.Inputs).Select(property => property.Type.Name))
                .Concat(authoring.Route is { } route ? new[] { route.IdentifierType?.Name, route.StreamIdType?.Name }.OfType<string>().Concat(route.StreamIdParts.Select(part => part.Type.Name)) : [])
            : []);

    static IEnumerable<string> RootTypes(ApplicationModel model) => AuthoringTypes(model)
        .Concat(model.DeclaredEventSources.SelectMany(source => source.Streams.SelectMany(stream =>
            stream.StreamIdParts.Select(part => part.Type.Name).Append(stream.StreamIdType?.Name)).Append(source.IdentifierType?.Name)).OfType<string>())
        .Concat(model.Slices.SelectMany(slice => slice.Events).SelectMany(@event => @event.Properties).Select(property => property.Type.Name))
        .Concat(model.Slices.SelectMany(slice => slice.Commands).SelectMany(command => command.Properties).Select(property => property.Type.Name))
        .Concat(model.Slices.SelectMany(slice => slice.Queries).SelectMany(query => query.Filters.Concat(query.By is { } by ? [by] : [])
            .Select(property => property.Type.Name).Prepend(query.ReturnType.Name)))
        .Concat(model.Slices.SelectMany(slice => slice.Screens).SelectMany(screen => screen.Data).Select(data => data.Type.Name))
        .Concat(model.Slices.SelectMany(slice => slice.ReadModels).SelectMany(readModel => readModel.Properties).Select(property => property.Type.Name));

    static List<ProducesModel> PruneReadProductions(CommandModel command, IReadOnlySet<string> unavailable, ReadPruningScope scope) => command.Produces.Select(production =>
    {
        if (production.When is { } condition && ReferencesRead(condition, unavailable))
        {
            scope.Diagnostics.Information(
                ScreenplayDiagnosticCodes.UnmappableCommandProduction,
                $"Production '{production.EventName}' was left out because its condition depends on an unavailable read",
                $"{scope.Location}.{command.Name}");

            return null;
        }
        var omitted = production.Mappings.Where(mapping => mapping.Source is PropertyPathSource path && ReferencesRead(path.Path, unavailable)).ToList();

        return CommandProductionPruning.WithoutMappings(production, omitted, scope.Application, scope.Diagnostics, $"{scope.Location}.{command.Name}");
    }).OfType<ProducesModel>().ToList();

    static bool ReferencesRead(string path, IReadOnlySet<string> aliases) => aliases.Contains(path.Split('.')[0]);

    static bool ReferencesRead(ConditionModel condition, IReadOnlySet<string> aliases) => condition switch
    {
        ComparisonCondition comparison => ReferencesRead(comparison.Left, aliases) || (comparison.Right is PropertyPathSource path && ReferencesRead(path.Path, aliases)),
        LogicalCondition logical => ReferencesRead(logical.Left, aliases) || ReferencesRead(logical.Right, aliases),
        _ => false
    };

    static SliceModel ResolveSlice(SliceModel slice, AuthoringResolution resolution)
    {
        var declared = slice.Events.Select(e => e.Name).Concat(slice.Commands.Select(command => command.Name)).ToHashSet(StringComparer.Ordinal);
        var duplicateOperations = slice.Commands.SelectMany(command => command.Authoring?.Operations ?? []).GroupBy(operation => operation.Name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var owner = new AuthoringSlice(slice.Namespace, declared, duplicateOperations);
        var commands = slice.Commands.Select(command => ResolveCommand(command, owner, resolution)).ToList();

        return slice with { Commands = commands };
    }

    static CommandModel ResolveCommand(CommandModel command, AuthoringSlice slice, AuthoringResolution resolution)
    {
        if (command.Authoring is not { } authoring)
        {
            return command;
        }

        var readOwners = resolution.ReadOwners;
        var unavailableReads = authoring.Reads.Where(read => !readOwners.ContainsKey(read.Name)).Select(read => read.Alias).ToHashSet(StringComparer.Ordinal);
        var resolving = new AuthoringCommand(command, authoring, unavailableReads);
        var operations = ResolveOperations(resolving, slice, resolution);
        command = command with { Produces = ResolveProductions(command, slice, resolution) };
        var route = ResolveRoute(resolving with { Command = command }, slice, resolution);

        if (unavailableReads.Count > 0)
        {
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandProvisioning, $"Command '{command.Name}': a read model has no unique readable shape and projection in this document; its dependency, requirements and mappings were left in code", slice.Namespace);
        }

        var keptReads = authoring.Reads.Where(read => readOwners.ContainsKey(read.Name)).Select(read => read with { Namespace = readOwners[read.Name] }).ToList();
        return command with
        {
            Produces = PruneReadProductions(command, unavailableReads, new(resolution.Application, resolution.Diagnostics, slice.Namespace)),
            Authoring = authoring with
            {
                Operations = operations,
                Route = route,
                Reads = keptReads,
                Requirements = authoring.Requirements.Where(requirement => !ReferencesRead(requirement.Condition, unavailableReads)).ToList()
            }
        };
    }

    static List<OperationModel> ResolveOperations(AuthoringCommand resolving, AuthoringSlice slice, AuthoringResolution resolution) =>
        resolving.Authoring.Operations.Where(operation => KeepsOperation(operation, resolving, slice, resolution)).ToList();

    static bool IsAmbiguous(OperationModel operation, AuthoringSlice slice, AuthoringResolution resolution) =>
        resolution.Systems.Contains(operation.System) || slice.Declared.Contains(operation.Name) || slice.DuplicateOperations.Contains(operation.Name);

    static bool KeepsOperation(OperationModel operation, AuthoringCommand resolving, AuthoringSlice slice, AuthoringResolution resolution)
    {
        var command = resolving.Command;
        if (IsAmbiguous(operation, slice, resolution))
        {
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandOperation, $"Command '{command.Name}': operation '{operation.Name}' or system '{operation.System}' has ambiguous ownership and was left out", slice.Namespace);
            return false;
        }

        if (operation.Mappings.Any(mapping => mapping.Source is PropertyPathSource path && ReferencesRead(path.Path, resolving.UnavailableReads)))
        {
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandOperation, $"Command '{command.Name}': operation '{operation.Name}' depends on an unavailable read and was left out", slice.Namespace);
            return false;
        }

        return true;
    }

    static List<ProducesModel> ResolveProductions(CommandModel command, AuthoringSlice slice, AuthoringResolution resolution) =>
        command.Produces.Select(production =>
        {
            if (production.Route is not { } overrideRoute || !resolution.Sources.Contains(overrideRoute.Source))
            {
                return production;
            }
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandRoute, $"Command '{command.Name}': production '{production.EventName}' has colliding source or stream declarations; its destination and entire route were withheld", slice.Namespace);

            return production with { Route = null, Destination = null, UsesCommandContext = false, CanInline = false };
        }).ToList();

    static CommandRouteModel? ResolveRoute(AuthoringCommand resolving, AuthoringSlice slice, AuthoringResolution resolution)
    {
        var route = ResolveRouteSource(resolving, slice, resolution);
        if (route is { Stream: null })
        {
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandRoute, $"Command '{resolving.Command.Name}': the source declaration is readable, but command routing without a selected stream has no grammar counterpart", slice.Namespace);
            if (!resolution.AuthoringOnlyConstructs)
            {
                route = null;
            }
        }

        if (route is not null && CommandRouteAdmission.Failure(route, resolving.Command, resolution.Application, resolution.AuthoringOnlyConstructs) is { } failure)
        {
            resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandRoute, $"Command '{resolving.Command.Name}': {failure}; its entire route was left out", slice.Namespace);
            route = null;
        }

        return route;
    }

    static CommandRouteModel? ResolveRouteSource(AuthoringCommand resolving, AuthoringSlice slice, AuthoringResolution resolution)
    {
        var command = resolving.Command;
        var route = resolving.Authoring.Route;
        var reason = route?.Source == "Default"
            ? "source 'Default' has a reserved stored name (PLAY0273); its entire route was left out"
            : route is not null && resolution.Sources.Contains(route.Source)
                ? $"source '{route.Source}' has colliding declarations with incompatible identity or stream-id types (PLAY0273) and its routes were left out"
                : route is not null && command.Produces.Any(production => !production.UsesCommandContext && production.Destination is null)
                    ? "an explicitly routed or unproven production's source and stream routing is not proven to be the command's, so its entire route was left out"
                    : null;
        if (reason is null)
        {
            return route;
        }

        resolution.Diagnostics.Information(ScreenplayDiagnosticCodes.UnreadableCommandRoute, $"Command '{command.Name}': {reason}", slice.Namespace);
        return null;
    }
}
