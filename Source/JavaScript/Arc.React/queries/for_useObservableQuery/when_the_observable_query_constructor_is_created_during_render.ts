// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook, waitFor } from '@testing-library/react';
import { useObservableQuery } from '../useObservableQuery.js';
import { createObservableQueryNamed } from './given/createObservableQueryNamed.js';
import { an_observable_query_cache } from './given/an_observable_query_cache.js';
import { given } from '../../given.js';

const renderCap = 40;

describe('when the observable query constructor is created during render', given(an_observable_query_cache, context => {
    let renders: number;
    let current: () => string[];

    beforeEach(async () => {
        context.establish();
        renders = 0;
        const { result } = renderHook(() => {
            if (++renders > renderCap) {
                throw new Error('The hook keeps rendering');
            }
            // A new class with the same name and route on every render, as an unmemoised factory makes.
            const query = createObservableQueryNamed('/factory', 'Specs.Factory');
            return useObservableQuery<string[], InstanceType<typeof query>>(query);
        }, { wrapper: context.wrapper });
        current = () => result.current[0].data;

        await waitFor(() => context.connectStub.should.have.been.called);
        await context.push(0, ['from factory']);
        await waitFor(() => current().should.deep.equal(['from factory']));
        await new Promise(resolve => setTimeout(resolve, 20));
    });

    afterEach(() => context.cleanup());

    it('should subscribe once', () => context.connectStub.should.have.been.calledOnce);
    it('should stop rendering', () => renders.should.be.lessThan(renderCap));
    it('should return the data', () => current().should.deep.equal(['from factory']));
}));
