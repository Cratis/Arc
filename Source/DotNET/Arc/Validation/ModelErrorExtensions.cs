// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Strings;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Cratis.Arc.Validation;

/// <summary>
/// Extension methods for <see cref="ModelError"/>.
/// </summary>
public static class ModelErrorExtensions
{
    /// <summary>
    /// Convert a <see cref="ModelError"/> to <see cref="ValidationResult"/> for a specific member.
    /// </summary>
    /// <param name="error"><see cref="ModelError"/> to convert.</param>
    /// <param name="member">Member the error is for.</param>
    /// <returns>A converted <see cref="ValidationResult"/>.</returns>
    public static ValidationResult ToValidationResult(this ModelError error, string member)
    {
        var members = member.StartsWith('$')
            ? JsonPathMembers.From(member)
            : [string.Join('.', member.Split('.').Select(_ => _.ToCamelCase()))];

        // A model error is the binder failing to read the value that was sent, not a rule rejecting the value that
        // was read - no rule was reached at all.
        return new ValidationResult(ValidationResultSeverity.Error, error.ErrorMessage, members, new object())
        {
            Reason = ValidationResultReason.MalformedRequest,
            ReasonDetail = "Arc.ModelBinding"
        };
    }
}
