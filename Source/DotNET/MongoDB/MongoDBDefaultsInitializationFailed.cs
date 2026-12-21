// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The exception that is thrown when Arc's MongoDB defaults are needed after an earlier attempt in the same process failed.
/// </summary>
/// <remarks>
/// MongoDB's serializer and convention registries are process-wide and cannot be rolled back, so a failed attempt is not
/// retried. Every later attempt fails with this exception instead of running without the defaults.
/// </remarks>
/// <param name="failure">The exception the first attempt failed with.</param>
public class MongoDBDefaultsInitializationFailed(Exception failure)
    : Exception("Arc's MongoDB defaults failed to initialize earlier in this process, so MongoDB would run without Arc's serializers and conventions. See the inner exception for the original failure.", failure);
