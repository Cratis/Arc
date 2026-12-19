// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Identity.Callers.given;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Queries.ModelBound.for_caller_identity_queries;

/// <summary>
/// A blank claim counts as absent, a non-blank value is injected exactly as carried, and verified callers inject their own
/// subject: a service principal its id, an on-behalf session the represented user and never the actor.
/// </summary>
public class when_resolving_caller_identities_from_claims : given.a_caller_identity_query
{
    QueryResult _emptyPreferredUserName;
    QueryResult _whitespacePreferredUserNameAndName;
    QueryResult _whitespaceSubject;
    QueryResult _untrimmedSubject;
    QueryResult _servicePrincipal;
    QueryResult _onBehalfOf;
    QueryResult _blankRepresentedUser;

    async Task Because()
    {
        _emptyPreferredUserName = await Perform<UserNameReadModel>(Principal(new Claim("preferred_username", string.Empty), new Claim(ClaimTypes.Name, "alice")));
        _whitespacePreferredUserNameAndName = await Perform<UserNameReadModel>(Principal(new Claim("preferred_username", "  "), new Claim(ClaimTypes.Name, " ")));
        _whitespaceSubject = await Perform<IdReadModel>(Principal(new Claim("sub", "  ")));
        _untrimmedSubject = await Perform<IdReadModel>(Principal(new Claim("sub", " user-1 ")));
        var service = new VerifiedCallerBuilder(verified_facts.Catalog).Build(verified_facts.Service(), verified_facts.Installation, TenantId.NotSet).Caller!;
        _servicePrincipal = await Perform<IdReadModel>(VerifiedCallerPrincipal.Create(service));

        var represented = new ClaimsIdentity([new Claim("sub", "represented-user"), new Claim("preferred_username", "represented")], "test")
        {
            Actor = new ClaimsIdentity([new Claim("sub", "acting-user"), new Claim("preferred_username", "actor")], "test")
        };
        _onBehalfOf = await Perform<BothReadModel>(new ClaimsPrincipal(represented));

        var blankRepresented = new ClaimsIdentity([new Claim("sub", " "), new Claim("preferred_username", " ")], "test")
        {
            Actor = new ClaimsIdentity([new Claim("sub", "acting-user"), new Claim("preferred_username", "actor")], "test")
        };
        _blankRepresentedUser = await Perform<IdReadModel>(new ClaimsPrincipal(blankRepresented));
    }

    [Fact] void should_fall_back_to_the_name_for_an_empty_preferred_user_name() => _emptyPreferredUserName.Data.ShouldEqual(new UserNameReadModel("alice"));
    [Fact] void should_refuse_a_blank_user_name() => _whitespacePreferredUserNameAndName.IsAuthorized.ShouldBeFalse();
    [Fact] void should_refuse_a_whitespace_subject() => _whitespaceSubject.IsAuthorized.ShouldBeFalse();
    [Fact] void should_inject_a_non_blank_subject_untrimmed() => _untrimmedSubject.Data.ShouldEqual(new IdReadModel(" user-1 "));
    [Fact] void should_inject_the_subject_of_a_service_principal() => _servicePrincipal.Data.ShouldEqual(new IdReadModel(verified_facts.Service().ServicePrincipal!.Value));
    [Fact] void should_inject_the_represented_user_of_an_on_behalf_session() => _onBehalfOf.Data.ShouldEqual(new BothReadModel("represented-user", "represented"));
    [Fact] void should_refuse_a_blank_represented_user_instead_of_using_the_actor() => _blankRepresentedUser.IsAuthorized.ShouldBeFalse();

    static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    Task<QueryResult> Perform<T>(ClaimsPrincipal principal) => Perform<T>(principal, new QueryArguments(), _ => { }, hosted: false);

    public record IdReadModel(string Id)
    {
        public static IdReadModel Query([CallerIdentity(CallerIdentityPart.Id)] string callerId) => new(callerId);
    }

    public record UserNameReadModel(string UserName)
    {
        public static UserNameReadModel Query([CallerIdentity(CallerIdentityPart.UserName)] string userName) => new(userName);
    }

    public record BothReadModel(string Id, string UserName)
    {
        public static BothReadModel Query([CallerIdentity(CallerIdentityPart.Id)] string callerId, [CallerIdentity(CallerIdentityPart.UserName)] string userName) => new(callerId, userName);
    }
}
