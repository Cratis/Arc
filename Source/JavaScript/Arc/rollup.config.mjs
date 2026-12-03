// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/* eslint-disable */

import json from '@rollup/plugin-json';
import { rollup } from '../../../rollup.config.mjs';

import pkg from './package.json' with { type: 'json' };

import path from "path";

const cjsPath = path.dirname(pkg.main);
const esmPath = path.dirname(pkg.module);
const tsconfigPath = path.join(import.meta.dirname, "tsconfig.json");

const coreVersionPath = path.join(import.meta.dirname, 'localization/coreVersion.ts');
const config = rollup(cjsPath, esmPath, tsconfigPath, pkg);
config.input = ['index.ts', 'localization/index.ts', 'localization/catalog.ts'];
config.plugins.unshift({
    name: 'arc-core-version',
    // npm publish runs the package's prepare build again after stamping package.json.
    load(id) {
        return id === coreVersionPath ? `export const arcCoreVersion = ${JSON.stringify(pkg.version)};` : null;
    }
}, json({ include: '**/localization/locales/**/*.json' }));

export default config;
