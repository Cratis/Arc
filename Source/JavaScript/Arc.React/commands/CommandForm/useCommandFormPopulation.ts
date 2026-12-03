// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { deepEqual } from '@cratis/arc';
import { useState } from 'react';
import { serializeArgsForDependency } from '../../queries/serializeArgsForDependency.js';

type SourceKey = readonly [query: unknown, observableQuery: unknown, args: string];
type PopulationOptions = {
    readonly populateFromQuery?: unknown;
    readonly populateFromObservableQuery?: unknown;
    readonly populateFromQueryArgs?: object;
};
type Population = {
    key: SourceKey;
    locale: string | undefined;
    source: object | undefined;
    observed: object | undefined;
    awaitingLocaleReply?: boolean;
};

/** A locale refresh of an already populated form must not be treated as a new draft seed. */
export function useCommandFormPopulation(source: object | undefined, locale: string | undefined, options: PopulationOptions): object | undefined {
    const key: SourceKey = [options.populateFromQuery, options.populateFromObservableQuery, serializeArgsForDependency(options.populateFromQueryArgs)];
    const [previous, setPopulation] = useState<Population>(() => ({ key, locale, source, observed: source }));
    const next = resolvePopulation(previous, key, locale, source);
    if (next !== previous) setPopulation(next);
    return next.source;
}

function resolvePopulation(previous: Population, key: SourceKey, locale: string | undefined, observed: object | undefined): Population {
    if (key.some((part, i) => part !== previous.key[i])) return { key, locale, source: observed, observed };
    if (previous.locale !== locale && previous.source !== undefined) {
        return { ...previous, locale, observed, awaitingLocaleReply: observed === undefined };
    }
    if (previous.awaitingLocaleReply) {
        return observed === undefined ? previous : { ...previous, observed, awaitingLocaleReply: false };
    }
    if (previous.locale === locale && deepEqual(previous.observed, observed)) return previous;
    return { key, locale, source: observed, observed };
}
