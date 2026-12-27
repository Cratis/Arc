// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The exception that is thrown when a host's MongoDB naming policy gives different names from the one the process already uses.
/// </summary>
/// <param name="boundPolicyType">The type of the naming policy the process uses.</param>
/// <param name="requestedPolicyType">The type of the naming policy the refused host asked for.</param>
/// <param name="differences">Examples of names the two policies give differently.</param>
public class MongoDBNamingPolicyConflict(Type boundPolicyType, Type requestedPolicyType, IEnumerable<string> differences)
    : Exception($"MongoDB naming policy '{requestedPolicyType.FullName}' gives different names from '{boundPolicyType.FullName}', which this process already uses. Examples: {string.Join("; ", differences)}. Set the same naming policy, with the same settings, on every host in the process.");
