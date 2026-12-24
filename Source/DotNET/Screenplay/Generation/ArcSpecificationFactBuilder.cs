// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

using static Cratis.Arc.Screenplay.Generation.ArcSpecificationFacts;

namespace Cratis.Arc.Screenplay.Generation;

/// <summary>
/// Converts one exact legacy Arc specification model into an atomic neutral fact contribution.
/// </summary>
/// <param name="context">The analyzed application projects.</param>
/// <param name="scenarioProject">The project declaring the scenario.</param>
/// <param name="adapter">The adapter identity.</param>
/// <param name="options">The host placement options.</param>
/// <param name="sourceStructures">The fixed source-structure snapshot.</param>
/// <param name="identityFacts">The identity evidence reader shared by the analyzed scenarios.</param>
/// <param name="diagnostics">The diagnostics to append.</param>
internal sealed class ArcSpecificationFactBuilder(
    DotNetAnalysisContext context,
    DotNetProjectCompilation scenarioProject,
    AdapterIdentity adapter,
    DotNetAdapterOptions options,
    DotNetSourceStructureSnapshot sourceStructures,
    ArcSpecificationIdentityFacts identityFacts,
    List<GenerationDiagnostic> diagnostics)
{
    readonly List<GenerationFact> _facts = [];
    readonly Dictionary<ArtifactKey, INamedTypeSymbol> _artifactTypes = [];
    readonly ArcSpecificationEvidence _sourceEvidence = new(context, scenarioProject, adapter, diagnostics);

    ArcSpecificationArtifactFacts ArtifactFacts => new(context, scenarioProject, adapter, sourceStructures, _facts);

    /// <summary>
    /// Adds one scenario only when every required step, value, artifact, and source location is exact.
    /// </summary>
    /// <param name="specification">The recovered legacy specification.</param>
    /// <param name="evidence">The exact source evidence.</param>
    /// <param name="target">The exact command or read-model target.</param>
    /// <returns>The complete candidate, or <see langword="null"/> when the scenario cannot be proven exactly.</returns>
    public ArcSpecificationFactCandidate? Build(
        SpecificationModel specification,
        SpecificationScenarioEvidence evidence,
        INamedTypeSymbol target)
    {
        if (evidence.Blockers.Count > 0)
        {
            _sourceEvidence.Block(specification, evidence, "the existing Arc analyzer cannot prove every authored step and value exactly");
            return null;
        }

        if (specification.Returns is not null && !specification.Then.Any() && !specification.Errors.Any())
        {
            _sourceEvidence.Block(specification, evidence, "its only outcome is a command response, which has no generation fact");
            return null;
        }

        if (evidence.HasUnresolvedCommandSources)
        {
            _sourceEvidence.Block(specification, evidence, "it states an event source that is neither the command's own nor readable as a value");
            return null;
        }

        if (evidence.GenerationConfiguration is { } configuration)
        {
            _sourceEvidence.Block(specification, evidence, configuration, "it pins or allows generated values, which generation facts cannot carry");
            return null;
        }

        var targetsStateView = SpecificationMembers.ReadModelOf(SpecificationMembers.StepsOf(evidence.SourceType)) is not null;
        var targetKind = targetsStateView ? ArtifactKind.ReadModel : ArtifactKind.Command;
        var sliceKind = targetsStateView ? GenerationSliceKind.StateView : GenerationSliceKind.StateChange;
        var scenarioSubject = scenarioProject.SubjectForType(evidence.SourceType);
        if (!HasDistinctPropertyNames(specification, evidence, target))
        {
            return null;
        }

        var targetKey = ArtifactFacts.Artifact(target, targetKind, evidence.Source);
        if (targetKey is null)
        {
            _sourceEvidence.Block(specification, evidence, "the target artifact has no unique analyzed source identity");
            return null;
        }

        var stepFacts = new List<SpecificationStepFact>();
        var valueFacts = new List<SpecificationValueFact>();
        var stepIndex = 0;
        foreach (var state in specification.Given)
        {
            if (!TryAddState(specification, evidence, scenarioSubject, state, SpecificationStepPhase.Given, stepIndex++, stepFacts, valueFacts))
            {
                return null;
            }
        }

        if (!targetsStateView &&
            (specification.When is null ||
             !TryAddState(specification, evidence, scenarioSubject, specification.When, SpecificationStepPhase.When, stepIndex++, stepFacts, valueFacts)))
        {
            return null;
        }

        foreach (var state in specification.Then)
        {
            if (!TryAddState(specification, evidence, scenarioSubject, state, SpecificationStepPhase.Then, stepIndex++, stepFacts, valueFacts))
            {
                return null;
            }
        }

        foreach (var (error, index) in specification.Errors.Select((error, index) => (error, index)))
        {
            var key = StepKey(scenarioSubject, stepIndex++);
            stepFacts.Add(new()
            {
                Id = FactId("step", scenarioSubject, key.Index.ToString(CultureInfo.InvariantCulture)),
                Subject = StepSubject(scenarioSubject, key.Index),
                Evidence = _sourceEvidence.For(evidence.Errors[index], "The assertion states an exact rejected outcome"),
                Definition = new SpecificationStepDefinition
                {
                    Key = key,
                    Phase = SpecificationStepPhase.Then,
                    Kind = SpecificationStepKind.Error,
                    ErrorMessage = string.IsNullOrEmpty(error) ? null : error
                }
            });
        }

        var scenario = new SpecificationScenarioFact
        {
            Id = FactId("scenario", scenarioSubject),
            Subject = scenarioSubject,
            Evidence = _sourceEvidence.For(evidence.Source, "The authored type is an exact Arc specification scenario"),
            Definition = new SpecificationScenarioDefinition
            {
                Key = new() { Scenario = scenarioSubject },
                Name = specification.Name,
                TargetArtifact = targetKey,
                Steps = [.. stepFacts.Select(step => step.Definition.Key)]
            }
        };
        _facts.Add(scenario);
        _facts.AddRange(stepFacts);
        _facts.AddRange(valueFacts);

        var artifactPlacements = new Dictionary<ArtifactKey, GenerationSliceKind>
        {
            [targetKey] = sliceKind
        };
        var eventsToPlace = targetsStateView
            ? stepFacts.Where(_ => _.Definition.Phase == SpecificationStepPhase.Given && _.Definition.Kind == SpecificationStepKind.Event)
            : stepFacts.Where(_ => _.Definition.Phase == SpecificationStepPhase.Then && _.Definition.Kind == SpecificationStepKind.Event);
        foreach (var artifact in eventsToPlace.Select(_ => _.Definition.Artifact).OfType<ArtifactKey>())
        {
            if (targetsStateView &&
                (!_artifactTypes.TryGetValue(artifact, out var eventType) ||
                 !ArcSpecificationEventPlacement.IsStateChangeEvent(context, eventType)))
            {
                _sourceEvidence.Block(specification, evidence, $"event '{artifact.Subject.Value}' has no exact command production proving its StateChange placement");
                return null;
            }

            artifactPlacements[artifact] = GenerationSliceKind.StateChange;
        }

        var placementRequests = new List<DotNetSourcePlacementRequest>();
        foreach (var (artifact, artifactSliceKind) in artifactPlacements
                     .OrderBy(_ => _.Key.Subject.Value, StringComparer.Ordinal)
                     .ThenBy(_ => _.Key.Kind))
        {
            var placement = ArtifactFacts.PlacementRequest(artifact, artifactSliceKind, options.SourceStructurePolicy);
            if (placement is null)
            {
                if (sourceStructures.Diagnostics.Count == 0)
                {
                    _sourceEvidence.Block(specification, evidence, $"artifact '{artifact.Subject.Value}' has no exact shared source structure");
                }

                return null;
            }

            placementRequests.Add(placement);
        }

        if (targetsStateView)
        {
            return new(placementRequests, _facts) { SourcedGivenEvents = SourcedEvents(stepFacts), SourceEvidence = _sourceEvidence };
        }

        AddIdentityFacts(target, targetKey, stepFacts);
        return new(placementRequests, _facts);
    }

    void AddIdentityFacts(INamedTypeSymbol target, ArtifactKey targetKey, List<SpecificationStepFact> steps)
    {
        if (steps.Exists(step => step.Definition.EventSource is not null))
        {
            _facts.AddRange(identityFacts.Read(target, targetKey, SourcedEvents(steps), _sourceEvidence));
        }
    }

    IReadOnlyList<(ArtifactKey Key, INamedTypeSymbol Type)> SourcedEvents(IEnumerable<SpecificationStepFact> steps) =>
    [
        .. steps
            .Where(step => step.Definition is { Kind: SpecificationStepKind.Event, EventSource: not null })
            .Select(step => step.Definition.Artifact!)
            .Distinct()
            .Select(key => (key, _artifactTypes[key]))
    ];

    bool TryAddState(
        SpecificationModel specification,
        SpecificationScenarioEvidence evidence,
        SubjectId scenario,
        SpecificationStateModel state,
        SpecificationStepPhase phase,
        int index,
        List<SpecificationStepFact> steps,
        List<SpecificationValueFact> values)
    {
        if (!evidence.States.TryGetValue(state, out var stateEvidence) || stateEvidence.Artifact is not INamedTypeSymbol artifact)
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} has no exact source artifact evidence");
            return false;
        }

        if (!HasDistinctPropertyNames(specification, evidence, artifact))
        {
            return false;
        }

        var kind = Kind(state.Kind);
        var artifactKey = ArtifactFacts.Artifact(artifact, ArtifactKindFor(kind), stateEvidence.Source);
        if (kind == SpecificationStepKind.Unknown || artifactKey is null)
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} has an unsupported or ambiguous artifact");
            return false;
        }

        if (_artifactTypes.TryGetValue(artifactKey, out var existingArtifact) &&
            !DeclaredTypeIdentity.IsSame(existingArtifact, artifact))
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} resolves one artifact identity to several source types");
            return false;
        }

        _artifactTypes[artifactKey] = artifact;
        if (kind != SpecificationStepKind.ReadModel && !HasEveryRequiredConstructionValue(artifact, state.Values.Count()))
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} omits a required computed or unreadable construction value");
            return false;
        }

        if (!TryReadIdentity(specification, evidence, state, stateEvidence, kind, index, out var eventSource))
        {
            return false;
        }

        var key = StepKey(scenario, index);
        var valueKeys = new List<SpecificationValueKey>();
        foreach (var value in state.Values)
        {
            if (!ArcSpecificationValueFacts.TryAdd(
                    context,
                    _sourceEvidence.For,
                    evidence.Values,
                    key,
                    artifact,
                    value,
                    values,
                    out var valueKey,
                    out var reason))
            {
                _sourceEvidence.Block(specification, evidence, reason!);
                return false;
            }

            valueKeys.Add(valueKey!);
        }

        steps.Add(new()
        {
            Id = FactId("step", scenario, index.ToString(CultureInfo.InvariantCulture)),
            Subject = StepSubject(scenario, index),
            Evidence = _sourceEvidence.For(stateEvidence.Source, "The exact allowlisted scenario API establishes this step"),
            Definition = new SpecificationStepDefinition
            {
                Key = key,
                Phase = phase,
                Kind = kind,
                Artifact = artifactKey,
                Values = valueKeys,
                EventSource = eventSource
            }
        });
        return true;
    }

    bool HasDistinctPropertyNames(SpecificationModel specification, SpecificationScenarioEvidence evidence, INamedTypeSymbol artifact)
    {
        if (NamesAreUnique(artifact.DeclaredProperties().Select(property => property.Name)))
        {
            return true;
        }

        _sourceEvidence.Block(specification, evidence, $"two properties of '{artifact.Name}' normalize to the same semantic property name");
        return false;
    }

    bool TryReadIdentity(
        SpecificationModel specification,
        SpecificationScenarioEvidence evidence,
        SpecificationStateModel state,
        SpecificationStateEvidence stateEvidence,
        SpecificationStepKind kind,
        int index,
        out SpecificationEventSource? eventSource)
    {
        eventSource = null;

        if (stateEvidence.LostIdentity is { } lostIdentity)
        {
            _sourceEvidence.Block(specification, evidence, stateEvidence.Source, $"step {index} {lostIdentity}");
            return false;
        }

        // An unrouted occurrence names no stream, so there is no stream identity to lose.
        if (state.Route is not null && state.Route != SpecificationEventRouteModel.NoStream)
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} states a stream route, which Cratis Screenplay Generation cannot carry yet");
            return false;
        }

        if ((state.For ?? stateEvidence.EventSource) is { } stated && !TryEventSource(kind, stated, out eventSource))
        {
            _sourceEvidence.Block(specification, evidence, $"step {index} states an event source that Cratis Screenplay Generation cannot represent exactly");
            return false;
        }

        return true;
    }
}
