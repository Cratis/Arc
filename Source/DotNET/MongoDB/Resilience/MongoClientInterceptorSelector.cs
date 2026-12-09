// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Castle.DynamicProxy;
using MongoDB.Driver;
using Polly;

namespace Cratis.Arc.MongoDB.Resilience;

/// <summary>
/// Represents a selector for <see cref="MongoClientInterceptor"/>.
/// </summary>
public class MongoClientInterceptorSelector : IInterceptorSelector
{
    readonly Func<MongoClientInterceptor>? _createClientInterceptor;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoClientInterceptorSelector"/> class that supplies the interceptors.
    /// </summary>
    /// <param name="proxyGenerator">The proxy generator.</param>
    /// <param name="resiliencePipeline">The resilience pipeline.</param>
    /// <param name="mongoClient">The client to intercept.</param>
    public MongoClientInterceptorSelector(ProxyGenerator proxyGenerator, ResiliencePipeline resiliencePipeline, IMongoClient mongoClient) =>
        _createClientInterceptor = () => new(proxyGenerator, resiliencePipeline, mongoClient);

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoClientInterceptorSelector"/> class that selects per-proxy interceptors.
    /// </summary>
    internal MongoClientInterceptorSelector()
    {
    }

    /// <inheritdoc/>
    public IInterceptor[] SelectInterceptors(Type type, MethodInfo method, IInterceptor[] interceptors) => method.Name switch
    {
        nameof(IDisposable.Dispose) => _createClientInterceptor is null ? [.. interceptors.OfType<MongoClientDisposeInterceptor>()] : [new MongoClientDisposeInterceptor()],
        nameof(IMongoClient.GetDatabase) => _createClientInterceptor is null ? [.. interceptors.OfType<MongoClientInterceptor>()] : [_createClientInterceptor()],
        _ => []
    };
}
