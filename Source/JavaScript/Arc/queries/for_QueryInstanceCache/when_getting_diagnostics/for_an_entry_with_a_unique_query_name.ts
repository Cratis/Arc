// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { QueryInstanceCache } from '../../QueryInstanceCache.js';

describe('when getting diagnostics for entries whose query name was made unique for its route', () => {
    let names: string[];

    beforeEach(() => {
        const cache = new QueryInstanceCache();
        cache.getOrCreate('Orders.Query::a=1', () => ({}));
        cache.getOrCreate('Orders.Query#2::a=1', () => ({}));
        cache.getOrCreate('Orders.Query#2', () => ({}));
        names = cache.getDiagnosticsSnapshot().entries.map(entry => entry.queryName);
    });

    it('should show the real query name for each entry', () => names.should.deep.equal(['Orders.Query', 'Orders.Query', 'Orders.Query']));
});
