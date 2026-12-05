// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentValidation;

namespace Cratis.Arc.Validation;
#pragma warning disable CS0618 // Type or member is obsolete - Transform() in FluentValidation is marked as obsolete, but we need to use it for now. We will remove this when we upgrade to a newer version of FluentValidation.

/// <summary>
/// Extensions for working with <see cref="IRuleBuilderOptions{T, TProperty}"/>.
/// </summary>
public static class RuleBuilderOptionsExtensions
{
    /// <summary>
    /// Specifies a condition for when the context is a command.
    /// </summary>
    /// <param name="rule">The current rule.</param>
    /// <param name="applyConditionTo">Whether the condition should be applied to the current rule or all rules in the chain. Default: All.</param>
    /// <typeparam name="T">Type of object being validated.</typeparam>
    /// <typeparam name="TProperty">Property type.</typeparam>
    /// <returns>An IRuleBuilder instance on which validators can be defined.</returns>
    public static IRuleBuilderOptions<T, TProperty> WhenCommand<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, ApplyConditionTo applyConditionTo = ApplyConditionTo.AllValidators) =>
        rule.When((x, ctx) => ctx.IsCommand(), applyConditionTo);

    /// <summary>
    /// Specifies a condition for when the context is a query.
    /// </summary>
    /// <param name="rule">The current rule.</param>
    /// <param name="applyConditionTo">Whether the condition should be applied to the current rule or all rules in the chain. Default: All.</param>
    /// <typeparam name="T">Type of object being validated.</typeparam>
    /// <typeparam name="TProperty">Property type.</typeparam>
    /// <returns>An IRuleBuilder instance on which validators can be defined.</returns>
    public static IRuleBuilderOptions<T, TProperty> WhenQuery<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, ApplyConditionTo applyConditionTo = ApplyConditionTo.AllValidators) =>
        rule.When((x, ctx) => ctx.IsQuery(), applyConditionTo);

    /// <summary>
    /// Sets the severity level for the validation rule.
    /// </summary>
    /// <param name="rule">The current rule.</param>
    /// <param name="severity">The <see cref="ValidationResultSeverity"/> to set.</param>
    /// <typeparam name="T">Type of object being validated.</typeparam>
    /// <typeparam name="TProperty">Property type.</typeparam>
    /// <returns>An IRuleBuilder instance on which validators can be defined.</returns>
    public static IRuleBuilderOptions<T, TProperty> WithSeverity<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, ValidationResultSeverity severity) =>
        rule.WithSeverity(severity switch
        {
            ValidationResultSeverity.Information => FluentValidation.Severity.Info,
            ValidationResultSeverity.Warning => FluentValidation.Severity.Warning,
            ValidationResultSeverity.Error => FluentValidation.Severity.Error,
            _ => FluentValidation.Severity.Error
        });

    /// <summary>
    /// Attaches a catalog message ID and public scalar arguments to an authored rule. Use FluentValidation's
    /// <c>WithMessage</c> for fallback prose. Pass caller state here instead of chaining <c>WithState</c>.
    /// </summary>
    /// <param name="rule">The current rule.</param>
    /// <param name="messageId">A nonblank, trimmed application catalog ID.</param>
    /// <param name="messageArguments">Optional public named scalars. Do not include rejected input or diagnostic detail.</param>
    /// <param name="state">Optional caller state associated with the validation result.</param>
    /// <typeparam name="T">Type of object being validated.</typeparam>
    /// <typeparam name="TProperty">Property type.</typeparam>
    /// <returns>The rule with the authored message descriptor.</returns>
    public static IRuleBuilderOptions<T, TProperty> WithArcMessage<T, TProperty>(
        this IRuleBuilderOptions<T, TProperty> rule,
        string messageId,
        IReadOnlyDictionary<string, object>? messageArguments = null,
        object? state = null)
    {
        var validId = MessageArgumentsJsonConverter.ValidMessageId(messageId);
        var arguments = validId is null || messageArguments is null ? null : MessageArgumentsJsonConverter.CopyScalars(messageArguments);
        var authoredMessage = new AuthoredMessage(validId, arguments, state);
        return rule.WithState(_ => authoredMessage);
    }

    /// <summary>
    /// Sets custom state for the validation rule.
    /// </summary>
    /// <param name="rule">The current rule.</param>
    /// <param name="state">The state object to associate with the validation result.</param>
    /// <typeparam name="T">Type of object being validated.</typeparam>
    /// <typeparam name="TProperty">Property type.</typeparam>
    /// <returns>An IRuleBuilder instance on which validators can be defined.</returns>
    public static IRuleBuilderOptions<T, TProperty> WithState<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, object state) =>
        rule.WithState(_ => state);

    /// <summary>
    /// Carries only the metadata explicitly opted into by an Arc rule author.
    /// </summary>
    /// <param name="MessageId">The authored message ID.</param>
    /// <param name="MessageArguments">The scalar snapshot.</param>
    /// <param name="State">The original caller state.</param>
    internal sealed record AuthoredMessage(string? MessageId, IReadOnlyDictionary<string, object>? MessageArguments, object? State);
}
