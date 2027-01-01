// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * Format a single query / route parameter value into a string the .NET TypeConverter
 * infrastructure can round-trip. Date values are emitted as ISO 8601 so DateTimeOffset
 * binding succeeds; everything else falls back to the JS String coercion.
 */
function formatQueryValue(value: unknown): string {
    if (value instanceof Date) {
        return value.toISOString();
    }
    return String(value);
}

function formatHttpQueryValue(value: unknown): string {
    return value instanceof Date ? formatQueryValue(value) : formatObjectQueryValue(value);
}

function isPlainObject(value: unknown): boolean {
    if (value === null || typeof value !== 'object') return false;
    const prototype = Object.getPrototypeOf(value);
    return prototype === Object.prototype || prototype === null;
}

/**
 * Serialize plain query argument objects as JSON while retaining JS coercion for other values.
 * @param {unknown} value The argument value.
 * @returns {string} The serialized value.
 */
function formatObjectQueryValue(value: unknown): string {
    return isPlainObject(value) ? JSON.stringify(value) : String(value);
}

/**
 * Formats an observable query argument without changing the comma-delimited collection format.
 * @param value The argument value.
 * @returns The serialized value.
 */
export function formatObservableQueryValue(value: unknown): string {
    if (Array.isArray(value)) {
        return value.map(item => item instanceof Date || Array.isArray(item) ? formatObservableQueryValue(item) : item).join(',');
    }
    return formatHttpQueryValue(value);
}

export class UrlHelpers {
    /**
     * Appends the observable query arguments to a direct connection URL.
     * @param url The connection URL.
     * @param args The query arguments, excluding route parameters.
     * @returns The URL with the encoded arguments.
     */
    static appendObservableQueryArguments(url: string, args?: object): string {
        if (!args) return url;

        const query = Object.entries(args)
            .filter(([, value]) => value !== undefined && value !== null)
            .map(([key, value]) => `${encodeURIComponent(key)}=${encodeURIComponent(formatObservableQueryValue(value))}`)
            .join('&');
        return query ? `${url}${url.includes('?') ? '&' : '?'}${query}` : url;
    }

    /**
     * Creates a URL from the given origin, API base path, and route.
     * @param origin The origin of the request. If not provided, it defaults to the current document's origin.
     * @param apiBasePath The base path for the API.
     * @param route The specific route for the request.
     * @returns The constructed URL.
    */
    static createUrlFrom(origin: string, apiBasePath: string, route: string): URL {
        if ((!origin || origin.length === 0) && typeof document !== 'undefined') {
            origin = document.location?.origin ?? '';
        }

        return new URL(route, `${origin}${apiBasePath}`);
    }

    /**
     * Replaces route parameters in the route template with values from the parameters object.
     * Returns both the updated route and the parameters that were not used in the route.
     * @param route The route template with placeholders like {paramName}.
     * @param parameters The parameters to replace in the route.
     * @returns An object containing the updated route and unused parameters.
     */
    static replaceRouteParameters<T extends object>(route: string, parameters?: T): { route: string; unusedParameters: Partial<T> } {
        if (!parameters) {
            return { route, unusedParameters: {} };
        }

        let result = route;
        const unusedParameters: Partial<T> = { ...parameters };

        for (const [key, value] of Object.entries(parameters)) {
            // Array values cannot be encoded as a single route segment — leave them as unused so
            // they are serialized as repeated query string parameters (e.g. ?ids=1&ids=2&ids=3).
            if (Array.isArray(value)) {
                continue;
            }

            const escapedKey = key.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
            const pattern = new RegExp(`\\{${escapedKey}\\}`, 'gi');
            const newRoute = result.replace(pattern, encodeURIComponent(formatQueryValue(value)));

            if (newRoute !== result) {
                delete unusedParameters[key as keyof T];
                result = newRoute;
            }
        }

        return { route: result, unusedParameters };
    }

    /**
     * Builds URLSearchParams from the given parameters and additional query parameters.
     * Array values are serialized as repeated key=value pairs (e.g. ?ids=1&ids=2&ids=3).
     * @param unusedParameters Parameters that were not used in route replacement.
     * @param additionalParams Additional query parameters to include.
     * @returns URLSearchParams containing all parameters.
     */
    static buildQueryParams(unusedParameters: object, additionalParams?: Record<string, string | number>): URLSearchParams {
        const queryParams = new URLSearchParams();

        for (const [key, value] of Object.entries(unusedParameters)) {
            if (value !== undefined && value !== null) {
                if (Array.isArray(value)) {
                    for (const item of value) {
                        queryParams.append(key, formatQueryValue(item));
                    }
                } else {
                    queryParams.set(key, formatHttpQueryValue(value));
                }
            }
        }

        if (additionalParams) {
            for (const [key, value] of Object.entries(additionalParams)) {
                queryParams.set(key, formatQueryValue(value));
            }
        }

        return queryParams;
    }
}
