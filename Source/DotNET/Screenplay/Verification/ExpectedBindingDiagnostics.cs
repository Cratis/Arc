// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Screenplay;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Arc.Screenplay.Verification;

/// <summary>
/// Identifies the executable admission limits deliberately retained in generated authoring documents.
/// </summary>
/// <remarks>
/// Screenplay 4.146.0 reports malformed bindings under PLAY0268 too. Its compiler contract lists codes, titles and
/// severities, not structured reasons, so these exact message shapes follow SemanticModelBinder.Commands, ReadModels,
/// Concepts, and CommandProductions at that version. Screenplay 4.256 reports the command handler attachment refusal
/// under PLAY0800 (DescribedCommandAdmission.AttachmentRefusalMessage). Arc never writes `produces` beside a handler
/// (CommandSyntaxBuilder.ToHandler, CommandAuthoringSyntaxBuilder), so only the unextended text can be an admission limit;
/// the extended texts mean malformed output and fail closed. A changed or unknown message, or a code that is no longer an
/// active error in the loaded compiler's contract, fails closed as SP0056 rather than silently acquiring an exemption.
/// </remarks>
public static class ExpectedBindingDiagnostics
{
    const string AdmissionLimitCode = "PLAY0268";
    const string AttachmentRefusalCode = "PLAY0800";
    const string LegacyConsistencyCode = "PLAY0271";

    static readonly FrozenSet<string> _activeErrorCodes = ActiveErrorCodes(CompilerContractCatalog.Diagnostics);

    /// <summary>
    /// Gets the codes with known admission or legacy-consistency message shapes.
    /// </summary>
    internal static IReadOnlyList<string> AcceptedCodes { get; } = [AdmissionLimitCode, AttachmentRefusalCode, LegacyConsistencyCode];

    /// <summary>
    /// Determines whether a binding diagnostic describes a known admission limit rather than malformed output.
    /// </summary>
    /// <param name="diagnostic">The diagnostic from the language's semantic binder.</param>
    /// <param name="authoringOnlyConstructs">Whether additional authoring-only constructs were requested.</param>
    /// <returns>True only for the documented admission and preserved legacy-consistency messages.</returns>
    public static bool IsExpected(Diagnostic diagnostic, bool authoringOnlyConstructs) => IsExpected(diagnostic, authoringOnlyConstructs, _activeErrorCodes);

    /// <summary>
    /// Determines whether a known message remains expected under the supplied compiler contract.
    /// </summary>
    /// <param name="diagnostic">The diagnostic from the language's semantic binder.</param>
    /// <param name="authoringOnlyConstructs">Whether additional authoring-only constructs were requested.</param>
    /// <param name="catalog">The diagnostic facts from the compiler contract.</param>
    /// <returns>True only for a known message whose code is an active error in the contract.</returns>
    internal static bool IsExpected(Diagnostic diagnostic, bool authoringOnlyConstructs, IEnumerable<CompilerContractCatalog.DiagnosticFact> catalog) =>
        IsExpected(diagnostic, authoringOnlyConstructs, ActiveErrorCodes(catalog));

    /// <summary>Classifies a generated diagnostic with the original analysis context.</summary>
    /// <param name="diagnostic">The binder diagnostic.</param>
    /// <param name="authoringOnlyConstructs">Whether authoring constructs were requested.</param>
    /// <param name="verification">The verification carrying emission metadata.</param>
    /// <returns>True for existing limits or a proven advisory legacy read refusal.</returns>
    internal static bool IsExpected(Diagnostic diagnostic, bool authoringOnlyConstructs, ScreenplayVerification verification) =>
        IsExpected(diagnostic, authoringOnlyConstructs) ||
        (authoringOnlyConstructs && diagnostic.Code == AdmissionLimitCode && _activeErrorCodes.Contains(diagnostic.Code) &&
            IsAdvisoryReadRefusal(diagnostic, verification));

    static bool IsAdvisoryReadRefusal(Diagnostic diagnostic, ScreenplayVerification verification)
    {
        const string ConditionKind = "Condition operand";
        var operand = Reason(diagnostic.Message, ConditionKind) == " must be a declared command property in require; read-model paths require the 'command reads protected' preamble (#129)."
            ? diagnostic.Message[(ConditionKind.Length + 2)..diagnostic.Message.IndexOf('\'', ConditionKind.Length + 2)] : null;
        var mapping = Reason(diagnostic.Message, "The produced event mapping expression") == " is not admitted by ESM v1. Read-model paths require the 'command reads protected' preamble (#129).";
        return (operand is not null || mapping) && verification.CommandReads?.IsAdvisory(verification, diagnostic, operand) == true;
    }

    static FrozenSet<string> ActiveErrorCodes(IEnumerable<CompilerContractCatalog.DiagnosticFact> catalog) => catalog
        .Where(fact => !fact.Retired && !fact.Reserved && fact.Severities.Contains(DiagnosticSeverity.Error))
        .Select(fact => fact.Code)
        .ToFrozenSet(StringComparer.Ordinal);

    static bool IsExpected(Diagnostic diagnostic, bool authoringOnlyConstructs, FrozenSet<string> activeErrorCodes) =>
        activeErrorCodes.Contains(diagnostic.Code) && HasKnownMessageShape(diagnostic, authoringOnlyConstructs);

    static bool HasKnownMessageShape(Diagnostic diagnostic, bool authoringOnlyConstructs) => diagnostic.Code switch
    {
        LegacyConsistencyCode => IsLegacyConsistencyMessage(diagnostic.Message, authoringOnlyConstructs),
        AttachmentRefusalCode => Reason(diagnostic.Message, "Command") == " handler requires a constrained implementation attachment.",
        AdmissionLimitCode => IsAdmissionLimitMessage(diagnostic.Message, authoringOnlyConstructs),
        _ => false
    };

    static bool IsLegacyConsistencyMessage(string message, bool authoringOnlyConstructs)
    {
        var command = Reason(message, "Command");

        // The wording after the word is the compiler's to change; the legacy reads report shares this code.
        return command?.StartsWith(" concurrency ", StringComparison.Ordinal) == true ||
            (authoringOnlyConstructs && command is not null && Reason(command, " reads") == " with legacy semantics that cannot imply decision consistency.");
    }

    static bool IsAdmissionLimitMessage(string message, bool authoringOnlyConstructs) =>
        (authoringOnlyConstructs && IsAuthoringOnlyAdmissionLimit(message)) || IsAlwaysExpectedAdmissionLimit(message);

    static bool IsAuthoringOnlyAdmissionLimit(string message) =>
        message == "Operations and systems are not admitted by any supported executable model (ESM) version yet (#301)." ||
        message == "Operations are not admitted by any supported executable model (ESM) version yet (#301); a system executes only when the model declares an ability on it (#1250)." ||
        message == "Ability invocations from operations, approvals that answer through an ability (via) and $trigger values are not admitted by any supported executable model (ESM) version yet (#1252)." ||
        message == "Ability invocations from operations, approvals that answer through an ability (via) and $trigger values are not admitted by any supported executable model (ESM) version yet (#1507)." ||
        Reason(Reason(message, "Stream id mapping") ?? string.Empty, " on command") == " reads a property path; only direct command inputs are admitted by event routes.";

    static bool IsAlwaysExpectedAdmissionLimit(string message) =>
        Reason(message, "Read model") == " must have one unambiguous keyed query or one conventional '*Id' property to identify instances in the admitted ESM query shapes." ||
        Reason(message, "Concept") == " compliance attributes require portable data-subject semantics." ||
        IsKnownQueryReason(Reason(message, "Query"));

    static bool IsKnownQueryReason(string? query) =>
        query == " uses filtering, scope, or implementation behavior outside the admitted ESM query shapes." ||
        query == " uses a performer, which is not admitted into the executable model." ||
        query == " uses 'scoped to', which is not admitted into the executable model." ||
        query == " must use caller-supplied 'by' arguments in the admitted ESM query shapes." ||
        query == " without a 'by' argument must return a read-model collection in the admitted ESM query shapes." ||
        query == " must return an optional read model or a read-model collection in the admitted ESM query shapes.";

    /// <summary>
    /// Gets the exact reason following a quoted declaration name, excluding all other message forms.
    /// </summary>
    /// <param name="message">The binder message.</param>
    /// <param name="kind">The declaration kind preceding the name.</param>
    /// <returns>The reason, or null when the message does not name that kind of declaration.</returns>
    static string? Reason(string message, string kind)
    {
        var prefix = $"{kind} '";
        if (!message.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var end = message.IndexOf('\'', prefix.Length);

        return end > prefix.Length ? message[(end + 1)..] : null;
    }
}
