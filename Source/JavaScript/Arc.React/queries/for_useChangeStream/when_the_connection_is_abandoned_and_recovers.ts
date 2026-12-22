// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act, renderHook, waitFor } from '@testing-library/react';
import { observableQueryConnectionAbandoned, QueryResult } from '@cratis/arc/queries';
import { useChangeStream } from '../useChangeStream.js';
import { createChangeStreamWrapper, FakeChangeStreamQueryBase, FakeItem } from './FakeChangeStreamQuery.js';

class FakeChangeStreamQuery extends FakeChangeStreamQueryBase {
    readonly route = '/api/when-the-connection-is-abandoned-and-recovers';
    readonly queryName = 'when-the-connection-is-abandoned-and-recovers';
}

const createResult = (data: FakeItem[] | undefined, errorCode?: string) => new QueryResult<FakeItem[]>({
    data: data as unknown as FakeItem[],
    isSuccess: !errorCode,
    isAuthorized: true,
    isValid: true,
    hasExceptions: !!errorCode,
    validationResults: [],
    exceptionMessages: [],
    exceptionStackTrace: '',
    errorCode,
    paging: { page: 0, size: 0, totalItems: 0, totalPages: 0 }
}, Object, true);

describe('when the connection is abandoned and recovers', () => {
    const first = { id: '1', name: 'First' };
    const second = { id: '2', name: 'Second' };

    const setup = async () => {
        FakeChangeStreamQuery.reset();
        const wrapper = createChangeStreamWrapper({ microservice: 'test-microservice', apiBasePath: '/api', origin: 'https://example.com' });
        const { result } = renderHook(() => useChangeStream<FakeItem, FakeChangeStreamQuery>(FakeChangeStreamQuery, undefined, item => item.id), { wrapper });
        await waitFor(() => expect(FakeChangeStreamQuery.subscribeCallbacks[0]).toBeDefined());
        const push = (next: QueryResult<FakeItem[]>) => act(async () => { FakeChangeStreamQuery.subscribeCallbacks[0](next); });
        await push(createResult([first]));
        await push(createResult(undefined, observableQueryConnectionAbandoned));
        return { result, push };
    };

    it('should not report the items as removed while the connection is lost', async () => {
        const { result } = await setup();
        result.current.removed.should.be.empty;
    });

    it('should report only what changed once the connection is back', async () => {
        const { result, push } = await setup();
        await push(createResult([first, second]));
        result.current.should.deep.equal({ added: [second], replaced: [], removed: [] });
    });
});
