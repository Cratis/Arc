// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Auditing;
using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals.for_RehearsalAdmission;

public class when_refusing_an_authenticated_caller_a_rehearsal_that_is_not_available : Specification
{
    IHttpRequestContext _request;
    IAudit _audit;
    object? _body;

    void Establish()
    {
        var resolver = Substitute.For<IRehearsalResolver>();
        resolver.Resolve(Arg.Any<IHttpRequestContext>()).Returns(RehearsalResolution.Refused(RehearsalRefusal.NotAvailable, "Staging"));
        _audit = Substitute.For<IAudit>();
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IRehearsalResolver)).Returns(resolver);
        services.GetService(typeof(IAudit)).Returns(_audit);
        _request = Substitute.For<IHttpRequestContext>();
        _request.Items.Returns(new Dictionary<object, object?>());
        _request.RequestServices.Returns(services);
        _request.Path.Returns("/api/things");
        _request.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs")));
        _request
            .When(_ => _.WriteResponseAsJson(Arg.Any<object?>(), Arg.Any<Type>(), Arg.Any<CancellationToken>()))
            .Do(call => _body = call.ArgAt<object?>(0));
    }

    async Task Because() => await RehearsalAdmission.Admit(_request);

    [Fact] void should_tell_it_is_not_available() => _body.ShouldEqual(new RehearsalRefusalResponse("not-available"));
    [Fact] void should_audit_the_refused_selection_with_its_refusal() =>
        _audit.Received(1).Record(Arg.Is<AuditRecord>(_ => _.Action == AuditAction.RehearsalSelectionRefused && _.Subject == "user" && _.Rehearsal == "Staging" && _.Refusal == "not-available"));
}
