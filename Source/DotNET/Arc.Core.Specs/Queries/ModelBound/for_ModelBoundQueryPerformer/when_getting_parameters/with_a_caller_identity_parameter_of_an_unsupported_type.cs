// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.ModelBound.for_ModelBoundQueryPerformer.when_getting_parameters;

public class with_a_caller_identity_parameter_of_an_unsupported_type : given.a_model_bound_query_performer
{
    public record TestReadModel
    {
        public static TestReadModel Query([CallerIdentity(CallerIdentityPart.Id)] int id) => new();
    }

    Exception? _error;

    void Establish() => _serviceProviderIsService.IsService(Arg.Any<Type>()).Returns(false);

    void Because() => _error = Catch.Exception(() => EstablishPerformer<TestReadModel>(nameof(TestReadModel.Query)));

    [Fact] void should_fail_while_wiring() => _error.ShouldBeOfExactType<InvalidCallerIdentityParameter>();
}
