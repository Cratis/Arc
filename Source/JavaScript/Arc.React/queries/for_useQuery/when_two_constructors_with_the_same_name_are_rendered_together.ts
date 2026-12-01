// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook, waitFor } from '@testing-library/react';
import { useQuery } from '../useQuery.js';
import { routed_queries_with_the_same_name, RoutedResult } from './given/routed_queries_with_the_same_name.js';
import { given } from '../../given.js';

describe('when two constructors with the same name are rendered together', given(routed_queries_with_the_same_name, context => {
    let firstData: () => RoutedResult[];
    let secondData: () => RoutedResult[];

    beforeEach(async () => {
        context.establish();
        const first = renderHook(() => useQuery<RoutedResult[], InstanceType<typeof context.first>>(context.first), { wrapper: context.wrapper });
        const second = renderHook(() => useQuery<RoutedResult[], InstanceType<typeof context.second>>(context.second), { wrapper: context.wrapper });
        firstData = () => first.result.current[0].data as RoutedResult[];
        secondData = () => second.result.current[0].data as RoutedResult[];

        await waitFor(() => context.requestsFor('/second').should.equal(1));
        context.answer('/first', [{ id: '1', name: 'first' }]);
        context.answer('/second', [{ id: '2', name: 'second' }]);
        await waitFor(() => secondData().should.deep.equal([{ id: '2', name: 'second' }]));
    });

    afterEach(() => context.cleanup());

    it('should perform one request per route', () => {
        context.requestsFor('/first').should.equal(1);
        context.requestsFor('/second').should.equal(1);
    });
    it('should return the first result for the first constructor', () => firstData().should.deep.equal([{ id: '1', name: 'first' }]));
    it('should return the second result for the second constructor', () => secondData().should.deep.equal([{ id: '2', name: 'second' }]));
}));
