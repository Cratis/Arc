// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals.for_RehearsalAdmission;

public class when_admitting_a_request_for_a_rehearsal_it_may_not_run_in : Specification
{
    IHttpRequestContext _request;
    IRehearsalResolver _resolver;
    bool _admitted;
    object? _body;

    void Establish()
    {
        _resolver = Substitute.For<IRehearsalResolver>();
        _resolver.Resolve(Arg.Any<IHttpRequestContext>()).Returns(RehearsalResolution.Refused(RehearsalRefusal.NotProven, "Staging"));
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IRehearsalResolver)).Returns(_resolver);
        _request = Substitute.For<IHttpRequestContext>();
        _request.Items.Returns(new Dictionary<object, object?>());
        _request.RequestServices.Returns(services);
        _request.Path.Returns("/api/things");
        _request
            .When(_ => _.WriteResponseAsJson(Arg.Any<object?>(), Arg.Any<Type>(), Arg.Any<CancellationToken>()))
            .Do(call => _body = call.ArgAt<object?>(0));
    }

    async Task Because() => _admitted = await RehearsalAdmission.Admit(_request);

    [Fact] void should_not_let_the_request_continue() => _admitted.ShouldBeFalse();
    [Fact] void should_refuse_it_as_forbidden() => _request.Received(1).SetStatusCode(HttpStatusCode.Forbidden);
    [Fact] void should_tell_why_it_was_refused() => _body.ShouldEqual(new RehearsalRefusalResponse("not-proven"));
    [Fact] void should_make_the_rehearsal_accessor_refuse_as_well() => Catch.Exception(() => _ = AccessorFor(_request).Current).ShouldBeOfExactType<RehearsalNotAllowed>();

    static RehearsalAccessor AccessorFor(IHttpRequestContext request)
    {
        var requests = Substitute.For<IHttpRequestContextAccessor>();
        requests.Current.Returns(request);
        return new(requests);
    }
}
