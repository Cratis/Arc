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

// The release workflow stamps package.json after building, so the registry reads it at runtime.
const config = rollup(cjsPath, esmPath, tsconfigPath, pkg, { keepImportAttributes: true });
config.input = ['index.ts', 'localization/index.ts', 'localization/catalog.ts'];
config.plugins.unshift(json({ include: '**/Localization/locales/**/*.json' }));

export default config;
