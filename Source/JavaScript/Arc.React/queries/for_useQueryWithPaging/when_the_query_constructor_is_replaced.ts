// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act, renderHook, waitFor } from '@testing-library/react';
import { Paging } from '@cratis/arc/queries';
import { useQueryWithPaging } from '../useQuery.js';
import { routed_queries_with_the_same_name, RoutedResult } from '../for_useQuery/given/routed_queries_with_the_same_name.js';
import { given } from '../../given.js';

describe('when the query constructor is replaced with paging', given(routed_queries_with_the_same_name, context => {
    let current: () => RoutedResult[];
    const paging = new Paging(0, 10);

    beforeEach(async () => {
        context.establish();
        const { result, rerender } = renderHook(
            ({ query }: { query: typeof context.first }) => useQueryWithPaging<RoutedResult[], InstanceType<typeof context.first>>(query, paging),
            { wrapper: context.wrapper, initialProps: { query: context.first } });
        current = () => result.current[0].data as RoutedResult[];

        await waitFor(() => context.requestsFor('/first').should.equal(1));
        rerender({ query: context.second });
        await waitFor(() => context.requestsFor('/second').should.equal(1));
        await act(async () => {
            context.answer('/first', [{ id: '1', name: 'first' }]);
            await context.nextTurn();
        });
        context.answer('/second', [{ id: '2', name: 'second' }]);
        await waitFor(() => current().should.deep.equal([{ id: '2', name: 'second' }]));
    });

    afterEach(() => context.cleanup());

    it('should perform the new query exactly once', () => context.requestsFor('/second').should.equal(1));
    it('should return the result of the new query', () => current().should.deep.equal([{ id: '2', name: 'second' }]));
}));
