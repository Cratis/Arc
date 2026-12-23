// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_a_date : given.a_time_only_serializer
{
    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(86399123L, 863991230000L)]
    public void should_read_the_time_of_day(long storedMilliseconds, long expectedTicks) =>
        Deserialize(new BsonDateTime(storedMilliseconds)).ShouldEqual(new TimeOnly(expectedTicks));
}
