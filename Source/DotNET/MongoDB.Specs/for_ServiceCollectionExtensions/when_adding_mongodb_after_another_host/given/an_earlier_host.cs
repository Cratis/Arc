// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host.given;

public abstract class an_earlier_host : isolated_mongodb_defaults
{
    protected INamingPolicy _earlierPolicy;

    void Establish()
    {
        _earlierPolicy = new DefaultNamingPolicy();
        AddCratisMongoDB(_earlierPolicy);
    }
}
