// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Marks a read-model key provider that deliberately supplies keys for unauthenticated or System callers.
/// </summary>
/// <remarks>
/// A marked provider is invoked for every caller, whatever <see cref="CommandOptions.RefuseUnidentifiedKeyProviderCallers"/> is.
/// </remarks>
public interface IAcceptsAnyCaller : IReadModelKeyProvider;
