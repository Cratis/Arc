// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents the condition an append of a capture is guarded by.
/// </summary>
/// <param name="Kind">The <see cref="CaptureConditionKind"/>.</param>
/// <param name="Field">The captured field the condition reads; empty for <see cref="CaptureConditionKind.Added"/>.</param>
/// <param name="From">The value a <see cref="CaptureConditionKind.Transition"/> leaves.</param>
/// <param name="To">The value a <see cref="CaptureConditionKind.Transition"/> arrives at.</param>
public record CaptureWhenModel(CaptureConditionKind Kind, string Field, string? From = null, string? To = null);
