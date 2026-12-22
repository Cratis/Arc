// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The exception that is thrown when the same thread attempts to initialize Arc's MongoDB defaults again before the current call has returned.
/// </summary>
public class MongoDBDefaultsInitializationReentered()
    : Exception("Arc's MongoDB defaults cannot be initialized from a callback running inside MongoDB initialization.");
