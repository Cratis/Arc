// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createContext } from 'react';
import type { GetHttpHeaders, ICanBeConfigured } from '@cratis/arc';
import type { ArcConfiguration } from './ArcContext.js';
import { configureClientDefaults, observableQueryOptions } from './ArcClientFactory.js';

/** Stable access to the provider callback for long-lived observable subscriptions. */
export const ObservableQueryHeadersContext = createContext<GetHttpHeaders | undefined>(undefined);

/** Scopes Arc clients without requiring existing custom query implementations to add a method. */
export function configureRequestDefaults(client: ICanBeConfigured, arc: ArcConfiguration, httpHeadersCallback = arc.httpHeadersCallback): void {
    configureClientDefaults(client, {
        locale: arc.localeStore,
        httpHeadersCallback,
        observableQuery: observableQueryOptions(arc),
        expectedRehearsal: arc.expectedRehearsal,
    });
}
