// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { container } from 'tsyringe';
import type { Constructor } from '@cratis/fundamentals';
import { IQueryProvider, QueryProvider } from '@cratis/arc/queries';
import { createScopedIdentityProvider, IIdentityProvider, IdentityProvider } from '@cratis/arc/identity';
import { LocaleService } from '@cratis/arc/localization';
import type { ArcConfiguration } from './ArcContext.js';
import { ArcClientFactory, scopedHeaders } from './ArcClientFactory.js';
import { WellKnownBindings } from './WellKnownBindings.js';

export function createArcScope(configuration: () => ArcConfiguration) {
    const scope = container.createChildContainer();
    const expectedRehearsal = (): string | undefined => identity.expectedRehearsal;
    const clientFactory = new ArcClientFactory(configuration, expectedRehearsal);
    const headers = scopedHeaders(clientFactory.defaults);
    const identity = createScopedIdentityProvider(() => ({
        origin: configuration().origin ?? '',
        apiBasePath: configuration().apiBasePath ?? '',
        headers,
    }));
    scope.register(WellKnownBindings.microservice, { useFactory: () => configuration().microservice });
    scope.registerInstance(ArcClientFactory, clientFactory);
    scope.registerInstance(LocaleService, new LocaleService(() => configuration().localeStore));
    scope.registerInstance(IIdentityProvider as Constructor<IIdentityProvider>, identity);
    scope.registerInstance(IdentityProvider, identity);
    const queries = new QueryProvider(query => clientFactory.configure(query));
    scope.registerInstance(IQueryProvider as Constructor<IQueryProvider>, queries);
    scope.registerInstance(QueryProvider, queries);
    return { container: scope, clientFactory, identity, expectedRehearsal };
}
