// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals.for_RehearsalAdmission;

public class when_admitting_a_request_whose_expected_rehearsal_differs : Specification
{
    IHttpRequestContext _request;
    bool _admitted;
    object? _body;

    void Establish()
    {
        var resolver = Substitute.For<IRehearsalResolver>();
        resolver.Resolve(Arg.Any<IHttpRequestContext>()).Returns(RehearsalResolution.Accepted(RehearsalContext.Production));
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IRehearsalResolver)).Returns(resolver);
        _request = Substitute.For<IHttpRequestContext>();
        _request.Items.Returns(new Dictionary<object, object?>());
        _request.RequestServices.Returns(services);
        _request.Path.Returns("/api/things");
        _request.Headers.Returns(new Dictionary<string, string> { [RehearsalHeaders.ExpectedRehearsal] = "staging" });
        _request
            .When(_ => _.WriteResponseAsJson(Arg.Any<object?>(), Arg.Any<Type>(), Arg.Any<CancellationToken>()))
            .Do(call => _body = call.ArgAt<object?>(0));
    }

    async Task Because() => _admitted = await RehearsalAdmission.Admit(_request);

    [Fact] void should_not_let_the_request_continue() => _admitted.ShouldBeFalse();
    [Fact] void should_refuse_it_as_a_conflict() => _request.Received(1).SetStatusCode(HttpStatusCode.Conflict);
    [Fact] void should_report_the_effective_rehearsal() => _body.ShouldEqual(new RehearsalMismatchResponse("rehearsal-mismatch", "production"));
}
