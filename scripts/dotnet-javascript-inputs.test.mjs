// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// ProxyGenerator.Specs builds the Arc JavaScript packages and runs generated proxies against them, so a change to
// any of those inputs must run the .NET build. This keeps the path filters in sync with the project's inputs.

import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const read = path => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');
const project = read('Source/DotNET/Tools/ProxyGenerator.Specs/ProxyGenerator.Specs.csproj');
const pullRequests = read('.github/workflows/pull-requests.yml');
const dotnetBuild = read('.github/workflows/dotnet-build.yml');

const projectDirectory = 'Source/DotNET/Tools/ProxyGenerator.Specs/';

function normalize(path) {
    const parts = [];
    for (const part of path.split('/')) {
        if (part === '..') parts.pop();
        else if (part !== '.' && part !== '') parts.push(part);
    }
    return parts.join('/');
}

function properties() {
    const result = {};
    for (const name of ['ArcJavaScriptPath', 'ArcReactJavaScriptPath', 'ArcJavaScriptRoot']) {
        const match = project.match(new RegExp(`<${name}>\\$\\(MSBuildThisFileDirectory\\)([^<]*)</${name}>`));
        assert.ok(match, `${name} must be defined relative to the project directory`);
        result[name] = normalize(projectDirectory + match[1]);
    }
    return result;
}

// Every path filter entry the project's JavaScript inputs require: a package directory glob for files inside a
// package, the exact file for inputs at the repository root.
function requiredFilters() {
    const values = properties();
    const packages = [values.ArcJavaScriptPath, values.ArcReactJavaScriptPath];
    const includes = [...project.matchAll(/<_Arc(?:React)?JavaScriptInput Include="([^"]*)"/g)].map(match => match[1]);
    assert.ok(includes.length > 0, 'the project must declare its JavaScript inputs');
    const required = new Set();
    for (const include of includes) {
        for (const item of include.split(';')) {
            // Item references and build stamps are produced from inputs listed elsewhere.
            if (item.startsWith('@(') || /^\$\(\w+Stamp\)$/.test(item)) continue;
            const path = normalize(item.replace(/\$\((\w+)\)/g, (_, name) => {
                assert.ok(name in values, `unknown property ${name} in a JavaScript input`);
                return values[name];
            }));
            const owner = packages.find(directory => path === directory || path.startsWith(`${directory}/`));
            required.add(owner ? `${owner}/**` : path);
        }
    }
    return [...required].sort();
}

function entries(block) {
    return [...block.matchAll(/^\s*- "([^"]+)"$/gm)].map(match => match[1]);
}

function pullRequestFilter() {
    const lines = pullRequests.split('\n');
    const start = lines.findIndex(line => line === '            dotnet:');
    assert.ok(start >= 0, 'the changes job must have a dotnet filter');
    const end = lines.findIndex((line, index) => index > start && /^ {12}[\w-]+:$/.test(line));
    return entries(lines.slice(start + 1, end).join('\n'));
}

function pushPaths() {
    const push = dotnetBuild.slice(dotnetBuild.indexOf('\n  push:\n'), dotnetBuild.indexOf('\n  workflow_call:'));
    assert.match(push, /\n {4}paths:\n/, 'the push trigger must have paths');
    return entries(push.slice(push.indexOf('\n    paths:\n')));
}

test('the project still builds both Arc JavaScript packages and the root inputs', () => {
    assert.deepEqual(properties(), {
        ArcJavaScriptPath: 'Source/JavaScript/Arc',
        ArcReactJavaScriptPath: 'Source/JavaScript/Arc.React',
        ArcJavaScriptRoot: ''
    });
    assert.deepEqual(requiredFilters(), [
        'Source/JavaScript/Arc.React/**',
        'Source/JavaScript/Arc/**',
        'global.d.ts',
        'package.json',
        'rollup.config.mjs',
        'test.d.ts',
        'tsconfig.json',
        'yarn.lock'
    ]);
});

test('pull requests that change a JavaScript input run the .NET build', () => {
    const filter = pullRequestFilter();
    for (const path of requiredFilters()) assert.ok(filter.includes(path), `the dotnet filter is missing ${path}`);
    assert.ok(!filter.includes('Source/JavaScript/**'), 'other JavaScript packages must not run the .NET build');
});

test('pushes to main that change a JavaScript input run the .NET build', () => {
    const paths = pushPaths();
    for (const path of requiredFilters()) assert.ok(paths.includes(path), `the push paths are missing ${path}`);
    assert.ok(!paths.includes('Source/JavaScript/**'), 'other JavaScript packages must not run the .NET build');
});
