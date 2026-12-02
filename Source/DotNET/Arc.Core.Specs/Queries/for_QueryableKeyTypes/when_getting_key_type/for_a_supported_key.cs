// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_QueryableKeyTypes.when_getting_key_type;

public class for_a_supported_key : Specification
{
    Dictionary<Type, QueryableKeyType> _keyTypes;

    void Because() => _keyTypes = new[] { typeof(int), typeof(Guid?), typeof(string) }
        .ToDictionary(type => type, type => QueryableKeyTypes.For(typeof(object), type));

    [Theory]
    [InlineData(typeof(int))]
    [InlineData(typeof(Guid?))]
    [InlineData(typeof(string))]
    public void should_use_the_default_equality_comparer(Type type) =>
        _keyTypes[type].EqualityComparer.ShouldEqual(typeof(EqualityComparer<>).MakeGenericType(type).GetProperty("Default").GetValue(null));

    [Theory]
    [InlineData(typeof(int))]
    [InlineData(typeof(Guid?))]
    [InlineData(typeof(string))]
    public void should_use_the_default_comparer(Type type) =>
        _keyTypes[type].Comparer.ShouldEqual(typeof(Comparer<>).MakeGenericType(type).GetProperty("Default").GetValue(null));
}
