// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { useState, useEffect, useContext, useRef } from 'react';
import { Constructor } from '@cratis/fundamentals';
import { IIdentity } from '@cratis/arc/identity';
import { IdentityProvider as RootIdentityProvider, type ScopedIdentityProvider } from '@cratis/arc/identity';
import { GetHttpHeaders } from '@cratis/arc';
import { ArcContext } from '../ArcContext.js';
import { BrowserNavigation } from './BrowserNavigation.js';

const defaultIdentityContext: IIdentity = {
    id: '',
    name: '',
    roles: [],
    details: {},
    isSet: false,
    isInRole: () => false,
    refresh: () => {
        return new Promise((resolve, reject) => {
            reject('Not implemented');
        });
    }
};

type IdentityContextValue = {
    identity: IIdentity;
    detailsConstructor?: Constructor;

    /**
     * Whether the identity is still being resolved.
     *
     * Optional here, and required on {@link IIdentityContext}, on purpose. This shape reaches consumers
     * through the exported context, so anything a test harness or a Storybook decorator builds by hand
     * would stop compiling if the field were required - while a consumer reading the identity should
     * never have to answer "and what if it is absent?". {@link useIdentity} bridges the two.
     *
     * Absent reads as resolved, which is the safe direction: a gate seeing a hand-built context denies
     * rather than admits.
     */
    isLoading?: boolean;
    clearIdentity: () => void;
};

const defaultContextValue: IdentityContextValue = {
    identity: defaultIdentityContext,
    isLoading: false,
    clearIdentity: () => { /* no-op until provider initializes */ },
};

export const IdentityProviderContext = React.createContext<IdentityContextValue>(defaultContextValue);

export interface IdentityProviderProps {
    children?: React.JSX.Element | React.JSX.Element[],
    httpHeadersCallback?: GetHttpHeaders,
    detailsType?: Constructor;
    /** A provider with request defaults and cache owned by this Arc root. */
    provider?: ScopedIdentityProvider;
    /** Whether renders configure the legacy global provider. */
    configureGlobalFallback?: boolean;
}

export const IdentityProvider = (props: IdentityProviderProps) => {
    const arc = useContext(ArcContext);

    // Keep the root identity provider's settings in sync on every render
    // so that identity.refresh() always uses the latest callback and paths.
    const provider = props.provider ?? RootIdentityProvider;
    if (props.configureGlobalFallback !== false) {
        RootIdentityProvider.setHttpHeadersCallback(props.httpHeadersCallback ?? (() => ({})));
        RootIdentityProvider.setApiBasePath(arc.apiBasePath ?? '');
        RootIdentityProvider.setOrigin(arc.origin ?? '');
    }

    // Every identity request re-enters loading, not just the first one. Until the answer arrives the
    // identity in state is the previous one - or an unset one - and reporting that as settled is what
    // makes a signed-in user flash the signed-out UI for the length of the round-trip. Returning the
    // current state unchanged when it is already loading lets React bail out of the re-render, so
    // this can be called on every request without a render loop.
    const beginLoading = (): void => {
        setIdentityState(current => current.isLoading ? current : { ...current, isLoading: true });
    };

    // A request that is over - however it ended - must never leave consumers stranded in their
    // loading state for the rest of the session.
    const stopLoading = (): void => {
        setIdentityState(current => current.isLoading ? { ...current, isLoading: false } : current);
    };

    const fetchIdentity = (): Promise<IIdentity> => {
        beginLoading();
        return provider.getCurrent(props.detailsType).then(identity => {
            const wrappedIdentity = wrapRefresh(identity);
            setIdentityState({
                identity: wrappedIdentity,
                detailsConstructor: props.detailsType,
                isLoading: false
            });
            return wrappedIdentity;
        });
    };

    const clearIdentity = (): void => {
        provider.clearCache();
        setIdentityState({
            identity: wrapRefresh(initialIdentity),
            detailsConstructor: props.detailsType,
            isLoading: false
        });
    };

    const wrapRefresh = (identity: IIdentity): IIdentity => {
        const originalRefresh = identity.refresh.bind(identity);
        const wasSignedIn = identity.isSet;
        return {
            ...identity,
            refresh: () => {
                return new Promise<IIdentity>((resolve, reject) => {
                    beginLoading();
                    originalRefresh().then(newIdentity => {
                        const wrappedIdentity = wrapRefresh(newIdentity);
                        setIdentityState({
                            identity: wrappedIdentity,
                            detailsConstructor: props.detailsType,
                            isLoading: false
                        });

                        if (wasSignedIn && !newIdentity.isSet) {
                            // The session that was signed in when this identity was resolved has ended
                            // server-side - the ticket expired, or the tenant/authorization it depended
                            // on was revoked. Settling into an unset identity here would leave the tab
                            // showing a stuck "not signed in" state that nothing in it can act on: every
                            // command keeps failing silently and the observable connections opened while
                            // still authenticated keep streaming stale data. A full reload sends the
                            // browser through an ordinary top-level navigation instead, which AuthProxy
                            // already answers correctly by redirecting to sign in. The promise still
                            // settles normally - the reload is a side effect, not a replacement for it -
                            // so nothing awaiting this refresh is left hanging in the moment before the
                            // navigation actually tears the page down.
                            BrowserNavigation.reload();
                        }

                        resolve(wrappedIdentity);
                    }).catch(error => {
                        // The identity that is still in state is the one from before the refresh, and it
                        // is now suspect - the server could not confirm it. Settling the question is all
                        // this can do; the caller decides what a failed refresh means for the session.
                        stopLoading();
                        reject(error);
                    });
                });
            }
        };
    };

    const initialIdentity: IIdentity = {
        id: '',
        name: '',
        roles: [],
        details: {},
        isSet: false,
        isInRole: () => false,
        refresh: () => fetchIdentity()
    };

    // Seeded as loading: the first fetch has not answered yet, and until it does an unset identity
    // must not be reported as anonymous - see IIdentityContext.isLoading.
    const [identityState, setIdentityState] = useState<{ identity: IIdentity; detailsConstructor?: Constructor; isLoading: boolean }>({
        identity: wrapRefresh(initialIdentity),
        detailsConstructor: props.detailsType,
        isLoading: true,
    });

    // A switch of rehearsal changes what every query sees, so the observable queries opened in the old one are
    // reconnected. The first identity is not a switch: the queries were opened in the rehearsal it reports.
    const rehearsal = identityState.identity.isSet ? identityState.identity.rehearsal ?? null : undefined;
    const previousRehearsal = useRef<string | null | undefined>(undefined);
    useEffect(() => {
        if (rehearsal === undefined) return;
        if (previousRehearsal.current !== undefined && previousRehearsal.current !== rehearsal) {
            arc.reconnectQueries?.();
        }
        previousRehearsal.current = rehearsal;
    }, [rehearsal]);

    useEffect(() => {
        fetchIdentity().catch(error => {
            console.error('Failed to fetch initial identity:', error);
            // A failed fetch still settles the question - the identity is not going to arrive.
            stopLoading();
        });
    }, []);

    const contextValue: IdentityContextValue = {
        ...identityState,
        clearIdentity,
    };

    return (
        <IdentityProviderContext.Provider value={contextValue}>
            {props.children}
        </IdentityProviderContext.Provider>
    );
};
