// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { mkdirSync, mkdtempSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';

export function givenApp() {
    let root: string;
    function path(file: string) { return join(root, file); }
    function write(file: string, value: object | string) {
        mkdirSync(dirname(path(file)), { recursive: true });
        writeFileSync(path(file), typeof value === 'string' ? value : JSON.stringify(value));
    }
    beforeEach(() => {
        root = realpathSync(mkdtempSync(join(tmpdir(), 'cratis-vite-l10n-')));
        write('package.json', { type: 'module' });
        write('localization.json', { languages: ['en'], default: 'en' });
        write('Features/Hours/messages.en.json', { 'app.hours.title': 'Hours' });
    });
    afterEach(() => rmSync(root, { recursive: true, force: true }));
    return { path, write };
}
