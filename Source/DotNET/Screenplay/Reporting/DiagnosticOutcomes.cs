// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Classifies what each diagnostic code says happened to the source it is about.
/// </summary>
/// <remarks>
/// A code raised in several situations has the outcome that never overstates what the document represents.
/// </remarks>
internal static class DiagnosticOutcomes
{
    /// <summary>
    /// Gets the outcome of a diagnostic code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The outcome, or <see langword="null"/> when nothing the source states was lost.</returns>
    /// <exception cref="InvalidOperationException">The code has no classification.</exception>
    public static GenerationDiagnosticOutcome? For(string code) => code switch
    {
        ScreenplayDiagnosticCodes.AnalysisUnavailable or
        ScreenplayDiagnosticCodes.NamespaceWithoutStructure or
        ScreenplayDiagnosticCodes.NameReservedByGrammar or
        ScreenplayDiagnosticCodes.ProjectsWithoutASharedRoot or
        ScreenplayDiagnosticCodes.CanonicalGraphPlacement => null,

        ScreenplayDiagnosticCodes.AmbiguousCommandIdentifier or
        ScreenplayDiagnosticCodes.AmbiguousAnonymousPolicyRegistration => GenerationDiagnosticOutcome.Conflict,

        ScreenplayDiagnosticCodes.EventDeclaredOutsideCompilation or
        ScreenplayDiagnosticCodes.SourceDidNotCompile or
        ScreenplayDiagnosticCodes.PolicyRequirementsUnrecoverable or
        ScreenplayDiagnosticCodes.ScreenStructureNotInferred or
        ScreenplayDiagnosticCodes.EventStreamNotDeclared or
        ScreenplayDiagnosticCodes.ObserverEventStreamNotDeclared or
        ScreenplayDiagnosticCodes.UnprovenGeneratedConceptRule or
        ScreenplayDiagnosticCodes.AvailabilityDefinitionNotRecovered or
        ScreenplayDiagnosticCodes.UnknownSpecialCategory => GenerationDiagnosticOutcome.Unknown,

        ScreenplayDiagnosticCodes.EmptySlice or
        ScreenplayDiagnosticCodes.EnumWithoutValues or
        ScreenplayDiagnosticCodes.EmptyProjection or
        ScreenplayDiagnosticCodes.UnmappableProjectionExpression or
        ScreenplayDiagnosticCodes.UnmappableProjectionKey or
        ScreenplayDiagnosticCodes.UnmappableProjectionScope or
        ScreenplayDiagnosticCodes.UnmappableProjectionJoin or
        ScreenplayDiagnosticCodes.ReactorWithoutEvents or
        ScreenplayDiagnosticCodes.EmptyConcurrencyScope or
        ScreenplayDiagnosticCodes.ValidationRuleWithoutOperand or
        ScreenplayDiagnosticCodes.UnmappableCommandProduction or
        ScreenplayDiagnosticCodes.UnmappableEventSourceIdResult or
        ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart or
        ScreenplayDiagnosticCodes.UnmappableProjectionConstruct or
        ScreenplayDiagnosticCodes.UnmappableValidationRule or
        ScreenplayDiagnosticCodes.UnmappableConstraint or
        ScreenplayDiagnosticCodes.AggregateRootWithoutCounterpart or
        ScreenplayDiagnosticCodes.UnmappableQuery or
        ScreenplayDiagnosticCodes.ReducerWithoutCounterpart or
        ScreenplayDiagnosticCodes.AmbiguousQueryName or
        ScreenplayDiagnosticCodes.AmbiguousScreenFile or
        ScreenplayDiagnosticCodes.UnmappableAggregateStateCondition or
        ScreenplayDiagnosticCodes.UnmappableTypeReference or
        ScreenplayDiagnosticCodes.AmbiguousConceptName or
        ScreenplayDiagnosticCodes.UnnamedEnumerationValue or
        ScreenplayDiagnosticCodes.DocumentDidNotCompile or
        ScreenplayDiagnosticCodes.UndeclarableShape or
        ScreenplayDiagnosticCodes.CrossSliceQueryBinding or
        ScreenplayDiagnosticCodes.RepeatedDeclarationAcrossProjects or
        ScreenplayDiagnosticCodes.UnreadableSpecification or
        ScreenplayDiagnosticCodes.UnreadableSpecificationValue or
        ScreenplayDiagnosticCodes.ServingConcernWithoutCounterpart or
        ScreenplayDiagnosticCodes.ReadModelFeatureWithoutCounterpart or
        ScreenplayDiagnosticCodes.ScenarioWithoutCounterpart or
        ScreenplayDiagnosticCodes.EventSourceNotRepresentable or
        ScreenplayDiagnosticCodes.EventStreamIdConcurrencyNotRepresentable or
        ScreenplayDiagnosticCodes.ObserverEventSourceNotRepresentable or
        ScreenplayDiagnosticCodes.UnreadableCommandIdentifier or
        ScreenplayDiagnosticCodes.UnrepresentableProductionDestination or
        ScreenplayDiagnosticCodes.UnreadableCommandResponse or
        ScreenplayDiagnosticCodes.UnreadableCommandOperation or
        ScreenplayDiagnosticCodes.UnreadableCommandRoute or
        ScreenplayDiagnosticCodes.UnreadableCommandProvisioning or
        ScreenplayDiagnosticCodes.DocumentDidNotBind or
        ScreenplayDiagnosticCodes.UndeclarableReadModel or
        ScreenplayDiagnosticCodes.PartialSecretMarking or
        ScreenplayDiagnosticCodes.ProtectedIdentityAnnotation or
        ScreenplayDiagnosticCodes.SpecificationRouteNotRepresentable or
        ScreenplayDiagnosticCodes.EncryptionScopeNotRepresentable or
        ScreenplayDiagnosticCodes.MemberPiiNotRepresentable or
        ScreenplayDiagnosticCodes.ConceptPiiPromotion or
        ScreenplayDiagnosticCodes.UnrepresentableReactionIdentity or
        ScreenplayDiagnosticCodes.UnrepresentableReactionAppendRoute or
        ScreenplayDiagnosticCodes.ReactionMetadataVersionCap or
        ScreenplayDiagnosticCodes.FlagsCombinationsNotStatable or
        ScreenplayDiagnosticCodes.EnumMemberNumbersNotRepresentable or
        ScreenplayDiagnosticCodes.EnumAliasNotRepresentable or
        ScreenplayDiagnosticCodes.UnprovenReactionBatchConstraints or
        ScreenplayDiagnosticCodes.UnrepresentableReactionRefusalHandling or
        ScreenplayDiagnosticCodes.UnrepresentableReactionRedelivery or
        ScreenplayDiagnosticCodes.GenerationNotRecoverable or
        ScreenplayDiagnosticCodes.SpecificationCallerNotRepresentable or
        ScreenplayDiagnosticCodes.SpecificationCasesNotFolded or
        ScreenplayDiagnosticCodes.ScreenCompositionNotRepresentable or
        ScreenplayDiagnosticCodes.UnprotectableCommandRead or
        ScreenplayDiagnosticCodes.AvailabilityNotRepresentable or
        ScreenplayDiagnosticCodes.UnrecoverableGraph or
        ScreenplayDiagnosticCodes.GraphRequiresV38 or
        ScreenplayDiagnosticCodes.AnonymousAuthorizationNotRepresentable or
        ScreenplayDiagnosticCodes.LegacyPiiEncryption or
        ScreenplayDiagnosticCodes.InvalidGraphProjectionDeclaration => GenerationDiagnosticOutcome.Unsupported,

        _ => throw new InvalidOperationException($"The diagnostic code '{code}' is not classified for the generation report")
    };
}
