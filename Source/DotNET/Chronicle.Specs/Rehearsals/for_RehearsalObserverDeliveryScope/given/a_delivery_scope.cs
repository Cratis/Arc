// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Observation;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalObserverDeliveryScope.given;

public class a_delivery_scope : Specification
{
    protected RehearsalAccessor _accessor;
    protected RehearsalObserverDeliveryScope _scope;

    void Establish()
    {
        var requests = Substitute.For<IHttpRequestContextAccessor>();
        requests.Current.Returns((IHttpRequestContext?)null);
        _accessor = new RehearsalAccessor(requests);
        var declared = new DeclaredRehearsals([new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default)]);
        _scope = new RehearsalObserverDeliveryScope(declared, _accessor);
    }

    protected static ObserverDeliveryContext DeliveryIn(EventStoreNamespaceName @namespace) =>
        new("store", @namespace, "reactor", ObserverDeliveryKind.Reactor, typeof(object));
}
