// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ObservableQueryTransferMode, type GetHttpHeaders, type ICanBeConfigured, type RequestDefaults } from '@cratis/arc';
import type { Constructor } from '@cratis/fundamentals';
import type { ArcConfiguration } from './ArcContext.js';
import { QueryTransportMethod } from '@cratis/arc/queries';

/** Creates or configures transport clients outside React hooks, using the owning Arc root. */
export class ArcClientFactory {
    constructor(
        private readonly configuration: () => ArcConfiguration,
        private readonly expectedRehearsal?: () => string | undefined,
    ) {}

    create<T extends ICanBeConfigured>(type: Constructor<T>): T {
        return this.configure(new type());
    }

    configure<T extends ICanBeConfigured>(client: T): T {
        const arc = this.configuration();
        client.setMicroservice(arc.microservice);
        client.setApiBasePath(arc.apiBasePath ?? '');
        client.setOrigin(arc.origin ?? '');
        configureClientDefaults(client, this.defaults);
        return client;
    }

    /** Dynamic defaults are shared by clients created during earlier renders. */
    get defaults(): RequestDefaults {
        const configuration = this.configuration;
        return {
            get locale() { return configuration().localeStore; },
            httpHeadersCallback: () => configuration().httpHeadersCallback?.() ?? {},
            get observableQuery() { return observableQueryOptions(configuration()); },
            expectedRehearsal: this.expectedRehearsal,
        };
    }
}

export function observableQueryOptions(arc: ArcConfiguration): RequestDefaults['observableQuery'] {
    return arc.localeStore ? {
        queryTransportMethod: arc.queryTransportMethod ?? QueryTransportMethod.ServerSentEvents,
        queryConnectionCount: arc.queryConnectionCount ?? 1,
        queryDirectMode: arc.queryDirectMode ?? false,
        observableQueryTransferMode: arc.observableQueryTransferMode ?? ObservableQueryTransferMode.Delta,
        eventSourceFactory: arc.eventSourceFactory,
    } : undefined;
}

export function scopedHeaders(defaults: RequestDefaults): GetHttpHeaders {
    return () => {
        const headers = new Headers(defaults.httpHeadersCallback?.());
        const locale = defaults.locale?.getSnapshot().locale;
        if (locale && !headers.has('Accept-Language')) headers.set('Accept-Language', locale);
        return headers;
    };
}

export function configureClientDefaults(client: ICanBeConfigured, defaults: RequestDefaults): void {
    if (client.setRequestDefaults) client.setRequestDefaults(defaults);
    else client.setHttpHeadersCallback(defaults.locale ? scopedHeaders(defaults) : defaults.httpHeadersCallback ?? (() => ({})));
}
