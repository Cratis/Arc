// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { visit } from 'jsonc-parser';
import { ValidationError } from './project.js';

export function readAppSettingsSection(file: string, section: string): ReadonlyMap<string, unknown> {
    const values = new Map<string, unknown>();
    const prefix = `${section.toLowerCase()}:`;
    let malformed = false;
    let duplicate = false;
    visit(readFileSync(file, 'utf8').replace(/^\uFEFF/u, ''), {
        onLiteralValue(value: unknown, _offset, _length, _line, _character, pathSupplier) {
            // .NET uses the same colon-separated path for nested objects, array indices and flattened keys.
            const path = pathSupplier().join(':').toLowerCase();
            if (!path.startsWith(prefix)) return;
            const key = path.slice(prefix.length);
            if (values.has(key)) duplicate = true;
            values.set(key, value);
        },
        onError() { malformed = true; },
    }, { allowTrailingComma: true });
    if (malformed) throw new ValidationError(`${file}: invalid JSON.`);
    if (duplicate) throw new ValidationError(`${file}: duplicate configuration key under ${section}.`);
    return values;
}

export function appSettingsChildren(values: ReadonlyMap<string, unknown>, key: string): [string, unknown][] {
    const prefix = `${key}:`;
    return [...values].filter(([path]) => path.startsWith(prefix)).map(([path, value]) => [path.slice(prefix.length), value]);
}
