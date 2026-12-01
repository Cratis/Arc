// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

const routesByName = new Map<string, Map<string, string>>();

/**
 * Resolves the name a query is keyed by in the query instance cache. A query is identified by its name and its
 * route, not by its constructor object: the first route to use a name keeps it as is, so keys for a stable query
 * do not change; a different route behind the same name - equal or minified class names, anonymous classes -
 * gets a name unique to that route, so the two never share a cached result or an in-flight request. The same
 * name and route always resolve to the same key, so a constructor created during render still keys stably.
 * @param typeName The name of the query: its generated query name, or the name of the constructor.
 * @param route The route of the query.
 * @returns The name to key the query by. A name made unique ends in `#` and a number.
 */
export function resolveQueryKeyName(typeName: string, route: string): string {
    let routes = routesByName.get(typeName);
    if (routes === undefined) {
        routes = new Map();
        routesByName.set(typeName, routes);
    }

    let identity = routes.get(route);
    if (identity === undefined) {
        identity = routes.size === 0 ? typeName : `${typeName}#${routes.size}`;
        routes.set(route, identity);
    }
    return identity;
}
