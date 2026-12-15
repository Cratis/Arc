// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals.for_RehearsalAdmission;

public class when_admitting_a_request_expecting_production_in_production : Specification
{
    IHttpRequestContext _request;
    bool _admitted;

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
        _request.Headers.Returns(new Dictionary<string, string> { [RehearsalHeaders.ExpectedRehearsal] = "production" });
    }

    async Task Because() => _admitted = await RehearsalAdmission.Admit(_request);

    [Fact] void should_let_the_request_continue() => _admitted.ShouldBeTrue();
}
