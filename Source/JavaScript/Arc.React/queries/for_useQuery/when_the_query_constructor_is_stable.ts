// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook, waitFor } from '@testing-library/react';
import { useQuery } from '../useQuery.js';
import { routed_queries_with_the_same_name, RoutedResult } from './given/routed_queries_with_the_same_name.js';
import { given } from '../../given.js';

describe('when the query constructor is stable', given(routed_queries_with_the_same_name, context => {
    beforeEach(async () => {
        context.establish();
        const { rerender } = renderHook(
            () => useQuery<RoutedResult[], InstanceType<typeof context.first>>(context.first),
            { wrapper: context.wrapper });
        await waitFor(() => context.requestsFor('/first').should.equal(1));
        rerender();
        rerender();
        await context.letPendingWorkSettle();
    });

    afterEach(() => context.cleanup());

    it('should perform the query once', () => context.requests.length.should.equal(1));
}));
