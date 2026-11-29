// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;
using OneOf;
using MonadCatch = Cratis.Monads.Catch;

namespace Cratis.Arc.ProxyGenerator.for_MethodInfoExtensions;

public class when_selecting_monad_responses
{
    [Theory]
    [InlineData(typeof(Result<string>), typeof(string))]
    [InlineData(typeof(Result<int, string>), typeof(int))]
    [InlineData(typeof(Option<int>), typeof(int))]
    [InlineData(typeof(MonadCatch), null)]
    [InlineData(typeof(Catch<int>), typeof(int))]
    [InlineData(typeof(Catch<int, string>), typeof(int))]
    [InlineData(typeof(OneOf<int, string>), typeof(int))]
    public void should_keep_the_existing_client_response(Type returnType, Type? expected)
    {
        var handler = typeof(Command<>).MakeGenericType(returnType).GetMethod(nameof(Command<int>.Handle))!;
        var (hasResponse, response) = handler.GetResponseModel(appliesResponseValueHandlers: true);

        hasResponse.ShouldEqual(expected is not null);
        if (expected is not null)
        {
            response.Type.ShouldEqual(expected);
        }
    }

    sealed class Command<T>
    {
        public T Handle() => default!;
    }
}
