// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_OneTimeInitialization.when_running;

public class and_an_earlier_attempt_failed : Specification
{
    OneTimeInitialization _initialization;
    InvalidOperationException _failure;
    Exception _first;
    Exception _second;
    int _attempts;

    void Establish()
    {
        _initialization = new();
        _failure = new("serializer already cached");
    }

    void Because()
    {
        _first = Catch.Exception(() => _initialization.Run(Fail));
        _second = Catch.Exception(() => _initialization.Run(Fail));
    }

    [Fact] void should_throw_the_failure_the_first_time() => _first.ShouldEqual(_failure);
    [Fact] void should_refuse_later_attempts() => _second.ShouldBeOfExactType<MongoDBDefaultsInitializationFailed>();
    [Fact] void should_carry_the_first_failure() => _second.InnerException.ShouldEqual(_failure);
    [Fact] void should_not_retry_a_partly_applied_initialization() => _attempts.ShouldEqual(1);

    void Fail()
    {
        _attempts++;
        throw _failure;
    }
}
