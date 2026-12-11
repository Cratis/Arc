// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Marks a framework filter that must run after the availability and authorization filters but before every ordinary filter,
/// such as validation.
/// </summary>
internal interface IPreValidationCommandFilter : ICommandFilter;
