// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Constructor } from '@cratis/fundamentals';
import { IQueryProvider } from './IQueryProvider.js';
import { IQuery } from './IQuery.js';
import { GetHttpHeaders } from '../GetHttpHeaders.js';

/**
 * Represents an implementation of {@link IQueryProvider}
 */
export class QueryProvider implements IQueryProvider {

    /** Configures each query with the defaults of its owning scope. */
    constructor(configure: (query: IQuery) => void);
    /** Initializes a provider with fixed request settings. */
    constructor(microservice: string, apiBasePath: string, origin: string, httpHeadersCallback: GetHttpHeaders);
    constructor(
        private readonly _microserviceOrConfigure: string | ((query: IQuery) => void),
        private readonly _apiBasePath = '',
        private readonly _origin = '',
        private readonly _httpHeadersCallback: GetHttpHeaders = () => ({})) { }

    /** @inheritdoc */
    get<T extends IQuery>(queryType: Constructor<T>): T {
        const query = new queryType();
        if (typeof this._microserviceOrConfigure === 'function') {
            this._microserviceOrConfigure(query);
            return query;
        }
        query.setMicroservice(this._microserviceOrConfigure);
        query.setApiBasePath(this._apiBasePath);
        query.setOrigin(this._origin);
        query.setHttpHeadersCallback(this._httpHeadersCallback);
        return query;
    }
}
