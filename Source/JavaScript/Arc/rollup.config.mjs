// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/* eslint-disable */

import { builtinModules } from 'node:module';
import { chmodSync, copyFileSync, mkdirSync } from 'node:fs';
import json from '@rollup/plugin-json';
import { rollup } from '../../../rollup.config.mjs';

import pkg from './package.json' with { type: 'json' };

import path from "path";

const cjsPath = path.dirname(pkg.main);
const esmPath = path.dirname(pkg.module);
const tsconfigPath = path.join(import.meta.dirname, "tsconfig.json");

const coreVersionPath = path.join(import.meta.dirname, 'localization/coreVersion.ts');
const config = rollup(cjsPath, esmPath, tsconfigPath, pkg);
config.input = ['index.ts', 'localization/index.ts', 'localization/catalog.ts', 'localization/tooling/build.ts', 'localization/tooling/cli.ts'];
config.external.push(...builtinModules.flatMap(name => [name, `node:${name}`]));
config.plugins.unshift({
    name: 'arc-core-version',
    // npm publish runs the package's prepare build again after stamping package.json.
    load(id) {
        return id === coreVersionPath ? `export const arcCoreVersion = ${JSON.stringify(pkg.version)};` : null;
    }
}, json({ include: '**/localization/locales/**/*.json' }));

config.plugins.push({
    name: 'arc-l10n-package',
    writeBundle(output) {
        if (output.format !== 'es') return;
        chmodSync(pkg.bin['cratis-l10n'], 0o755);
        const schema = path.join(import.meta.dirname, pkg.exports['./localization/schema.json']);
        mkdirSync(path.dirname(schema), { recursive: true });
        copyFileSync(path.join(import.meta.dirname, 'localization/schema.json'), schema);
    }
});

export default config;
