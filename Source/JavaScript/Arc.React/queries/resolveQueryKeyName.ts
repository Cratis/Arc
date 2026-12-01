// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { Constructor } from '@cratis/fundamentals';

const identities = new WeakMap<object, string>();
const claims = new Map<string, WeakRef<object>>();
let nextConstructorId = 0;

/**
 * Resolves the name a query is keyed by in the query instance cache. The first constructor to use a name keeps
 * it as is, so keys for a stable query do not change; a different constructor that turns up with the same name
 * - different routes behind equal or minified class names, anonymous classes - gets a name unique to it, so
 * the two never share a cached result or an in-flight request.
 * @param query The query constructor.
 * @param typeName The name of the query: its generated query name, or the name of the constructor.
 * @returns The name to key the query by.
 */
export function resolveQueryKeyName(query: Constructor<unknown>, typeName: string): string {
    const existing = identities.get(query);
    if (existing !== undefined) {
        return existing;
    }

    const owner = claims.get(typeName)?.deref();
    let identity = typeName;
    if (owner === undefined) {
        claims.set(typeName, new WeakRef(query));
    } else if (owner !== query) {
        identity = `${typeName}#${++nextConstructorId}`;
    }

    identities.set(query, identity);
    return identity;
}
