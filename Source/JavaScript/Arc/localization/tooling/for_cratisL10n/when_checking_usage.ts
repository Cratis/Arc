// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { givenProject, people, title } from './given.js';

const project = givenProject();

it('passes when every translated id is defined', () => {
    project.write('src/App.tsx', `const a = t('${title}'); const b = translator.t("${people}", { count: 1 });`);
    const result = project.cli('check', '--usage');
    expect(result.status).toBe(0);
});

it('fails naming the file, line and id for an undefined id', () => {
    project.write('src/App.tsx', `\nconst a = t('${title}');\nconst b = locale.t('app.hours.missing');\n`);
    const result = project.cli('check', '--usage');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain("src/App.tsx:3: t('app.hours.missing')");
});

it('ignores undefined ids unless --usage is given', () => {
    project.write('src/App.tsx', "const b = t('app.hours.missing');");
    expect(project.cli('check').status).toBe(0);
});

it('skips dynamic ids and ids outside the app namespace', () => {
    project.write('src/App.tsx', "const a = t(`app.hours.${name}`); const b = t('arc.validation.notFound'); const c = t(key);");
    expect(project.cli('check', '--usage').status).toBe(0);
});

it('limits the scan to included paths and skips excluded ones', () => {
    project.write('localization.json', { languages: ['en', 'fr'], default: 'en', usage: { include: ['src/migrated/**'], exclude: ['**/*.spec.tsx'] } });
    project.write('src/legacy/Old.tsx', "t('app.hours.missing');");
    project.write('src/migrated/New.spec.tsx', "t('app.hours.missing');");
    expect(project.cli('check', '--usage').status).toBe(0);
    project.write('src/migrated/New.tsx', "t('app.hours.missing');");
    const result = project.cli('check', '--usage');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain('src/migrated/New.tsx:1');
    expect(result.stderr).not.toContain('Old.tsx');
});

it.each([['warn', 0, 'Warning'], ['error', 1, 'Error']] as const)('reports unreferenced ids as %s when asked', (unused, status, level) => {
    project.write('localization.json', { languages: ['en', 'fr'], default: 'en', usage: { unused } });
    project.write('src/App.tsx', `t('${title}');`);
    const result = project.cli('check', '--usage');
    expect(result.status).toBe(status);
    expect(result.stderr).toContain(`${level}: Features/Hours/messages.en.json: message ID ${people} is not referenced`);
    expect(result.stderr).not.toContain(`ID ${title} is not referenced`);
});

it.each([
    ['grouped', "import { m } from '../generated/messages';\nm.hours._2nd_shift.title();", {}],
    ['named', "import { hours__2nd_shift_title, hours_title } from '../generated/messages.js';\nhours__2nd_shift_title();", {}],
    ['aliased named', "import { m } from '@/generated/messages';\nm.hours._2nd_shift.title();", {
        'tsconfig.json': { extends: './config/paths.json' },
        'config/paths.json': { compilerOptions: { baseUrl: '..', paths: { '@/*': ['*'] } } },
    }],
    ['namespaced grouped', "import * as messages from '../generated/messages';\nmessages.m.hours._2nd_shift.title();", {}],
    ['namespaced flat', "import * as messages from '../generated/messages.js';\nmessages.hours__2nd_shift_title();", {}],
    ['aliased namespace', "import * as messages from '@messages';\nmessages.m.hours._2nd_shift.title();", {
        'tsconfig.json': { compilerOptions: { paths: { '@messages': ['./generated/messages'] } } },
    }],
] as const)('counts %s accessor calls without counting generated definitions as references', (_, source, configs) => {
    const used = 'app.hours.2nd-shift.title';
    project.write('localization.json', { languages: ['en'], default: 'en', usage: { unused: 'error' } });
    project.write('Features/Hours/messages.en.json', { [used]: 'Second shift', [title]: 'Hours' });
    expect(project.cli('build').status).toBe(0);
    for (const [file, config] of Object.entries(configs)) project.write(file, config);
    project.write('src/App.tsx', source);

    const result = project.cli('check', '--usage');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(title);
    expect(result.stderr).not.toContain(used);
});

it('rejects --usage with another command', () => {
    const result = project.cli('export', '--usage');
    expect(result.status).toBe(2);
});
