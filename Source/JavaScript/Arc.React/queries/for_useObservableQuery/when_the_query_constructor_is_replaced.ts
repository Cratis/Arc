// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook, waitFor } from '@testing-library/react';
import { useObservableQuery } from '../useObservableQuery.js';
import { createObservableQueryNamed } from './given/createObservableQueryNamed.js';
import { an_observable_query_cache } from './given/an_observable_query_cache.js';
import { given } from '../../given.js';

describe('when the observable query constructor is replaced by one with the same name', given(an_observable_query_cache, context => {
    const first = createObservableQueryNamed('/first', 'Specs.SameName');
    const second = createObservableQueryNamed('/second', 'Specs.SameName');

    beforeEach(async () => {
        context.establish();
        const { result, rerender } = renderHook(
            ({ query }: { query: typeof first }) => useObservableQuery<string[], InstanceType<typeof first>>(query),
            { wrapper: context.wrapper, initialProps: { query: first } });
        await context.push(0, ['from first']);
        rerender({ query: second });
        await waitFor(() => context.connectStub.should.have.been.calledTwice);
        await context.push(1, ['from second']);
        await waitFor(() => result.current[0].data.should.deep.equal(['from second']));
    });

    afterEach(() => context.cleanup());

    it('should subscribe the new query exactly once', () => context.connectStub.should.have.been.calledTwice);
    it('should unsubscribe the replaced query', () => context.disconnectStub.should.have.been.calledOn(context.connectStub.firstCall.thisValue));
}));

describe('when two observable constructors with the same name are rendered together', given(an_observable_query_cache, context => {
    const first = createObservableQueryNamed('/first', 'Specs.SameName');
    const second = createObservableQueryNamed('/second', 'Specs.SameName');
    let firstData: () => string[];
    let secondData: () => string[];

    beforeEach(async () => {
        context.establish();
        const firstHook = renderHook(() => useObservableQuery<string[], InstanceType<typeof first>>(first), { wrapper: context.wrapper });
        const secondHook = renderHook(() => useObservableQuery<string[], InstanceType<typeof second>>(second), { wrapper: context.wrapper });
        firstData = () => firstHook.result.current[0].data;
        secondData = () => secondHook.result.current[0].data;
        await waitFor(() => context.connectStub.should.have.been.calledTwice);
        await context.push(0, ['from first']);
        await context.push(1, ['from second']);
        await waitFor(() => secondData().should.deep.equal(['from second']));
    });

    afterEach(() => context.cleanup());

    it('should subscribe each query separately', () => context.connectStub.should.have.been.calledTwice);
    it('should return the first data for the first constructor', () => firstData().should.deep.equal(['from first']));
    it('should return the second data for the second constructor', () => secondData().should.deep.equal(['from second']));
}));
