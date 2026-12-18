// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_OneTimeInitialization.when_running;

public class and_it_has_completed : Specification
{
    OneTimeInitialization _initialization;
    Exception _exception;
    int _attempts;

    void Establish() => _initialization = new();

    void Because()
    {
        _initialization.Run(() => _attempts++);
        _exception = Catch.Exception(() => _initialization.Run(() => _attempts++));
    }

    [Fact] void should_not_throw() => _exception.ShouldBeNull();
    [Fact] void should_run_once() => _attempts.ShouldEqual(1);
}
