// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Capabilities.for_CapabilityGateMiddleware;

public class when_pat_subscriptions_overlap_with_a_rejected_credential : given.a_concurrent_pat_hub
{
    Admission _admission;

    async Task Because() => _admission = await SubscribeConcurrently(otherCredential: true);

    [Fact] void should_refuse_the_subscription() =>
        (_admission.First?.QueryId, _admission.First?.Type).ShouldEqual(("first", (ObservableQueryHubMessageType?)ObservableQueryHubMessageType.Unauthorized));

    [Fact] void should_close_the_socket_for_a_policy_violation() => _admission.CloseStatus.ShouldEqual((WebSocketCloseStatus?)WebSocketCloseStatus.PolicyViolation);
}
