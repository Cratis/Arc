// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads what a specification says followed from the command it issued.
/// </summary>
/// <param name="models">The <see cref="SemanticModels"/> every body is read through.</param>
/// <param name="diagnostics">The <see cref="ScreenplayDiagnostics"/> anything unreadable is reported to.</param>
/// <remarks>
/// Each assertion is one sentence about the outcome, and several of them routinely say the same sentence about a
/// different part of the same event - once for each value it carries. Screenplay says an event followed once, so a
/// sentence already said is passed over rather than repeated.
/// <para>
/// An assertion inherited from a base context is written wherever that context is, which need not be the project the
/// scenario is - so which model reads a body is asked rather than assumed.
/// </para>
/// </remarks>
public class SpecificationOutcomeReader(SemanticModels models, ScreenplayDiagnostics diagnostics)
{
    /// <summary>
    /// Reads what a specification says followed.
    /// </summary>
    /// <param name="type">The type declaring the specification.</param>
    /// <param name="draft">The scenario collected so far.</param>
    /// <param name="name">The name of the specification.</param>
    /// <param name="location">Where the specification lives, for use in diagnostics.</param>
    /// <remarks>
    /// A command that was rejected appended nothing, so an assertion that the log holds an event the scenario started
    /// with is about what had already happened and not about what followed. Whether the command was rejected is
    /// said by an assertion that may be written anywhere among them, so it is asked before any of them is read.
    /// </remarks>
    public void Read(INamedTypeSymbol type, SpecificationDraft draft, string name, string location)
    {
        var bodies = SpecificationMembers.AssertionsIn(type)
            .SelectMany(HandlerBodies.Of)
            .Select(body => (Body: body, Model: models.For(body.SyntaxTree)))
            .Where(_ => _.Model is not null)
            .ToList();

        if (new SpecificationDenialReader(models, diagnostics).Read(
                bodies.Select(item => (item.Body, item.Model!)), type, ActionOf(draft), draft))
        {
            return;
        }

        var rejected = bodies.Exists(_ => Rejects(_.Body, _.Model!));
        draft.AssertsResponse = bodies.Exists(item => AssertsResponse(item.Body, item.Model!));
        draft.Returns = draft.AssertsResponse && !rejected && ActionOf(draft) is { } action
            ? new SpecificationReturnValues(new MappingSourceReader(diagnostics), models).Read(bodies.Select(item => (item.Body, item.Model!)), type, action)
            : null;

        foreach (var (body, semanticModel) in bodies)
        {
            ReadBody(body, new(semanticModel!, draft, name, location), rejected);
        }
    }

    /// <summary>
    /// Determines whether an expectation restates the append action rather than a fact following it.
    /// </summary>
    /// <param name="state">The expected fact.</param>
    /// <param name="action">The scenario action.</param>
    /// <returns>Whether the expectation names the appended event type.</returns>
    internal static bool RestatesAppend(SpecificationStateModel state, SpecificationStateModel? action) =>
        action is { Kind: SpecificationStateKind.Event } && state.Kind == SpecificationStateKind.Event &&
        string.Equals(state.Name, action.Name, StringComparison.Ordinal);

    /// <summary>
    /// Gets the invocation issuing the scenario's command.
    /// </summary>
    /// <param name="draft">The scenario collected so far.</param>
    /// <returns>The invocation, or <see langword="null"/> when the scenario issued no command.</returns>
    static InvocationExpressionSyntax? ActionOf(SpecificationDraft draft) =>
        draft.When is { Kind: SpecificationStateKind.Command } when &&
        draft.GetStateEvidence().TryGetValue(when, out var evidence) && evidence.Source.SourceTree is { } tree
            ? tree.GetRoot().FindNode(evidence.Source.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<InvocationExpressionSyntax>()
            : null;

    /// <summary>
    /// Determines whether an event is one the scenario started with.
    /// </summary>
    /// <param name="appended">The type the assertion names.</param>
    /// <param name="draft">The scenario collected so far.</param>
    /// <returns>True when the scenario states an event of that type as already happened.</returns>
    static bool StartedWith(ITypeSymbol appended, SpecificationDraft draft) =>
        draft.Given.Any(_ => _.Kind == SpecificationStateKind.Event && string.Equals(_.Name, appended.Name, StringComparison.Ordinal));

    /// <summary>
    /// Determines whether a body asserts what the command's response holds.
    /// </summary>
    /// <param name="body">The body of the assertion.</param>
    /// <param name="semanticModel">The semantic model of the tree the body lives in.</param>
    /// <returns>True when the body reads the response.</returns>
    static bool AssertsResponse(SyntaxNode body, SemanticModel semanticModel) =>
        body.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>().Any(member => SpecificationReturnValues.ReadsResponse(member, semanticModel));

    /// <summary>
    /// Determines whether a body asserts that the command was rejected.
    /// </summary>
    /// <param name="body">The body of the assertion.</param>
    /// <param name="semanticModel">The semantic model of the tree the body lives in.</param>
    /// <returns>True when the body holds a rejection.</returns>
    static bool Rejects(SyntaxNode body, SemanticModel semanticModel) =>
        body.DescendantNodesAndSelf()
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation =>
                semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method &&
                SpecificationAssertions.IsRejection(invocation, method, semanticModel));

    /// <summary>
    /// Decides whether an assertion is read, passed over, or makes the scenario unreadable.
    /// </summary>
    /// <param name="assertion">The assertion.</param>
    /// <param name="body">The body of the assertion.</param>
    /// <param name="draft">The scenario collected so far.</param>
    /// <param name="rejected">Whether an assertion of the specification says the command was rejected.</param>
    /// <returns>What reading the assertion decided.</returns>
    static StepAdmission Admit(OutcomeAssertion assertion, SyntaxNode body, SpecificationDraft draft, bool rejected)
    {
        var (invocation, method, appended, rejection) = assertion;
        if (SpecificationAssertions.IsUnsupportedFailure(invocation, method))
        {
            return UnsupportedFailure(method, draft, rejected);
        }

        if (appended is null && SpecificationAssertions.HasAppendedEventAssertionName(method))
        {
            draft.CannotRead("an appended-event assertion does not match an exact allowlisted testing API signature");
            return StepAdmission.Stop;
        }

        if (appended is null && !rejection)
        {
            return StepAdmission.Skip;
        }

        if (StepsTaken.Always(invocation, body))
        {
            return StepAdmission.Read;
        }

        draft.CannotRead("what it expects to follow is only expected under a condition, and a scenario says what followed");
        return StepAdmission.Stop;
    }

    static string? EventFailure(ITypeSymbol appended, SpecificationDraft draft)
    {
        if (!EventReader.IsEvent(appended))
        {
            return $"it expects '{appended.Name}' to follow, which is not declared as an event";
        }

        return draft.Then.Any(_ => string.Equals(_.Name, appended.Name, StringComparison.Ordinal))
            ? $"it expects '{appended.Name}' more than once, and repeated event expectations are ambiguous"
            : null;
    }

    static StepAdmission UnsupportedFailure(IMethodSymbol method, SpecificationDraft draft, bool rejected)
    {
        // A separate validation assertion proves the category; the generic failure adds no reason.
        if (rejected && !string.Equals(method.Name, "ShouldHaveExceptions", StringComparison.Ordinal))
        {
            return StepAdmission.Skip;
        }

        draft.CannotRead($"'{method.Name}' does not assert a validation or constraint rejection, and its failure outcome cannot be stated faithfully");
        return StepAdmission.Stop;
    }

    /// <summary>
    /// Adds an event a specification says followed, or records that it cannot be read.
    /// </summary>
    /// <param name="appended">The type the assertion names.</param>
    /// <param name="assertion">The bound assertion.</param>
    /// <param name="scope">What the assertion is read against.</param>
    void AddEvent(ITypeSymbol appended, OutcomeAssertion assertion, SpecificationStepScope scope)
    {
        var (invocation, method, _, _) = assertion;
        var semanticModel = scope.SemanticModel;
        var draft = scope.Draft;
        if (draft.RenderedCommand?.IsRedundant(invocation) == true)
        {
            return;
        }

        if (EventFailure(appended, draft) is { } failure)
        {
            draft.CannotRead(failure);
            return;
        }

        if (ReadEventValues(appended, assertion, scope) is not { } values)
        {
            return;
        }

        var state = new SpecificationStateModel(appended.Name, SpecificationStateKind.Event, values)
        {
            For = draft.When is not null
                ? draft.EventSources.Read(invocation, method, semanticModel, draft, requireLiteral: draft.RenderedCommand is not null)
                : null
        };
        if (!SpecificationEventCompleteness.StatesEveryValue(state, appended, draft))
        {
            return;
        }

        draft.AddThen(state, appended, invocation.GetLocation());
    }

    IReadOnlyList<PropertyMappingModel>? ReadEventValues(ITypeSymbol appended, OutcomeAssertion assertion, SpecificationStepScope scope)
    {
        var draft = scope.Draft;
        if (draft.RenderedCommand?.Numeric is { } numeric)
        {
            foreach (var (value, location) in numeric.Properties)
            {
                draft.AddValue(value, location);
            }

            return [.. numeric.Properties.Select(property => property.Value)];
        }

        if (!SpecificationEventPredicateValues.TryRead(
                assertion.Invocation,
                assertion.Method,
                appended,
                scope.SemanticModel,
                draft,
                out var values,
                out var reason,
                models))
        {
            draft.CannotRead(reason!);
            return null;
        }

        return values;
    }

    /// <summary>
    /// Reads what one assertion says followed.
    /// </summary>
    /// <param name="body">The body of the assertion.</param>
    /// <param name="scope">What the assertion is read against.</param>
    /// <param name="rejected">Whether an assertion of the specification says the command was rejected.</param>
    void ReadBody(SyntaxNode body, SpecificationStepScope scope, bool rejected)
    {
        foreach (var invocation in body.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            if (scope.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
            {
                continue;
            }

            var appended = SpecificationAssertions.AppendedEventOf(method);
            var rejection = SpecificationAssertions.IsRejection(invocation, method, scope.SemanticModel);
            var assertion = new OutcomeAssertion(invocation, method, appended, rejection);
            var admission = Admit(assertion, body, scope.Draft, rejected);
            if (admission == StepAdmission.Stop)
            {
                return;
            }

            if (admission == StepAdmission.Read)
            {
                Record(assertion, scope, rejected);
            }
        }
    }

    void Record(OutcomeAssertion assertion, SpecificationStepScope scope, bool rejected)
    {
        var (invocation, method, appended, _) = assertion;
        if (appended is null)
        {
            AddError(invocation, method, scope);
        }
        else if (!rejected || !StartedWith(appended, scope.Draft))
        {
            AddEvent(appended, assertion, scope);
        }
    }

    /// <summary>
    /// Adds a rejection a specification says followed, named by the reason the source gives for it.
    /// </summary>
    /// <param name="invocation">The assertion to read.</param>
    /// <param name="method">The method being called.</param>
    /// <param name="scope">What the assertion is read against.</param>
    void AddError(InvocationExpressionSyntax invocation, IMethodSymbol method, SpecificationStepScope scope)
    {
        var draft = scope.Draft;
        var reason = SpecificationAssertions.IsNamedRejection(method)
            ? ReasonOf(invocation, scope)
            : string.Empty;

        if (!draft.Errors.Contains(reason, StringComparer.Ordinal))
        {
            draft.AddError(reason, invocation.GetLocation());
        }
    }

    /// <summary>
    /// Gets the reason an assertion names for a rejection.
    /// </summary>
    /// <param name="invocation">The assertion to read.</param>
    /// <param name="scope">What the assertion is read against.</param>
    /// <returns>The reason, empty when the source names one this cannot read.</returns>
    string ReasonOf(InvocationExpressionSyntax invocation, SpecificationStepScope scope)
    {
        var named = invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        if (named is not null && scope.SemanticModel.GetConstantValue(named) is { HasValue: true, Value: { } value })
        {
            return value.ToString() ?? string.Empty;
        }

        diagnostics.Information(
            ScreenplayDiagnosticCodes.UnreadableSpecificationValue,
            $"The reason '{scope.Name}' gives for a rejection is code rather than a constant, so the rejection is stated without one",
            scope.Location);

        return string.Empty;
    }
}
