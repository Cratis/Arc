// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act, renderHook, waitFor } from '@testing-library/react';
import { useQuery } from '../useQuery.js';
import { createRoutedQuery, routed_queries_with_the_same_name, RoutedResult } from './given/routed_queries_with_the_same_name.js';
import { given } from '../../given.js';

describe('when the query constructor is replaced', given(routed_queries_with_the_same_name, context => {
    let current: () => RoutedResult[];

    beforeEach(async () => {
        context.establish();
        const { result, rerender } = renderHook(
            ({ query }: { query: typeof context.first }) => useQuery<RoutedResult[], InstanceType<typeof context.first>>(query),
            { wrapper: context.wrapper, initialProps: { query: context.first } });
        current = () => result.current[0].data as RoutedResult[];

        await waitFor(() => context.requestsFor('/first').should.equal(1));
        rerender({ query: context.second });
        await waitFor(() => context.requestsFor('/second').should.equal(1));
        await act(async () => {
            // The response of the replaced query arrives after the swap; it must not become the result.
            context.answer('/first', [{ id: '1', name: 'first' }]);
            await context.nextTurn();
        });
        context.answer('/second', [{ id: '2', name: 'second' }]);
        await waitFor(() => current().should.deep.equal([{ id: '2', name: 'second' }]));
    });

    afterEach(() => context.cleanup());

    it('should perform the new query exactly once', () => context.requestsFor('/second').should.equal(1));
    it('should perform the replaced query only once', () => context.requestsFor('/first').should.equal(1));
    it('should return the result of the new query', () => current().should.deep.equal([{ id: '2', name: 'second' }]));
}));

describe('when the query constructor is replaced by one with another name', given(routed_queries_with_the_same_name, context => {
    let current: () => RoutedResult[];

    beforeEach(async () => {
        context.establish();
        const other = createRoutedQuery('/other', 'Other');
        const { result, rerender } = renderHook(
            ({ query }: { query: typeof context.first }) => useQuery<RoutedResult[], InstanceType<typeof context.first>>(query),
            { wrapper: context.wrapper, initialProps: { query: context.first } });
        current = () => result.current[0].data as RoutedResult[];

        await waitFor(() => context.requestsFor('/first').should.equal(1));
        rerender({ query: other });
        await waitFor(() => context.requestsFor('/other').should.equal(1));
        context.answer('/other', [{ id: '3', name: 'other' }]);
        await waitFor(() => current().should.deep.equal([{ id: '3', name: 'other' }]));
    });

    afterEach(() => context.cleanup());

    it('should perform the new query exactly once', () => context.requestsFor('/other').should.equal(1));
    it('should return the result of the new query', () => current().should.deep.equal([{ id: '3', name: 'other' }]));
}));
