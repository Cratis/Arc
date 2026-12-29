// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexerEndpointMapper;

public class when_mapping_endpoints : Specification
{
    IEndpointMapper _mapper;
    List<(string Route, string Method)> _mappedEndpoints;
    readonly List<EndpointMetadata> _metadata = [];

    void Establish()
    {
        _mapper = Substitute.For<IEndpointMapper>();
        _mapper.EndpointExists(Arg.Any<string>()).Returns(false);
        _mappedEndpoints = [];

        _mapper.When(_ => _.MapGet(Arg.Any<string>(), Arg.Any<Func<IHttpRequestContext, Task>>(), Arg.Any<EndpointMetadata>()))
            .Do(ci =>
            {
                _mappedEndpoints.Add((ci.ArgAt<string>(0), "GET"));
                _metadata.Add(ci.Arg<EndpointMetadata>());
            });

        _mapper.When(_ => _.MapPost(Arg.Any<string>(), Arg.Any<Func<IHttpRequestContext, Task>>(), Arg.Any<EndpointMetadata>()))
            .Do(ci =>
            {
                _mappedEndpoints.Add((ci.ArgAt<string>(0), "POST"));
                _metadata.Add(ci.Arg<EndpointMetadata>());
            });
    }

    void Because() => _mapper.MapObservableQueryDemultiplexerEndpoints(Substitute.For<IServiceProvider>());

    [Fact] void should_keep_all_routes_anonymous() => _metadata.TrueForAll(metadata => metadata.AllowAnonymous).ShouldBeTrue();
    [Fact] void should_map_five_endpoints() => _mappedEndpoints.Count.ShouldEqual(5);
    [Fact] void should_map_websocket_get() => _mappedEndpoints.ShouldContain((ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute, "GET"));
    [Fact] void should_map_sse_get() => _mappedEndpoints.ShouldContain((ObservableQueryDemultiplexerEndpointMapper.SseRoute, "GET"));
    [Fact] void should_map_sse_stream_post() => _mappedEndpoints.ShouldContain((ObservableQueryDemultiplexerEndpointMapper.SseRoute, "POST"));
    [Fact] void should_map_sse_subscribe_post() => _mappedEndpoints.ShouldContain((ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute, "POST"));
    [Fact] void should_map_sse_unsubscribe_post() => _mappedEndpoints.ShouldContain((ObservableQueryDemultiplexerEndpointMapper.SseUnsubscribeRoute, "POST"));
}
