// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readdirSync, readFileSync } from 'node:fs';

/** Categories of `Specifications/localization/v1` that a spec in this package executes. */
const executedCategories = ['tag', 'policy', 'catalog', 'message', 'pack-manifest'] as const;

/**
 * Categories this package deliberately does not execute. The server negotiates a request's language;
 * the .NET runner executes them. Remove an entry in the same change that adds its runner.
 */
export const skippedCategories: readonly string[] = ['accept-language', 'stream', 'cookie', 'response-headers'];

export type ExecutedCategory = typeof executedCategories[number];

interface SharedCase {
    readonly category: string;
    readonly id: string;
}

const root = new URL('../../../../../Specifications/localization/v1/', import.meta.url);

function load(): ReadonlyMap<string, readonly SharedCase[]> {
    const known = new Set<string>([...executedCategories, ...skippedCategories]);
    const categories = new Map<string, SharedCase[]>([...known].map(category => [category, []]));
    const ids = new Set<string>();
    for (const file of readdirSync(root).filter(name => name.endsWith('.json')).sort()) {
        for (const spec of JSON.parse(readFileSync(new URL(file, root), 'utf8')) as SharedCase[]) {
            const cases = categories.get(spec.category);
            if (!cases) throw new Error(`${file}: case ${spec.id} has category ${spec.category}, which is neither executed nor skipped.`);
            if (ids.has(spec.id)) throw new Error(`${file}: duplicate case ID ${spec.id}.`);
            ids.add(spec.id);
            cases.push(spec);
        }
    }
    for (const [category, cases] of categories) {
        if (cases.length === 0) throw new Error(`No shared localization cases found for category ${category}.`);
    }
    return categories;
}

const categories = load();

/** The cases of one executed category. Loading fails if any known category has no case. */
export function sharedCases<T extends SharedCase>(category: ExecutedCategory): readonly T[] {
    return categories.get(category) as unknown as readonly T[];
}
