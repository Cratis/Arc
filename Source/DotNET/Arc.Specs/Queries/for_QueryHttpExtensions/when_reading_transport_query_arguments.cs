// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Queries.for_QueryHttpExtensions;

public class when_reading_transport_query_arguments : Specification
{
    QueryArguments _arguments;

    void Because()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?value=probe&_CRATISUICULTURE=nb-NO");
        var performer = Substitute.For<IQueryPerformer>();
        performer.Parameters.Returns([]);
        _arguments = context.GetQueryArguments(performer);
    }

    [Fact] void should_keep_the_query_argument() => _arguments["value"].ShouldEqual("probe");
    [Fact] void should_not_bind_the_reserved_selector() => _arguments.Count.ShouldEqual(1);
}
