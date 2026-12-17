// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

export const deepEqual = (obj1, obj2) => {
    if (obj1 === obj2) return true; // Same reference or primitive value

    if (obj1 == null || obj2 == null || typeof obj1 !== "object" || typeof obj2 !== "object") {
        return false; // Handle null, undefined, or different types
    }

    // Built-ins without own enumerable keys would otherwise always compare equal.
    if (obj1 instanceof Date || obj2 instanceof Date) {
        return obj1 instanceof Date && obj2 instanceof Date && Object.is(obj1.getTime(), obj2.getTime());
    }

    if (obj1 instanceof RegExp || obj2 instanceof RegExp) {
        return obj1 instanceof RegExp && obj2 instanceof RegExp && obj1.source === obj2.source && obj1.flags === obj2.flags;
    }

    if (obj1 instanceof Set || obj2 instanceof Set) {
        return obj1 instanceof Set && obj2 instanceof Set && obj1.size === obj2.size && [...obj1].every(value => obj2.has(value));
    }

    if (obj1 instanceof Map || obj2 instanceof Map) {
        return obj1 instanceof Map && obj2 instanceof Map && obj1.size === obj2.size &&
            [...obj1].every(([key, value]) => obj2.has(key) && deepEqual(value, obj2.get(key)));
    }

    const keys1 = Object.keys(obj1);
    const keys2 = Object.keys(obj2);

    if (keys1.length !== keys2.length) {
        return false; // Different number of keys
    }

    for (const key of keys1) {
        if (!keys2.includes(key) || !deepEqual(obj1[key], obj2[key])) return false;
    }

    return true; // All keys and values match
};