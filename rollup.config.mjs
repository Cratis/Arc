// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// rollup-plugin-typescript2 drives the TS compiler's classic Program/LanguageService
// API, which TypeScript 7's native package no longer exposes. Type-checking and
// declaration output are already handled by the `tsc -b` step that runs before this
// config, so this only needs to strip types for bundling - swc does that without
// depending on the classic API.
import { swc } from 'rollup-plugin-swc3';
import commonjs from 'rollup-plugin-commonjs';
import peerDepsExternal from 'rollup-plugin-peer-deps-external';
import { writeFileSync, mkdirSync, readdirSync, copyFileSync } from 'fs';
import { join } from 'path';

/**
 * Rollup plugin to generate package.json files in output directories
 * This ensures proper module resolution for both CJS and ESM formats
 */
function generatePackageJson(cjsPath, esmPath) {
    return {
        name: 'generate-package-json',
        buildEnd() {
            // Create CJS package.json
            const cjsDir = cjsPath;
            mkdirSync(cjsDir, { recursive: true });
            writeFileSync(
                join(cjsDir, 'package.json'),
                JSON.stringify({ type: 'commonjs' }, null, 2),
                'utf-8'
            );

            // Create ESM package.json
            const esmDir = esmPath;
            mkdirSync(esmDir, { recursive: true });
            writeFileSync(
                join(esmDir, 'package.json'),
                JSON.stringify({ type: 'module' }, null, 2),
                'utf-8'
            );

            // tsc -b writes ESM declarations; reuse their module-neutral signatures in
            // the CJS tree so NodeNext classifies them under its commonjs package.json.
            let declarations = 0;
            function copyDeclarations(from, to) {
                for (const entry of readdirSync(from, { withFileTypes: true })) {
                    const source = join(from, entry.name);
                    const target = join(to, entry.name);
                    if (entry.isDirectory() && !entry.name.startsWith('for_')) {
                        copyDeclarations(source, target);
                    } else if (entry.isFile() && /\.d\.ts(\.map)?$/.test(entry.name)) {
                        mkdirSync(to, { recursive: true });
                        copyFileSync(source, target);
                        if (entry.name.endsWith('.d.ts')) declarations++;
                    }
                }
            }
            copyDeclarations(esmDir, cjsDir);
            if (!declarations) throw new Error(`No declarations to copy from ${esmDir}`);
            console.log(`Generated package.json files and ${declarations} CJS declarations`);
        }
    };
}

export function rollup(cjsPath, esmPath, tsconfigPath, pkg, { keepImportAttributes = false } = {}) {
    return {
        input: "index.ts",

        output: [
            {
                dir: cjsPath,
                format: "cjs",
                exports: "named",
                sourcemap: true,
                preserveModules: true,
                preserveModulesRoot: "."
            },
            {
                dir: esmPath,
                format: "es",
                ...(keepImportAttributes ? { importAttributesKey: 'with' } : {}),
                exports: "named",
                sourcemap: true,
                preserveModules: true,
                preserveModulesRoot: "."
            }
        ],
        external: [
            ...Object.keys(pkg.dependencies || {}),
            ...Object.keys(pkg.peerDependencies || {}),
            /^@cratis\/arc/,
            /^@cratis\/fundamentals/,
            'react',
            'react-dom',
            'rxjs',
        ],
        plugins: [
            peerDepsExternal(),
            commonjs({
                include: /node_modules/,
                esmExternals: true,
                namedExports: {
                    'react/jsx-runtime': ['tsx', 'jsx', 'jsxs'],
                },
            }),
            swc({
                include: ['**/*.ts', '**/*.tsx'],
                exclude: ['for_**/**/*', '**/node_modules/**'],
                tsconfig: tsconfigPath,
                sourceMaps: true,
                jsc: {
                    externalHelpers: false,
                    experimental: { keepImportAttributes }
                }
            }),
            generatePackageJson(cjsPath, esmPath)
        ]
    };
}
