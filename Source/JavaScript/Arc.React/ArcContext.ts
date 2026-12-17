// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { GetHttpHeaders, EventSourceFactory, ObservableQueryTransferMode, Globals } from '@cratis/arc';
import { QueryTransportMethod } from '@cratis/arc/queries';
import type { LocaleService, LocaleSnapshot, LocaleStore } from '@cratis/arc/localization';
import type { DependencyContainer } from 'tsyringe';
import type { ArcClientFactory } from './ArcClientFactory.js';
import type { IObservableQueryDiagnostics } from '@cratis/arc/queries';
import { IMessenger, Messenger } from '@cratis/arc/messaging';
import React from 'react';
import type { ApplicationContext } from './applicationContext/ApplicationContext.js';

/**
 * Read-only locale snapshot and actions for React consumers and library providers.
 *
 * This is the stable contract that libraries such as Cratis Components read from `ArcContext.locale`
 * (or `useLocale()`): the UI language `locale`, the `supported` list, the regional `formatLocale`,
 * the optional translators `t` and `tWithLocale`, and the actions that change them.
 */
export interface ArcLocale extends LocaleSnapshot {
    readonly setLocale: LocaleStore['setLocale'];
    readonly setLanguage?: LocaleService['setLanguage'];
    /** Sets the regional formatting locale. `undefined` follows the UI language. Absent on stores that do not support it. */
    readonly setFormatLocale?: (tag?: string) => void;
}

export interface ArcConfiguration {
    /** Current locale snapshot and actions, present only when localization is configured. */
    readonly locale?: ArcLocale;
    /** Store bound to clients created by this provider. */
    readonly localeStore?: LocaleStore;
    /** Scope for dependencies resolved inside this Arc root. */
    readonly container?: DependencyContainer;
    readonly clientFactory?: ArcClientFactory;
    /** Set by a scoped `<Arc>` root; do not set directly. */
    readonly expectedRehearsal?: () => string | undefined;
    microservice: string;
    messenger?: IMessenger;
    development?: boolean
    origin?: string;
    basePath?: string;
    apiBasePath?: string;
    httpHeadersCallback?: GetHttpHeaders;
    /**
     * Optional factory used to create the {@link EventSource} instances that back SSE
     * observable query connections. Mirrors {@link Globals.eventSourceFactory}.
     * Falls back to the global {@link EventSource} constructor when not set.
     */
    eventSourceFactory?: EventSourceFactory;
    queryTransportMethod?: QueryTransportMethod;
    /**
     * Number of hub connections maintained for observable queries.
     * When greater than one, queries are distributed across the pool round-robin.
     * Only applies when {@link queryTransportMethod} is a centralized hub transport.
     * Defaults to 1.
     */
    queryConnectionCount?: number;
    /**
     * When true, observable queries connect directly to the per-query WebSocket URL
     * instead of routing through the centralized hub endpoint.
     * Defaults to false (use the centralized hub).
     */
    queryDirectMode?: boolean;
    /**
     * Controls how observable query updates are transferred and exposed.
     * {@link ObservableQueryTransferMode.Delta} (default) computes per-update deltas;
     * {@link ObservableQueryTransferMode.Full} delivers the whole collection on every update.
     */
    observableQueryTransferMode?: ObservableQueryTransferMode;
    /**
     * How long in milliseconds to retain a query cache entry after the last subscriber
     * releases it.  Mirrors {@link Globals.queryCacheRetentionMs}.  Defaults to 30 000 ms.
     */
    queryCacheRetentionMs?: number;
    /**
     * Monotonically increasing version counter that is bumped by {@link reconnectQueries}
     * so that query hooks refetch and re-establish subscriptions. Do not set this directly.
     */
    queryVersion?: number;
    /**
     * Clears cached query results, resets subscriptions and the shared multiplexer,
     * and causes active queries to fetch fresh results.
     *
     * Call this after an authentication state change (e.g. login or logout) so that
     * new WebSocket or SSE connections are established with the updated credentials
     * (cookies, headers). This is the operation that clears cached results and connections
     * when, for example, the signed-in identity changes.
     */
    reconnectQueries?: () => void;
    /**
     * Diagnostics service that exposes live snapshots of observable query state.
     * Consumers can call {@link IObservableQueryDiagnostics.getSnapshot} to retrieve
     * a point-in-time view, or {@link IObservableQueryDiagnostics.subscribe} to be
     * notified whenever a new snapshot is produced.
     */
    observableQueryDiagnostics?: IObservableQueryDiagnostics;
    /**
     * The application context store holding what the user is looking at: focused slice location, active
     * slices, screen, open dialogs and host contributions. Read it with `useApplicationContext()`, or use its
     * `subscribe` and `getSnapshot` from code outside React.
     */
    applicationContext?: ApplicationContext;
    /**
     * When true, `<Slice>` and slice folder boundaries render a `display: contents` element carrying
     * `data-cratis-module`, `data-cratis-feature` and `data-cratis-slice`. Defaults to false.
     */
    sliceMarkers?: boolean;
}

export const ArcContext = React.createContext<ArcConfiguration>({
    microservice: Globals.microservice,
    messenger: new Messenger(),
    development: false,
    origin: '',
    basePath: '',
    apiBasePath: '',
    httpHeadersCallback: () => ({}),
    queryTransportMethod: QueryTransportMethod.ServerSentEvents,
    queryConnectionCount: 1,
    queryDirectMode: false,
    observableQueryTransferMode: ObservableQueryTransferMode.Delta,
    queryCacheRetentionMs: 30_000,
    queryVersion: 0,
    reconnectQueries: () => { /* no-op until Arc provider initializes */ },
});
