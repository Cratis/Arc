// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import manifest from '../../../package.json' with { type: 'json' };

const bin = new URL(`../../../${manifest.bin['cratis-l10n']}`, import.meta.url);

export const title = 'app.hours.title';
export const people = 'app.hours.people';
export const english = { [title]: 'Hours', [people]: '{count, plural, one {One person} other {# people with {team}}}' };

/** The outcome of one Node process, without exposing Node types in the emitted declarations. */
export interface ProcessResult {
    status: number | null;
    stdout: string;
    stderr: string;
}

export function givenProject() {
    let root: string;
    function path(file: string) { return join(root, file); }
    function write(file: string, value: object | string) {
        mkdirSync(dirname(path(file)), { recursive: true });
        writeFileSync(path(file), typeof value === 'string' ? value : JSON.stringify(value));
    }
    beforeEach(() => {
        root = mkdtempSync(join(tmpdir(), 'cratis-l10n-'));
        // Its own package scope, so Node never reads the module type from a package.json above the temporary directory.
        write('package.json', { name: 'cratis-l10n-spec-app', private: true, type: 'module' });
        write('localization.json', { languages: ['en', 'fr'], default: 'en' });
        write('Features/Hours/messages.en.json', english);
    });
    afterEach(() => rmSync(root, { recursive: true, force: true }));
    function node(...args: string[]): ProcessResult {
        // Node 23 reports type stripping as experimental; specs assert only the tool's own output.
        const result = spawnSync(process.execPath, ['--disable-warning=ExperimentalWarning', ...args], { cwd: root, encoding: 'utf8' });
        if (result.error) throw result.error;
        return result;
    }
    return {
        path, write, node,
        cli: (...args: string[]) => node(fileURLToPath(bin), ...args),
        read: (file: string) => readFileSync(path(file), 'utf8'),
        /** Makes the built @cratis/arc package resolvable from the project, as an installed dependency would be. */
        linkArc() {
            mkdirSync(path('node_modules/@cratis'), { recursive: true });
            symlinkSync(fileURLToPath(new URL('../../../', import.meta.url)), path('node_modules/@cratis/arc'), 'dir');
        },
    };
}

export function writePack(
    project: ReturnType<typeof givenProject>,
    tag: string,
    coverage = 'partial',
    { product = 'arc', sourceTemplateRevision }: { product?: 'arc' | 'components'; sourceTemplateRevision?: string } = { sourceTemplateRevision: '0' },
) {
    const name = `@cratis/${product}.locale.${tag.toLowerCase()}`;
    project.write(`node_modules/${name}/package.json`, { name, type: 'module', exports: { import: './index.js' } });
    project.write(`node_modules/${name}/index.js`, `
export const manifest = ${JSON.stringify({
    product: `@cratis/${product}`, locale: tag, catalogFormat: 'icu-mf1', coreRange: '>=1.0.0 <1.1.0',
    sourceTemplateRevision, coverage,
})};
export default ${JSON.stringify({ [`${product}.commands.failed`]: 'Translated' })};
`);
    return name;
}
