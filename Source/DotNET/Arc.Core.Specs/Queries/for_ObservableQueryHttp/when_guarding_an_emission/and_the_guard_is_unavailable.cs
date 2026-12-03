// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reactive.Subjects;

namespace Cratis.Arc.Queries.for_ObservableQueryHttp.when_guarding_an_emission;

public class and_the_guard_is_unavailable : given.a_request
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_return_a_retryable_response_for_an_observable(bool waitForFirstResult)
    {
        _guards.Guard(Arg.Any<ObservableQueryEmissionContext>()).Returns(ObservableQueryEmissionVerdict.Unavailable);
        using var subject = new BehaviorSubject<string>("private");

        var response = await ObservableQueryHttp.CreateResponse(_queryContext, subject, new(waitForFirstResult, TimeSpan.FromSeconds(1)), _request);

        AssertRetryableResponse(response);
        subject.HasObservers.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_discard_the_partial_snapshot_and_stop_enumeration(bool waitForFirstResult)
    {
        _guards.Guard(Arg.Any<ObservableQueryEmissionContext>()).Returns(ObservableQueryEmissionVerdict.Allow, ObservableQueryEmissionVerdict.Unavailable);

        var response = await ObservableQueryHttp.CreateResponse(_queryContext, Enumerate(), new(waitForFirstResult, TimeSpan.FromSeconds(1)), _request);

        AssertRetryableResponse(response);
    }

    static async IAsyncEnumerable<string> Enumerate()
    {
        await Task.Yield();
        yield return "already allowed";
        yield return "private";
        Assert.Fail("The snapshot should have stopped enumerating after the unavailable check.");
    }

    void AssertRetryableResponse(ObservableQueryHttpResponse response)
    {
        response.StatusCode.ShouldEqual(HttpStatusCode.ServiceUnavailable);
        response.Result.IsRetryable.ShouldBeTrue();
        response.Result.IsAuthorized.ShouldBeTrue();
        response.Result.Data.ShouldBeNull();
        _request.Received(1).SetResponseHeader("Retry-After", "1");
    }
}
