// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, renameSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { test } from 'node:test';
import { runIncrementalBuild } from './incremental-frontend-build.mjs';

const dependencies = { core: [], react: ['core'], mvvm: ['core', 'react'], vite: ['core'] };
const dependencyOrder = Object.keys(dependencies);
const buildInfo = 'dist/esm/tsconfig.tsbuildinfo';
const distFile = name => `dist/esm/${name}`;

function fixture(t, { fail, buildContent = source => source } = {}) {
    const root = mkdtempSync(join(tmpdir(), 'incremental-frontend-'));
    t.after(() => rmSync(root, { recursive: true, force: true }));
    const path = (name, file) => join(root, 'packages', name, file);
    const git = (...args) => execFileSync('git', args, { cwd: root, encoding: 'utf8' });
    const calls = [];
    const lines = [];
    const save = (file, data) => {
        mkdirSync(dirname(file), { recursive: true });
        writeFileSync(file, data);
    };
    save(join(root, 'package.json'), JSON.stringify({ private: true, workspaces: ['packages/*'] }));
    save(join(root, '.gitignore'), 'dist/\nnode_modules/\n*.tsbuildinfo\n');
    save(join(root, 'tsconfig.json'), '{}');
    // List dependents first so discovery order alone cannot pass the ordering checks.
    const locations = ['mvvm', 'vite', 'react', 'core'].map(name => `packages/${name}`);
    for (const [name, deps] of Object.entries(dependencies)) {
        save(path(name, 'package.json'), JSON.stringify({
            name, version: '1.0.0', scripts: { build: 'unused' },
            dependencies: Object.fromEntries(deps.map(dep => [dep, '1.0.0']))
        }));
        save(path(name, 'index.ts'), `export const value = '${name}';`);
    }
    git('init', '-q');
    git('add', '-A');

    function build({ name, directory }) {
        calls.push({ name, keptBuildInfo: existsSync(join(directory, buildInfo)) });
        for (const entry of readdirSync(directory).filter(file => file.endsWith('.ts'))) {
            const stem = basename(entry, '.ts');
            const source = readFileSync(join(directory, entry), 'utf8');
            save(join(directory, distFile(`${stem}.js`)), buildContent(source, name, calls.length));
            save(join(directory, distFile(`${stem}.d.ts`)), source);
        }
        save(join(directory, buildInfo), `build ${calls.length}`);
        return fail?.(name) ?? 0;
    }

    function run(flags = {}) {
        calls.length = 0;
        lines.length = 0;
        return runIncrementalBuild({ root, listWorkspaces: () => locations, build, log: line => lines.push(line), ...flags });
    }

    function built(names, keptBuildInfo) {
        assert.deepEqual(calls, names.map(name => ({ name, keptBuildInfo })), lines.join('\n'));
    }
    function warm() {
        assert.equal(run(), 0, lines.join('\n'));
    }

    return { root, path, save, run, built, lines, warm };
}

const actions = lines => lines.flatMap(line => {
    const step = /^(\S+): (skip|build|wipe\+build) — /u.exec(line);
    return step ? [[step[1], step[2]]] : [];
});

test('a cold build wipes and builds in dependency order and an immediate second run skips every workspace', t => {
    const repo = fixture(t);
    for (const name of dependencyOrder) repo.save(repo.path(name, buildInfo), 'old build-info without a stamp');
    assert.equal(repo.run(), 0);
    repo.built(dependencyOrder, false);
    assert.equal(repo.run(), 0);
    repo.built([], false);
    assert.deepEqual(actions(repo.lines), dependencyOrder.map(name => [name, 'skip']));
});

test('an edit in a leaf workspace builds only that workspace and keeps build-info', t => {
    const repo = fixture(t);
    repo.warm();
    repo.save(repo.path('vite', 'index.ts'), 'export const value = 2;');
    assert.equal(repo.run(), 0);
    repo.built(['vite'], true);
});

test('an edit in a shared workspace builds it and all its dependents once in dependency order', t => {
    const repo = fixture(t);
    repo.warm();
    repo.save(repo.path('core', 'index.ts'), 'export const value = 2;');
    assert.equal(repo.run(), 0);
    repo.built(dependencyOrder, true);
});

test('an untracked source counts as a change', t => {
    const repo = fixture(t);
    repo.warm();
    repo.save(repo.path('vite', 'new.ts'), 'export const added = 1;');
    assert.equal(repo.run(), 0);
    repo.built(['vite'], true);
    assert.equal(existsSync(repo.path('vite', distFile('new.js'))), true);
});

test('a change to the root tsconfig wipes and builds every workspace', t => {
    const repo = fixture(t);
    repo.warm();
    repo.save(join(repo.root, 'tsconfig.json'), '{"compilerOptions":{"strict":true}}');
    assert.equal(repo.run(), 0);
    repo.built(dependencyOrder, false);
});

test('removing a source path clears its orphaned output and builds dependents', async t => {
    for (const operation of ['deleting', 'renaming']) {
        await t.test(`${operation} a tracked source`, t => {
            const repo = fixture(t);
            repo.warm();
            const source = repo.path('core', 'index.ts');
            if (operation === 'deleting') rmSync(source);
            else renameSync(source, repo.path('core', 'renamed.ts'));
            assert.equal(repo.run(), 0);
            assert.deepEqual(actions(repo.lines), [['core', 'wipe+build'], ['react', 'build'], ['mvvm', 'build'], ['vite', 'build']]);
            for (const file of ['index.js', 'index.d.ts']) assert.equal(existsSync(repo.path('core', distFile(file))), false);
            if (operation === 'renaming') assert.equal(existsSync(repo.path('core', distFile('renamed.js'))), true);
        });
    }
});

test('a workspace with unverifiable outputs is wiped and built', async t => {
    const cases = {
        'missing build-info': (repo, name) => rmSync(repo.path(name, buildInfo)),
        'missing output': (repo, name) => rmSync(repo.path(name, distFile('index.js'))),
        'modified output': (repo, name) => repo.save(repo.path(name, distFile('index.js')), 'tampered'),
        'unrecorded dist file': (repo, name) => repo.save(repo.path(name, distFile('orphan.js')), 'stale'),
        'unrecorded build-info outside dist': (repo, name) => repo.save(repo.path(name, 'cache/another.tsbuildinfo'), 'stale')
    };
    for (const [description, change] of Object.entries(cases)) {
        await t.test(description, t => {
            const repo = fixture(t);
            repo.warm();
            change(repo, 'vite');
            assert.equal(repo.run(), 0);
            repo.built(['vite'], false);
            assert.equal(existsSync(repo.path('vite', distFile('orphan.js'))), false);
            assert.equal(existsSync(repo.path('vite', 'cache/another.tsbuildinfo')), false);
        });
    }
});

test('a failed build returns its exit code and the next run rebuilds it and all its dependents', t => {
    let fail = false;
    const repo = fixture(t, { fail: name => fail && name === 'core' ? 7 : 0 });
    repo.warm();
    repo.save(repo.path('core', 'index.ts'), 'export const value = 2;');
    fail = true;
    assert.equal(repo.run(), 7);
    repo.built(['core'], true);
    fail = false;
    assert.equal(repo.run(), 0);
    repo.built(dependencyOrder, false);
});

test('when listing inputs fails every workspace is wiped and built', t => {
    const repo = fixture(t);
    repo.warm();
    assert.equal(repo.run({ listInputs: () => { throw new Error('git failed'); } }), 0);
    repo.built(dependencyOrder, false);
    assert.equal(repo.run(), 0);
    repo.built(dependencyOrder, false);
});

test('when Yarn listing fails every workspace discovered from the manifests is wiped and built', t => {
    const repo = fixture(t);
    repo.warm();
    assert.equal(repo.run({ listWorkspaces: () => { throw new Error('workspace listing failed'); } }), 0);
    assert.deepEqual(actions(repo.lines).sort(), dependencyOrder.map(name => [name, 'wipe+build']).sort());
});

test('a dry run prints the plan without building or writing a stamp', t => {
    const repo = fixture(t);
    assert.equal(repo.run({ dryRun: true }), 0);
    repo.built([], false);
    assert.deepEqual(actions(repo.lines), dependencyOrder.map(name => [name, 'wipe+build']));
    assert.equal(existsSync(join(repo.root, 'node_modules')), false);
});

test('compare-clean passes when the outputs are reproducible despite changes in build-info', t => {
    const repo = fixture(t);
    repo.warm();
    repo.save(repo.path('vite', 'index.ts'), 'export const value = 2;');
    assert.equal(repo.run({ compareClean: true }), 0);
    assert.deepEqual(actions(repo.lines).filter(([, action]) => action !== 'skip'),
        [['vite', 'build'], ...dependencyOrder.map(name => [name, 'wipe+build'])]);
});

test('compare-clean reports the differing output path when outputs are not reproducible', t => {
    const repo = fixture(t, { buildContent: (source, name, call) => name === 'vite' ? `${source} ${call}` : source });
    repo.warm();
    repo.save(repo.path('vite', 'index.ts'), 'export const value = 2;');
    assert.equal(repo.run({ compareClean: true }), 1);
    assert.ok(repo.lines.some(line => line.includes('packages/vite/dist/esm/index.js')));
});

test('a wipe refuses a target resolving outside the workspace', async t => {
    for (const target of ['dist', 'external.tsbuildinfo']) {
        await t.test(target, t => {
            const repo = fixture(t);
            repo.warm();
            const link = repo.path('core', target);
            const outside = join(repo.root, 'outside');
            rmSync(link, { recursive: true, force: true });
            const protectedFile = target === 'dist' ? join(outside, 'keep') : outside;
            repo.save(protectedFile, 'keep');
            symlinkSync(outside, link, target === 'dist' ? 'dir' : 'file');
            assert.equal(repo.run({ full: true }), 1, repo.lines.join('\n'));
            repo.built([], false);
            assert.equal(existsSync(link), true);
            assert.equal(readFileSync(protectedFile, 'utf8'), 'keep');
        });
    }
});
