// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Capabilities.for_CapabilityGateMiddleware;

public class when_pat_subscriptions_overlap : given.a_concurrent_pat_hub
{
    Admission _admission;

    async Task Because() => _admission = await SubscribeConcurrently(otherCredential: false);

    [Fact] void should_admit_the_first_subscription() =>
        (_admission.First?.QueryId, _admission.First?.Type).ShouldEqual(("first", (ObservableQueryHubMessageType?)ObservableQueryHubMessageType.QueryResult));

    [Fact] void should_admit_the_second_subscription() =>
        (_admission.Second?.QueryId, _admission.Second?.Type).ShouldEqual(("second", (ObservableQueryHubMessageType?)ObservableQueryHubMessageType.QueryResult));

    [Fact] void should_keep_the_socket_open() => _admission.State.ShouldEqual(WebSocketState.Open);

    [Fact] void should_keep_the_original_authorization() => _admission.Transport.Authorization.ShouldEqual(Authorization);

    [Fact] void should_keep_the_original_request_services() => _admission.Transport.HasOriginalServices.ShouldBeTrue();

    [Fact] void should_read_a_missing_item_as_null() => _admission.Transport.ReadsMissingItemAsNull.ShouldBeTrue();
}
