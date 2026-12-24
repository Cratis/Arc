// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_an_unsupported_type : given.a_time_only_serializer
{
    Exception _exception;

    void Because() => _exception = Catch.Exception(() => Deserialize(new BsonInt64(863991234567L)));

    [Fact] void should_fail_as_reading_a_date_does() => _exception.ShouldBeOfExactType<InvalidOperationException>();
}
