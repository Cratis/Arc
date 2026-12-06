#!/usr/bin/env node
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parseArgs } from 'node:util';
import { buildLocalization } from './build.js';
import { checkLocalization } from './check.js';
import { requireLocalizationNode, type Report } from './packs.js';
import { readEnglish, readProject, ValidationError, type LocalizationProject } from './project.js';
import { checkServerPolicy } from './serverPolicy.js';
import { addLanguage, exportTemplates } from './templates.js';

const help = `Usage: cratis-l10n [--root <dir>] <command>

Commands:
  build       Generate typed message IDs, message accessors and literal catalog loaders.
  add <tag>   Add a language and seed its missing translations.
  export      Export English templates and their revision.
  check       Validate catalogs and translations.

Options:
  --root <dir>                 App directory (defaults to the current directory).
  --catalog-output <file>       With build, emit a portable .NET catalog instead of browser loaders.
  --server <appsettings.json>   With check, compare against the backend localization policy.
  --help                       Show this help.
`;

async function run(): Promise<number> {
    try {
        const { values, positionals } = parseArgs({
            options: { 'catalog-output': { type: 'string' }, root: { type: 'string' }, server: { type: 'string' }, help: { type: 'boolean' } }, allowPositionals: true,
        });
        if (values.help) {
            process.stdout.write(help);
            return 0;
        }
        const [command, tag] = positionals;
        if (!['build', 'add', 'export', 'check'].includes(command) || positionals.length !== (command === 'add' ? 2 : 1)) {
            throw new Error('Expected build, add <tag>, export, or check. Run cratis-l10n --help for usage.');
        }
        const output = values['catalog-output'];
        if (output !== undefined && command !== 'build') throw new Error('--catalog-output is only supported with build.');
        if (values.server !== undefined && command !== 'check') throw new Error('--server is only supported with check.');
        const root = values.root ?? process.cwd();
        const warn = (message: string) => console.warn(`Warning: ${message}`);
        if (command === 'build') {
            if (output !== undefined) (await import('./portableCatalog.js')).buildPortableCatalog(root, output);
            else buildLocalization(root, warn);
            return 0;
        }
        requireLocalizationNode();
        const project = readProject(root);
        if (command === 'check') return await runCheck(project, warn, values.server);
        const english = readEnglish(project);
        if (command === 'add') reportAddedAlias(addLanguage(project, english, tag));
        else exportTemplates(project, english);
        return 0;
    } catch (error) {
        console.error(`Error: ${error instanceof Error ? error.message : String(error)}`);
        return error instanceof ValidationError ? 1 : 2;
    }
}

function reportAddedAlias(target: string | undefined): void {
    if (target) console.info(`Added the no → ${target} alias to localization.json.`);
}

async function runCheck(project: LocalizationProject, warn: Report, server: string | undefined): Promise<number> {
    let failed = false;
    const error: Report = message => {
        failed = true;
        console.error(`Error: ${message}`);
    };
    if (server !== undefined) checkServerPolicy(project, server, error);
    await checkLocalization(project, { warn, error });
    return failed ? 1 : 0;
}

void run().then(code => { process.exitCode = code; });
