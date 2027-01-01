// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { GetHttpHeaders } from './GetHttpHeaders.js';
import type { LocaleStore } from './localization/index.js';
import type { EventSourceFactory } from './EventSourceFactory.js';
import type { ObservableQueryTransferMode } from './Globals.js';
import type { QueryTransportMethod } from './queries/QueryTransportMethod.js';

/** Per-scope settings for live query connections. */
export interface ObservableQueryRequestOptions {
    readonly queryTransportMethod: QueryTransportMethod;
    readonly queryConnectionCount: number;
    readonly queryDirectMode: boolean;
    /** Overrides the global opt-in to single-request hub SSE subscriptions for this client. */
    readonly querySingleRequestSubscribe?: boolean;
    /** Overrides the global opt-in to a hub SSE stream that carries its own subscriptions for this client. */
    readonly queryStreamCarriesSubscriptions?: boolean;
    readonly observableQueryTransferMode: ObservableQueryTransferMode;
    readonly eventSourceFactory?: EventSourceFactory;
}

/** Request defaults scoped to an Arc client instead of inherited from Globals. */
export interface RequestDefaults {
    readonly locale?: LocaleStore;
    readonly httpHeadersCallback?: GetHttpHeaders;
    readonly observableQuery?: ObservableQueryRequestOptions;
    /**
     * This scope's loaded rehearsal, sent as `x-cratis-expected-rehearsal` instead of Globals.expectedRehearsal.
     * Returns undefined until that identity has loaded, in which case no expectation is sent.
     */
    readonly expectedRehearsal?: () => string | undefined;
}
