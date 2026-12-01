// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook, waitFor } from '@testing-library/react';
import { useQuery } from '../useQuery.js';
import { createRoutedQuery, routed_queries_with_the_same_name, RoutedResult } from './given/routed_queries_with_the_same_name.js';
import { given } from '../../given.js';

const renderCap = 40;

describe('when the query constructor is created during render', given(routed_queries_with_the_same_name, context => {
    let renders: number;
    let current: () => RoutedResult[];

    beforeEach(async () => {
        context.establish();
        renders = 0;
        const { result } = renderHook(() => {
            if (++renders > renderCap) {
                throw new Error('The hook keeps rendering');
            }
            // A new class with the same name and route on every render, as an unmemoised factory makes.
            const query = createRoutedQuery('/factory', 'Factory');
            return useQuery<RoutedResult[], InstanceType<typeof query>>(query);
        }, { wrapper: context.wrapper });
        current = () => result.current[0].data as RoutedResult[];

        await waitFor(() => context.requestsFor('/factory').should.be.greaterThan(0));
        context.answer('/factory', [{ id: '1', name: 'factory' }]);
        await waitFor(() => current().should.deep.equal([{ id: '1', name: 'factory' }]));
        await context.nextTurn();
    });

    afterEach(() => context.cleanup());

    it('should perform the query once', () => context.requestsFor('/factory').should.equal(1));
    it('should stop rendering', () => renders.should.be.lessThan(renderCap));
    it('should return the result', () => current().should.deep.equal([{ id: '1', name: 'factory' }]));
}));
