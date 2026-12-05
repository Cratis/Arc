// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { sharedCases } from '../../for_sharedVectors/sharedVectors.js';
import { readProject, ValidationError } from '../project.js';

interface PolicyCase {
    readonly category: 'policy';
    readonly id: string;
    readonly policy: unknown;
    readonly expect: { readonly languages: readonly string[]; readonly default: string } | null;
}

let root: string;

beforeEach(() => {
    root = mkdtempSync(join(tmpdir(), 'cratis-l10n-policy-'));
});
afterEach(() => rmSync(root, { recursive: true, force: true }));

function read(policy: unknown): PolicyCase['expect'] {
    writeFileSync(join(root, 'localization.json'), JSON.stringify(policy));
    try {
        const project = readProject(root);
        return { languages: project.languages, default: project.defaultLocale };
    } catch (error) {
        if (!(error instanceof ValidationError)) throw error;
        return null;
    }
}

it.each(sharedCases<PolicyCase>('policy'))('should accept or reject the policy for $id', spec => {
    expect(read(spec.policy)).toEqual(spec.expect);
});
