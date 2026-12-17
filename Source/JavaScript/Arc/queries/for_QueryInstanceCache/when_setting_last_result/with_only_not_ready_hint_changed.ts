// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { PagingInfo } from '../../PagingInfo.js';
import { QueryInstanceCache } from '../../QueryInstanceCache.js';
import { QueryResultWithState } from '../../QueryResultWithState.js';

describe('when setting the last result with only the not-ready hint changed', () => {
    const key = 'MyQuery::';
    let listener: sinon.SinonStub;

    const notReadyResult = (data: string[], notReadyHint?: string) =>
        new QueryResultWithState(
            data,
            PagingInfo.noPaging,
            false,
            true,
            true,
            [],
            false,
            [],
            '',
            false,
            undefined,
            false,
            undefined,
            false,
            undefined,
            undefined,
            notReadyHint,
        );

    beforeEach(() => {
        const cache = new QueryInstanceCache();
        cache.getOrCreate(key, () => ({}));
        listener = sinon.stub();
        cache.addListener<string[]>(key, listener);

        cache.setLastResult(key, notReadyResult(['a', 'b']));
        listener.resetHistory();

        // Equal content in a new array, so reconciliation rebuilds the result around the previous data.
        cache.setLastResult(key, notReadyResult(['a', 'b'], 'subscribe-for-first-result'));
    });

    afterEach(() => sinon.restore());

    it('should notify the listener', () => listener.calledOnce.should.be.true);
    it('should provide the changed hint', () =>
        listener.firstCall.args[0].notReadyHint.should.equal('subscribe-for-first-result'));
});
