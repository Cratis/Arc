// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.for_OperationContextScope;

public class when_beginning_at_a_default_receipt : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => OperationContextScope.BeginReceivedAt(default));

    [Fact] void should_reject_the_instant() => _error.ShouldBeOfExactType<ArgumentOutOfRangeException>();
}
