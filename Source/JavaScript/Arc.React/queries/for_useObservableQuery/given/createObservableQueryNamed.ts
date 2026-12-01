// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ObservableQueryFor } from '@cratis/arc/queries';
import { ParameterDescriptor } from '@cratis/arc/reflection';

/**
 * Creates an observable query constructor for a route whose generated name is the given one - the way two
 * constructors end up sharing a name.
 * @param route The route the query subscribes to.
 * @param queryName The generated name of the query.
 * @returns The query constructor.
 */
export function createObservableQueryNamed(route: string, queryName: string): new () => ObservableQueryFor<string[]> {
    return class extends ObservableQueryFor<string[]> {
        readonly route = route;
        readonly queryName = queryName;
        readonly parameterDescriptors: ParameterDescriptor[] = [];
        readonly requiredRequestParameters: string[] = [];
        readonly defaultValue: string[] = [];

        constructor() {
            super(String, true);
        }
    };
}
