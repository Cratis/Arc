// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_text_in_another_form : given.a_time_only_serializer
{
    [Theory]
    [InlineData("")]
    [InlineData("23:59:59")]
    [InlineData("23:59:59.123")]
    [InlineData("24:00:00.0000000")]
    [InlineData(" 23:59:59.1234567")]
    public void should_fail(string stored) =>
        Catch.Exception(() => Deserialize(stored)).ShouldBeOfExactType<FormatException>();
}
