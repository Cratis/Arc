// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Resilience.for_MongoCollectionInterceptorForReturnValue.when_intercepting;

public class collection_not_found_with_async_cursor_return_type : Specification
{
    const int PoolSize = 10;
    MongoCollectionInterceptorForReturnValues _interceptor;
    FakeInvocation _invocation;
    Task<IAsyncCursor<string>> _returnValue => (Task<IAsyncCursor<string>>)_invocation.ReturnValue!;
    InvocationTargetWithCollectionNotFound _target;
    SemaphoreSlim _semaphore;

    void Establish()
    {
        var resiliencePipeline = new Polly.ResiliencePipelineBuilder().Build();
        _semaphore = new SemaphoreSlim(PoolSize, PoolSize);
        _interceptor = new(resiliencePipeline, _semaphore);

        _target = new InvocationTargetWithCollectionNotFound();
        _invocation = new(_target, nameof(InvocationTargetWithCollectionNotFound.FindAsyncCollectionNotFound));
    }

    async Task Because()
    {
        _interceptor.Intercept(_invocation);
        await _returnValue;
    }

    [Fact] void should_not_be_faulted() => _returnValue.IsFaulted.ShouldBeFalse();
    [Fact] async Task should_return_empty_cursor() => (await _returnValue).ShouldNotBeNull();
    [Fact] async Task should_have_no_documents() => (await (await _returnValue).MoveNextAsync(global::Xunit.TestContext.Current.CancellationToken)).ShouldBeFalse();
    [Fact] void should_have_freed_up_semaphore() => _semaphore.CurrentCount.ShouldEqual(PoolSize);
}
