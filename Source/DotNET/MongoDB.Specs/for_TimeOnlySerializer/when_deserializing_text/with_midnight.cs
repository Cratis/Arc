// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer.when_deserializing_text;

public class with_midnight : given.a_time_only_serializer
{
    TimeOnly _result;

    void Because() => _result = Deserialize("00:00:00.0000000");

    [Fact] void should_read_midnight() => _result.ShouldEqual(TimeOnly.MinValue);
}
