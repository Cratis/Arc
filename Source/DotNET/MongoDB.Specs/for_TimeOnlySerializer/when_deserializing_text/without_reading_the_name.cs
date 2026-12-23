// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer.when_deserializing_text;

public class without_reading_the_name : given.a_time_only_serializer
{
    TimeOnly _result;

    void Because() => _result = Deserialize("23:59:59.1234567", readName: false);

    [Fact] void should_read_every_digit() => _result.ShouldEqual(new TimeOnly(863991234567L));
}
