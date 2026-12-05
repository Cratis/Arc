// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { buildHttpHeaders, jsonRequestHeaders } from '../buildHttpHeaders.js';
import type { RequestDefaults } from '../RequestDefaults.js';
import type { IObservableQueryFor, OnNextResult } from './IObservableQueryFor.js';
import { ObservableQuerySubscription } from './ObservableQuerySubscription.js';
import { ValidateRequestArguments } from './ValidateRequestArguments.js';
import type { QueryValidator } from './QueryValidator.js';
import type { IObservableQueryConnection } from './IObservableQueryConnection.js';
import { NullObservableQueryConnection } from './NullObservableQueryConnection.js';
import { PollingOptions } from './PollingOptions.js';
import { createObservableQueryConnection, connectsToQueryRoute } from './ObservableQueryConnectionFactory.js';
import type { Constructor } from '@cratis/fundamentals';
import { deserializeQueryModel, deserializeQueryModels } from './deserializeQueryModel.js';
import { readMappedFailureFeedback, readMessageArguments, readMessageId } from '../resultFeedback.js';
import { QueryResult } from './QueryResult.js';
import { Sorting } from './Sorting.js';
import { Paging } from './Paging.js';
import { SortDirection } from './SortDirection.js';
import { Globals } from '../Globals.js';
import { UrlHelpers } from '../UrlHelpers.js';
import type { GetHttpHeaders } from '../GetHttpHeaders.js';
import type { ParameterDescriptor } from '../reflection/ParameterDescriptor.js';
import { ParametersHelper } from '../reflection/ParametersHelper.js';
import { SliceLocation } from '../reflection/SliceLocation.js';
import type { QueryHttpMethod } from './QueryHttpMethod.js';
import { executeQueryHttpRequest } from './QueryHttpRequest.js';
import { QueryTransportMethod } from './QueryTransportMethod.js';
import { LocaleQueryConnection } from './LocaleQueryConnection.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/**
 * Represents an implementation of {@link IQueryFor}.
 * @template TDataType Type of data returned by the query.
 */
export abstract class ObservableQueryFor<
    TDataType,
    TParameters = object,
> implements IObservableQueryFor<TDataType, TParameters> {
    /**
     * Gets the {@link SliceLocation} of the query. Generated proxies override it with the location resolved from the backend namespace.
     */
    static readonly sliceLocation: SliceLocation = SliceLocation.empty;

    private _microservice: string;
    private _apiBasePath: string;
    private _origin: string;
    private _connection?: IObservableQueryConnection<TDataType>;
    private _httpHeadersCallback?: GetHttpHeaders;
    private _requestDefaults?: RequestDefaults;
    private _httpMethod?: QueryHttpMethod;
    private _pollingOptions?: Partial<PollingOptions>;

    abstract readonly route: string;
    abstract readonly defaultValue: TDataType;
    readonly roles: string[] = [];
    readonly validation?: QueryValidator<any>;
    /** Backend fully-qualified query name used when subscribing via the SSE hub. Overridden in generated proxies. */
    readonly queryName?: string;
    abstract readonly parameterDescriptors: ParameterDescriptor[];
    abstract get requiredRequestParameters(): string[];
    sorting: Sorting;
    paging: Paging;

    /**
     * Initializes a new instance of the {@link ObservableQueryFor<,>}} class.
     * @param modelType Type of model, if an enumerable, this is the instance type.
     * @param enumerable Whether or not it is an enumerable.
     */
    constructor(
        readonly modelType: Constructor,
        readonly enumerable: boolean,
    ) {
        this.sorting = Sorting.none;
        this.paging = Paging.noPaging;
        this._microservice = Globals.microservice ?? '';
        this._apiBasePath = Globals.apiBasePath ?? '';
        this._origin = Globals.origin ?? '';
    }

    /**
     * Disposes the query.
     */
    dispose() {
        this._connection?.disconnect();
    }

    /** @inheritdoc */
    setMicroservice(microservice: string) {
        this._microservice = microservice;
    }

    /** @inheritdoc */
    setApiBasePath(apiBasePath: string): void {
        this._apiBasePath = apiBasePath;
    }

    /** @inheritdoc */
    setOrigin(origin: string): void {
        this._origin = origin;
    }

    /** @inheritdoc */
    setHttpHeadersCallback(callback: GetHttpHeaders): void {
        this._httpHeadersCallback = callback;
    }

    /** @inheritdoc */
    setRequestDefaults(defaults: RequestDefaults): void {
        this._requestDefaults = defaults;
    }

    /**
     * Overrides {@link Globals.queryPollingOptions} for this query instance on its next subscription.
     * @param options The polling timing overrides to apply on the next subscribe.
     */
    setPollingOptions(options: Partial<PollingOptions>): void {
        this._pollingOptions = options;
    }

    /** @inheritdoc */
    setHttpMethod(method: QueryHttpMethod): void {
        this._httpMethod = method;
    }

    /** @inheritdoc */
    subscribe(
        callback: OnNextResult<QueryResult<TDataType>>,
        args?: TParameters,
    ): ObservableQuerySubscription<TDataType> {
        if (this._connection) {
            this._connection.disconnect();
        }

        const locale = (this._requestDefaults ?? Globals).locale;
        this._connection = locale
            ? new LocaleQueryConnection(locale, () => this.createConnection(args))
            : this.createConnection(args);

        // Descriptor-backed instance properties provide defaults; fresh args passed to subscribe()
        // must take precedence over any stale instance property values. Spread parameterValues
        // first so that the caller-supplied args can override them.
        //
        // In direct mode or polling the route arguments are already embedded in the URL path, so only
        // the unused (non-route) parameters are appended as additional query arguments.
        // In multiplexed mode ALL arguments — including route-derived ones — must be included
        // in the subscribe payload so the server can execute the query correctly.
        const parameterValues = ParametersHelper.collectParameterValues(this);
        const { unusedParameters } = UrlHelpers.replaceRouteParameters(
            this.route,
            args as object,
        );
        const connectionQueryArguments: any = {
            ...parameterValues,
            ...(connectsToQueryRoute(this._requestDefaults) ? unusedParameters : (args as object) || {}),
            ...this.buildQueryArguments(),
        };

        // The stream locale is transport metadata, not a query argument.
        if (locale && this.usesStreamTransport()) delete connectionQueryArguments._cratisUiCulture;

        const subscriber = new ObservableQuerySubscription(this._connection);
        this._connection.connect((data) => {
            const result: any = data;
            try {
                // Observable transports deliver structural query-result envelopes directly instead of
                // constructing QueryResult. Servers predating readiness therefore omit the member;
                // those results are complete by definition and must be normalized before subscribers
                // observe them. Preserve an explicit false transient state from newer servers.
                result.isReady ??= true;
                if (result.feedback !== undefined) result.feedback = readMappedFailureFeedback(result);
                if (Array.isArray(result.validationResults) && result.validationResults.some(failure => failure?.messageId !== undefined)) {
                    result.validationResults = result.validationResults.map(failure => {
                        if (failure?.messageId === undefined) return failure;
                        const messageId = readMessageId(failure.messageId);
                        return { ...failure, messageId, messageArguments: messageId ? readMessageArguments(failure.messageArguments) : failure.messageArguments };
                    });
                }
                this.deserializeResult(result);
                callback(result);
            } catch (ex) {
                console.log(ex);
            }
        }, connectionQueryArguments);
        return subscriber;
    }

    private usesStreamTransport(): boolean {
        return (this._requestDefaults?.observableQuery ?? Globals).queryTransportMethod !== QueryTransportMethod.Polling;
    }

    private createConnection(args?: TParameters): IObservableQueryConnection<TDataType> {
        const clientValidationErrors =
            this.validation?.validate((args as object) || {}) || [];
        if (clientValidationErrors.length > 0) {
            // Serve the failure through the connection rather than throwing, so a subscriber sees an invalid result
            // on its normal callback path instead of the empty result an unestablished connection would emit.
            return new NullObservableQueryConnection(
                this.defaultValue,
                QueryResult.validationFailed(clientValidationErrors, this),
            );
        }

        if (!this.validateArguments(args)) {
            return new NullObservableQueryConnection(this.defaultValue);
        }

        return createObservableQueryConnection({
            route: this.route,
            queryName: this.queryName ?? this.constructor.name,
            origin: this._origin,
            apiBasePath: this._apiBasePath,
            microservice: this._microservice,
            args: args as object,
            httpHeadersCallback: () => this._httpHeadersCallback?.() ?? {},
            requestDefaults: this._requestDefaults,
            pollingOptions: this._pollingOptions,
        });
    }

    /** @inheritdoc */
    async perform(args?: TParameters): Promise<QueryResult<TDataType>> {
        const noSuccess = {
            ...QueryResult.noSuccess,
            ...{ data: this.defaultValue },
        } as QueryResult<TDataType>;

        const clientValidationErrors =
            this.validation?.validate((args as object) || {}) || [];
        if (clientValidationErrors.length > 0) {
            return QueryResult.validationFailed(clientValidationErrors, this);
        }

        if (!this.validateArguments(args)) {
            return new Promise<QueryResult<TDataType>>((resolve) => {
                resolve(noSuccess);
            });
        }

        // Collect parameter values from parameterDescriptors that are set
        const parameterValues = ParametersHelper.collectParameterValues(this);

        const headers = buildHttpHeaders(this._requestDefaults, this._httpHeadersCallback, jsonRequestHeaders(this._microservice));

        const response = await executeQueryHttpRequest(this._httpMethod, {
            route: this.route,
            apiBasePath: this._apiBasePath,
            origin: this._origin,
            args: (args as object) ?? {},
            parameterValues,
            paging: this.paging,
            sorting: this.sorting,
            headers,
        });

        try {
            const result = await response.json();
            return new QueryResult(result, this.modelType, this.enumerable);
        } catch {
            return noSuccess;
        }
    }

    private validateArguments(args?: TParameters): boolean {
        const parameterValues = ParametersHelper.collectParameterValues(this);
        const combinedArgs = { ...((args as object) || {}), ...parameterValues };
        return ValidateRequestArguments(
            this.constructor.name,
            this.requiredRequestParameters,
            combinedArgs as object,
        );
    }

    private buildQueryArguments(): any {
        const queryArguments: any = {};

        if (this.paging && this.paging.pageSize > 0) {
            queryArguments.pageSize = this.paging.pageSize;
            queryArguments.page = this.paging.page;
        }

        if (this.sorting.hasSorting) {
            queryArguments.sortBy = this.sorting.field;
            queryArguments.sortDirection =
                this.sorting.direction === SortDirection.descending ? 'desc' : 'asc';
        }

        return queryArguments;
    }

    private deserializeResult(result: any): void {
        if (this.enumerable) {
            result.data = deserializeQueryModels(this.modelType, result.data);
        } else if (result.data) {
            result.data = deserializeQueryModel(this.modelType, result.data);
        }
    }
}
