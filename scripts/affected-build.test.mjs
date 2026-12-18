// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { computeScope, describeProject } from './analyzer-scope.mjs';
import { analyzerEnvironment, changedPaths, shellAssignments } from './affected-build.mjs';

const core = describeProject('Source/DotNET/Core/Core.csproj', '');
const mid = describeProject('Source/DotNET/Mid/Mid.csproj', '<ProjectReference Include="../Core/Core.csproj" />');
const projects = [core, mid];
const scope = (...changed) => computeScope(changed, projects, new Set());

test('tracked and untracked changes are merged without duplicates or blanks', () => {
    assert.deepEqual(changedPaths('a.cs\nb.cs\n', 'b.cs\nc.cs\n\n'), ['a.cs', 'b.cs', 'c.cs']);
});

test('an untracked file in a project analyzes that project and its referrers', () => {
    const paths = changedPaths('', 'Source/DotNET/Core/New.cs\n');
    assert.deepEqual(analyzerEnvironment(scope(...paths)), { CratisAnalyzerProjects: ';Core;Mid;' });
});

test('a deleted file is still attributed to its project', () => {
    assert.deepEqual(analyzerEnvironment(scope('Source/DotNET/Mid/Gone.cs')), { CratisAnalyzerProjects: ';Mid;' });
});

test('a shared build file or a path no project owns falls back to the full scope with no variable', () => {
    assert.deepEqual(analyzerEnvironment(scope('Directory.Build.props')), {});
    assert.deepEqual(analyzerEnvironment(scope('Source/DotNET/Unknown/Thing.cs')), {});
});

test('the printed assignment keeps the whole list as one value when a shell evaluates it', () => {
    const printed = shellAssignments(analyzerEnvironment(scope('Source/DotNET/Core/New.cs')));
    assert.equal(execFileSync('sh', ['-c', `${printed}\nprintf %s "$CratisAnalyzerProjects"`], { encoding: 'utf8' }), ';Core;Mid;');
});

test('a full scope prints nothing', () => {
    assert.equal(shellAssignments(analyzerEnvironment(scope('Directory.Build.props'))), '');
});

test('the command runs with the affected list in its environment and no property switch', () => {
    const dir = mkdtempSync(join(tmpdir(), 'affected-'));
    try {
        const run = (...args) => execFileSync(args[0], args.slice(1), { cwd: dir, encoding: 'utf8' });
        mkdirSync(join(dir, 'Source/DotNET/Core'), { recursive: true });
        mkdirSync(join(dir, 'Source/DotNET/Mid'), { recursive: true });
        writeFileSync(join(dir, 'Arc.slnx'), '<Solution><Project Path="Source/DotNET/Core/Core.csproj" /><Project Path="Source/DotNET/Mid/Mid.csproj" /></Solution>');
        writeFileSync(join(dir, 'Directory.Build.props'), '<Project />');
        writeFileSync(join(dir, 'Source/DotNET/Core/Core.csproj'), '<Project />');
        writeFileSync(join(dir, 'Source/DotNET/Mid/Mid.csproj'), '<Project><ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup></Project>');
        run('git', 'init', '-q');
        run('git', '-c', 'user.name=t', '-c', 'user.email=t@t', 'add', '-A');
        run('git', '-c', 'user.name=t', '-c', 'user.email=t@t', 'commit', '-q', '-m', 'init');
        writeFileSync(join(dir, 'Source/DotNET/Core/New.cs'), 'class A {}');
        const script = fileURLToPath(new URL('./affected-build.mjs', import.meta.url));
        const probe = 'console.log(JSON.stringify({ projects: process.env.CratisAnalyzerProjects, args: process.argv.slice(1) }))';
        const output = JSON.parse(run('node', script, '--base', 'HEAD', '--', 'node', '-e', probe, 'build'));
        assert.deepEqual(output, { projects: ';Core;Mid;', args: ['build'] });
    } finally {
        rmSync(dir, { recursive: true, force: true });
    }
});

test('the pull request mode of analyzer-scope reads the committed diff only, so an untracked file never changes it', () => {
    const dir = mkdtempSync(join(tmpdir(), 'scope-'));
    try {
        const run = (...args) => execFileSync(args[0], args.slice(1), { cwd: dir, encoding: 'utf8' });
        mkdirSync(join(dir, 'Source/DotNET/Core'), { recursive: true });
        writeFileSync(join(dir, 'Arc.slnx'), '<Solution><Project Path="Source/DotNET/Core/Core.csproj" /></Solution>');
        writeFileSync(join(dir, 'Directory.Build.props'), '<Project />');
        writeFileSync(join(dir, 'Source/DotNET/Core/Core.csproj'), '<Project />');
        run('git', 'init', '-q');
        run('git', '-c', 'user.name=t', '-c', 'user.email=t@t', 'add', '-A');
        run('git', '-c', 'user.name=t', '-c', 'user.email=t@t', 'commit', '-q', '-m', 'init');
        writeFileSync(join(dir, 'Source/DotNET/Core/Untracked.cs'), 'class A {}');
        const output = run('node', fileURLToPath(new URL('./analyzer-scope.mjs', import.meta.url)), '--base', 'HEAD');
        assert.match(output, /^projects=;;$/m);
    } finally {
        rmSync(dir, { recursive: true, force: true });
    }
});
