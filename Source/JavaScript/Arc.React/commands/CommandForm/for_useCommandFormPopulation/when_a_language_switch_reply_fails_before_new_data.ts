// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { renderHook } from '@testing-library/react';
import { useCommandFormPopulation } from '../useCommandFormPopulation.js';

type Observed = { result?: { readonly isPerforming: boolean }; data?: object };
type Props = { observed: Observed; locale: string; dirty: boolean };

describe('when a language switch reply fails before new data arrives', () => {
    const options = { populateFromQuery: class PopulationQuery { } };
    const populated = { name: 'Jane' };
    let source: object | undefined;

    beforeEach(() => {
        const loaded: Observed = { result: { isPerforming: false }, data: populated };
        const { result, rerender } = renderHook(
            ({ observed, locale, dirty }: Props) => useCommandFormPopulation(observed, locale, options, dirty),
            { initialProps: { observed: loaded, locale: 'en', dirty: false } },
        );

        rerender({ observed: loaded, locale: 'en', dirty: true });
        rerender({ observed: loaded, locale: 'nb', dirty: true });
        rerender({ observed: { result: { isPerforming: true } }, locale: 'nb', dirty: true });
        rerender({ observed: { result: { isPerforming: false } }, locale: 'nb', dirty: true });
        rerender({ observed: { result: { isPerforming: false }, data: { name: 'Jane på norsk' } }, locale: 'nb', dirty: true });
        source = result.current;
    });

    it('should keep the draft source so edits are not re-seeded', () => source!.should.equal(populated));
});
