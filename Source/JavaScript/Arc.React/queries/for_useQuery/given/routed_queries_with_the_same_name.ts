// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { QueryFor } from '@cratis/arc/queries';
import { ParameterDescriptor } from '@cratis/arc/reflection';
import { a_shared_query_instance_cache } from './a_shared_query_instance_cache.js';

export interface RoutedResult {
    id: string;
    name: string;
}

/**
 * Creates a query constructor for a route whose runtime name is the given one - the way minified or anonymous classes
 * end up sharing a name.
 * @param route The route the query requests.
 * @param name The runtime name of the constructor.
 * @returns The query constructor.
 */
export function createRoutedQuery(route: string, name: string): new () => QueryFor<RoutedResult[]> {
    const RoutedQuery = class extends QueryFor<RoutedResult[]> {
        readonly route = route;
        readonly parameterDescriptors: ParameterDescriptor[] = [];
        defaultValue: RoutedResult[] = [];

        get requiredRequestParameters(): string[] {
            return [];
        }

        constructor() {
            super(Object, true);
        }
    };
    Object.defineProperty(RoutedQuery, 'name', { value: name, configurable: true });
    return RoutedQuery;
}

/**
 * Two query constructors with the same name and different routes, whose requests are answered by hand.
 */
export class routed_queries_with_the_same_name extends a_shared_query_instance_cache {
    readonly first = createRoutedQuery('/first', 'a');
    readonly second = createRoutedQuery('/second', 'a');
    requests: { url: string; resolve: (response: Response) => void }[] = [];

    establish(): void {
        super.establish();
        this.requests = [];
        this.fetchStub.callsFake((url: URL) => new Promise<Response>(resolve => {
            this.requests.push({ url: url.toString(), resolve });
        }));
    }

    requestsFor(route: string): number {
        return this.requests.filter(request => new URL(request.url).pathname.endsWith(route)).length;
    }

    answer(route: string, data: RoutedResult[]): void {
        this.requests.filter(request => new URL(request.url).pathname.endsWith(route)).forEach(request => request.resolve(this.successfulResponseWith(data)));
    }
}
