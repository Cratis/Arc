// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_text : given.a_time_only_serializer
{
    [Theory]
    [InlineData("00:00:00.0000000", 0L)]
    [InlineData("23:59:59.1234567", 863991234567L)]
    public void should_read_every_digit(string stored, long expectedTicks) =>
        Deserialize(stored).ShouldEqual(new TimeOnly(expectedTicks));
}
