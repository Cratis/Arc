// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_OneTimeInitialization.when_running;

public class and_the_callback_reenters_initialization : Specification
{
    OneTimeInitialization _initialization;
    Exception? _failure;

    void Establish() => _initialization = new();

    void Because() => _failure = Catch.Exception(() =>
        _initialization.Run(() => _initialization.Run(() => throw new InvalidOperationException("The nested callback must not run."))));

    [Fact] void should_refuse_reentry_before_running_the_nested_callback() => _failure.ShouldBeOfExactType<MongoDBDefaultsInitializationReentered>();
}
