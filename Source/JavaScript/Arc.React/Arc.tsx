// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandScope } from './commands/index.js';
import { IdentityProvider } from './identity/index.js';
import { AvailabilityProvider } from './availability/AvailabilityProvider.js';
import { Bindings } from './Bindings.js';
import { ArcConfiguration, ArcContext } from './ArcContext.js';
import { ArcNestingContext } from './ArcNesting.js';
import { Constructor } from '@cratis/fundamentals';
import { GetHttpHeaders, EventSourceFactory, Globals, ObservableQueryTransferMode } from '@cratis/arc';
import { QueryTransportMethod, ObservableQueryDiagnostics, getSharedMultiplexer } from '@cratis/arc/queries';
import { Messenger } from '@cratis/arc/messaging';
import { QueryInstanceCacheContext } from './queries/QueryInstanceCacheContext.js';
import { getQueryGeneration, reconnectQueries, ReconnectableQueryCache, retainQueryTransport, subscribeToQueryGeneration } from './queries/ReconnectableQueryCache.js';
import { MessengerScopeContext } from './messaging/MessengerScopeContext.js';
import { SliceScope } from './slices/SliceScope.js';
import { SliceScopeContext } from './slices/SliceScopeContext.js';
import { ApplicationContext } from './applicationContext/ApplicationContext.js';
import type { LocaleOptions, LocaleStore } from '@cratis/arc/localization';
import { useArcRootLocale } from './localization/useArcRootLocale.js';
import { ObservableQueryHeadersContext } from './configureRequestDefaults.js';
import { createArcScope } from './createArcScope.js';
import type React from 'react';
import { useRef, useCallback, useContext, useEffect, useInsertionEffect, useMemo, useState, useSyncExternalStore } from 'react';

/**
 * Properties for the Arc context component.
 */
export interface ArcProps {
    children?: React.ReactNode;
    /** Opts this Arc root into localization. Pass a store to share it with non-React code. */
    locale?: LocaleStore | LocaleOptions;
    microservice?: string;
    development?: boolean;
    origin?: string;
    /**
     * @deprecated This prop does not configure routing or API requests. Use apiBasePath for
     * Arc requests and your application's router basename for client-side routes.
     * The value remains available in ArcContext for compatibility.
     */
    basePath?: string;
    apiBasePath?: string;
    httpHeadersCallback?: GetHttpHeaders;
    /**
     * Optional constructor for the identity's application-specific details type, enabling type-safe
     * deserialization of {@link IIdentity.details} for every consumer that reads it - both
     * `useIdentity()` (with no argument) and, indirectly, any `useIdentity(type)` call that passes
     * this same type.
     *
     * Must be a stable, module-level class carrying `@field` decorators for every property that
     * should be populated - an inline/anonymous class, or one with no `@field` decorators, cannot be
     * deserialized into and the raw payload is passed through instead (with a console warning).
     */
    detailsType?: Constructor;
    /**
     * Optional factory used to create the {@link EventSource} instances that back SSE
     * observable query connections. Falls back to the global {@link EventSource}
     * constructor when not set — override it to supply a custom SSE client (e.g. a
     * native implementation on React Native, where the global constructor is unavailable).
     */
    eventSourceFactory?: EventSourceFactory;
    /**
     * The transport method used for observable query subscriptions.
     * Defaults to {@link QueryTransportMethod.ServerSentEvents}.
     */
    queryTransportMethod?: QueryTransportMethod;
    /**
     * Number of hub connections maintained for observable queries.
     * When greater than one, queries are distributed across the pool round-robin.
     * Only applies when {@link ArcProps.queryTransportMethod} is a centralized hub transport.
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
     * {@link ObservableQueryTransferMode.Delta} (default) computes per-update deltas for
     * use with the {@code useChangeStream} hook. {@link ObservableQueryTransferMode.Full}
     * delivers the whole collection on every update.
     */
    observableQueryTransferMode?: ObservableQueryTransferMode;
    /**
     * How long in milliseconds to retain a query cache entry after the last subscriber
     * releases it before evicting the subscription and cached data.
     *
     * A non-zero value lets users navigate away and back quickly without seeing a loading
     * flash — cached data is shown immediately while the fresh subscription re-establishes
     * in the background.  Defaults to {@link Globals.queryCacheRetentionMs} (30 000 ms).
     * Set to 0 to restore immediate eviction.
     */
    queryCacheRetentionMs?: number;
    /**
     * Opt in to marking slice boundaries in the DOM. When true, `<Slice>` and slice folder boundaries render a
     * `display: contents` element with `data-cratis-module`, `data-cratis-feature` and `data-cratis-slice`.
     * Defaults to false, which renders nothing extra.
     */
    sliceMarkers?: boolean;
    /**
     * Optional application context store to use, so code outside React can create it up front and subscribe
     * to it. Created by `<Arc>` when not given.
     */
    applicationContext?: ApplicationContext;
    /**
     * Opt in to availability: Arc observes what the server reports as not available and keeps it current, so
     * `useAvailability`, `useIsAvailable`, `RequireAvailable` and `useAvailableItems` work without a separate provider.
     * Leave it off for a host that does not use availability; then everything is available and the server is not asked.
     * Defaults to false.
     */
    availability?: boolean;
}

/**
 * Arc context component.
 * @param props Props for configuring Arc
 */
export const Arc = (props: ArcProps) => {
    const messenger = useRef(new Messenger());
    const [sliceScope] = useState(() => new SliceScope());
    const [ownApplicationContext] = useState(() => new ApplicationContext());
    const applicationContext = props.applicationContext ?? ownApplicationContext;

    // The cache is application-scoped — create once per Arc mount.
    // Dispose is always deferred so React StrictMode re-mounts in any build environment
    // can cancel it — preventing the synthetic unmount from destroying entries that child
    // effects are about to re-acquire.
    const [queryCache] = useState(() => new ReconnectableQueryCache(props.queryCacheRetentionMs ?? Globals.queryCacheRetentionMs));
    const { locale, store } = useArcRootLocale(props.locale, queryCache);
    const queryVersion = useSyncExternalStore(subscribeToQueryGeneration, getQueryGeneration, getQueryGeneration);
    const queryHeaders = useRef(props.httpHeadersCallback);
    useInsertionEffect(() => { queryHeaders.current = props.httpHeadersCallback; }, [props.httpHeadersCallback]);
    const getQueryHeaders = useCallback(() => queryHeaders.current?.() ?? {}, []);

    const observableQueryDiagnostics = useRef(new ObservableQueryDiagnostics(
        queryCache,
        () => getSharedMultiplexer(),
        () => ({
            queryTransportMethod: props.queryTransportMethod ?? QueryTransportMethod.ServerSentEvents,
            queryDirectMode: props.queryDirectMode ?? false,
        }),
    ));

    const configuration: ArcConfiguration = {
        locale,
        localeStore: store,
        microservice: props.microservice ?? '',
        messenger: messenger.current,
        development: props.development ?? false,
        origin: props.origin ?? '',
        basePath: props.basePath ?? '',
        apiBasePath: props.apiBasePath ?? '',
        httpHeadersCallback: props.httpHeadersCallback,
        eventSourceFactory: props.eventSourceFactory,
        queryTransportMethod: props.queryTransportMethod ?? QueryTransportMethod.ServerSentEvents,
        queryConnectionCount: props.queryConnectionCount ?? 1,
        queryDirectMode: props.queryDirectMode ?? false,
        observableQueryTransferMode: props.observableQueryTransferMode ?? ObservableQueryTransferMode.Delta,
        queryCacheRetentionMs: props.queryCacheRetentionMs ?? Globals.queryCacheRetentionMs,
        queryVersion,
        reconnectQueries,
        observableQueryDiagnostics: observableQueryDiagnostics.current,
        applicationContext,
        sliceMarkers: props.sliceMarkers ?? false,
    };

    const committedConfiguration = useRef(configuration);
    useInsertionEffect(() => { committedConfiguration.current = configuration; }, [configuration]);
    const scoped = store !== undefined;
    const scope = useMemo(() => scoped ? createArcScope(() => committedConfiguration.current) : undefined, [scoped]);
    const nested = useContext(ArcNestingContext);
    const configureGlobalFallback = !nested && initializeGlobalFallback(configuration);
    useInsertionEffect(() => () => { void scope?.container.dispose(); }, [scope]);

    useEffect(() => applicationContext.registerScope(sliceScope), [applicationContext, sliceScope]);

    // Insertion effects are not replayed by StrictMode.
    useInsertionEffect(() => retainQueryTransport(queryCache), [queryCache]);

    useEffect(() => {
        queryCache.cancelPendingDispose();
        return () => {
            // Always defer so React StrictMode re-mounts in any build environment can
            // cancel the dispose before the timeout fires.
            queryCache.deferDispose();
        };
    }, [queryCache]);

    return (
        <ArcNestingContext.Provider value={true}>
            <ObservableQueryHeadersContext.Provider value={getQueryHeaders}>
                <ArcContext.Provider value={{
                    ...configuration,
                    container: scope?.container,
                    clientFactory: scope?.clientFactory,
                    expectedRehearsal: scope?.expectedRehearsal,
                }}>
                    <MessengerScopeContext.Provider value={configuration.messenger}>
                        <QueryInstanceCacheContext.Provider value={queryCache}>
                            <IdentityProvider
                                httpHeadersCallback={props.httpHeadersCallback}
                                detailsType={props.detailsType}
                                provider={scope?.identity}
                                configureGlobalFallback={configureGlobalFallback}
                            >
                                <CommandScope>
                                    <SliceScopeContext.Provider value={sliceScope}>
                                        {props.availability ? <AvailabilityProvider>{props.children}</AvailabilityProvider> : props.children}
                                    </SliceScopeContext.Provider>
                                </CommandScope>
                            </IdentityProvider>
                        </QueryInstanceCacheContext.Provider>
                    </MessengerScopeContext.Provider>
                </ArcContext.Provider>
            </ObservableQueryHeadersContext.Provider>
        </ArcNestingContext.Provider>);
};

function initializeGlobalFallback(configuration: ArcConfiguration): boolean {
    if (configuration.localeStore) {
        if (typeof window === 'undefined' || configuration.localeStore.requestScoped) return false;
    }
    Bindings.initialize(
        configuration.microservice,
        configuration.apiBasePath,
        configuration.origin,
        configuration.httpHeadersCallback,
        configuration.queryTransportMethod,
        configuration.queryConnectionCount,
        configuration.queryDirectMode,
        configuration.observableQueryTransferMode,
        configuration.eventSourceFactory);
    return true;
}
