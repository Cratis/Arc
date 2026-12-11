// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Text;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_tenant_membership_is_denied_with_an_initial_subscription : given.a_tenant_admission
{
    void Establish()
    {
        const string body = """{"queryId":"query","request":{"queryName":"Example.Query"}}""";
        _context.Query.Returns(new Dictionary<string, string> { ["subscribe"] = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(body)) });
        BuildRequestServices();
    }

    async Task Because() => await _hub.HandleSSEConnection(_context);

    [Fact] void should_reject_before_streaming() => _context.Received(1).SetStatusCode(403);

    [Fact] async Task should_not_write_a_frame() => await _context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());

    [Fact] void should_not_perform_the_query() =>
        _queryPipeline.DidNotReceive().Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>());
}
