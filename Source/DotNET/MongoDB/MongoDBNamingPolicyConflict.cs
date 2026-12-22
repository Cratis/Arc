// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The exception that is thrown when a host requests a MongoDB naming policy that conflicts with the process-wide policy.
/// </summary>
/// <param name="configuredPolicyType">The type of the policy already configured.</param>
/// <param name="requestedPolicyType">The type of the policy requested by the new host.</param>
public class MongoDBNamingPolicyConflict(Type configuredPolicyType, Type requestedPolicyType)
    : Exception($"The requested MongoDB naming policy '{requestedPolicyType.FullName}' produces different names from the process-wide policy '{configuredPolicyType.FullName}'. Configure all hosts in the process to use the same MongoDB naming policy and settings.");
