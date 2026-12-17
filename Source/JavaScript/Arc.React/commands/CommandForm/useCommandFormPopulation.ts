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
    observed: PopulationObservation;
    awaitingLocaleReply?: boolean;
};

type PopulationObservation = {
    result?: { readonly isPerforming: boolean };
    data?: object;
};

/** A locale refresh must not re-seed a populated or edited draft. */
export function useCommandFormPopulation(observed: PopulationObservation, locale: string | undefined, options: PopulationOptions, dirty: boolean): object | undefined {
    const key: SourceKey = [options.populateFromQuery, options.populateFromObservableQuery, serializeArgsForDependency(options.populateFromQueryArgs)];
    const [previous, setPopulation] = useState<Population>(() => ({ key, locale, source: observed.data, observed }));
    const next = resolvePopulation(previous, { key, locale, source: observed.data, observed }, dirty);
    if (next !== previous) setPopulation(next);
    return next.source;
}

function resolvePopulation(previous: Population, next: Population, dirty: boolean): Population {
    if (next.key.some((part, i) => part !== previous.key[i])) return next;
    if (previous.locale !== next.locale && shouldKeepDraft(previous, dirty)) {
        // A cached result may already be visible. Guard the ensuing refresh as well.
        return { ...next, source: previous.source, awaitingLocaleReply: true };
    }
    if (previous.awaitingLocaleReply) return keepDraftUntilRefreshed(previous, next);
    if (previous.locale === next.locale && deepEqual(previous.observed.data, next.observed.data)) return previous;
    return next;
}

function shouldKeepDraft(previous: Population, dirty: boolean): boolean {
    return previous.source !== undefined || dirty;
}

function keepDraftUntilRefreshed(previous: Population, next: Population): Population {
    const result = next.observed.result;
    if (!result || result === previous.observed.result || result.isPerforming) return previous;
    // A failed or not-ready reply carries no usable data, so the refresh has not happened yet.
    if (next.observed.data === undefined) return { ...next, source: previous.source, awaitingLocaleReply: true };
    return { ...next, source: previous.source };
}
