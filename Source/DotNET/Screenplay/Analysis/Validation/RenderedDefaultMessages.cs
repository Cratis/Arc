// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.Analysis.Validation;

/// <summary>
/// Recognizes default validation messages written by Stage's <c>SemanticValidationRendering.DefaultMessage</c>.
/// </summary>
/// <remarks>
/// Only checksum rules on concept validators are covered.
/// </remarks>
internal static class RenderedDefaultMessages
{
    /// <summary>
    /// Recovers the rule without a message when Stage wrote the default for its checksum algorithm.
    /// </summary>
    /// <param name="rule">The concept validation rule.</param>
    /// <returns>The rule with any recognized default message removed.</returns>
    internal static ValidationRuleModel Without(ValidationRuleModel rule) =>
        rule.Kind == ValidationRuleKind.Checksum &&
        rule.Value is string algorithm &&
        string.Equals(rule.Message, $"A value must end in the exact '{algorithm}' check digits.", StringComparison.Ordinal)
            ? rule with { Message = null }
            : rule;
}
