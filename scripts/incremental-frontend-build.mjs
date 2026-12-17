// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Opt-in local frontend build: reuses verified workspace outputs and runs the usual
// yarn build only where needed. CI never calls this script and still runs yarn ci.
import { execFileSync, spawnSync } from 'node:child_process';
import { createHash, randomUUID } from 'node:crypto';
import { globSync, lstatSync, mkdirSync, readFileSync, readdirSync, realpathSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, isAbsolute, join, posix, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const getPublishPlan = createRequire(import.meta.url)('./workspace-publish-order.cjs');
const stampPath = 'node_modules/.cache/cratis-incremental-frontend-build/stamps.json';
const sharedPaths = [
    'package.json', 'yarn.lock', '.yarnrc.yml', 'tsconfig.json', 'rollup.config.mjs',
    'global.d.ts', 'test.d.ts', 'scripts/incremental-frontend-build.mjs', 'scripts/workspace-publish-order.cjs'
];
const isBuildInfo = path => path.endsWith('.tsbuildinfo');
const sha256 = value => createHash('sha256').update(value).digest('hex');
const hashList = entries => sha256(JSON.stringify(entries));
const readJson = path => JSON.parse(readFileSync(path, 'utf8'));
const sorted = values => [...new Set(values)].sort();
const isMissing = error => error.code === 'ENOENT' || error.code === 'ENOTDIR';

function hashFile(path) {
    try {
        return sha256(readFileSync(path));
    } catch (error) {
        if (!isMissing(error)) throw error;
        return undefined;
    }
}

export function fingerprintShared(root) {
    return hashList([process.version, ...sharedPaths.map(path => [path, hashFile(join(root, path)) ?? 'missing'])]);
}

function listYarnWorkspaces(root) {
    const stdout = execFileSync('yarn', ['workspaces', 'list', '--json'], { cwd: root, encoding: 'utf8' });
    return stdout.trim().split('\n').map(line => JSON.parse(line).location);
}

function listWorkspaceManifests(root) {
    // If Yarn's listing fails, recover the inventory from the same root globs, not old stamps.
    const { workspaces } = readJson(join(root, 'package.json'));
    const patterns = workspaces.filter(pattern => !pattern.startsWith('!')).map(pattern => `${pattern}/package.json`);
    const negations = workspaces.filter(pattern => pattern.startsWith('!')).map(pattern => pattern.slice(1));
    const exclude = ['**/node_modules', '**/.git', '**/.yarn', ...negations];
    return globSync(patterns, { cwd: root, exclude }).map(path => dirname(path).split(sep).join('/'));
}

function assertInside(directory, path) {
    const delta = relative(directory, path);
    const outside = isAbsolute(delta) || delta.split(sep, 1)[0] === '..';
    if (!delta || outside) throw new Error(`Refusing path outside ${directory}: ${path}`);
}

function assertSafePath(directory, path) {
    assertInside(directory, path);
    try {
        lstatSync(path);
    } catch (error) {
        if (isMissing(error)) return;
        throw error;
    }
    assertInside(realpathSync(directory), realpathSync(path));
}

function readWorkspaces(root, locations) {
    const packages = new Map();
    for (const location of locations) {
        if (location === '.') continue;
        const directory = resolve(root, location);
        assertSafePath(root, directory);
        const manifest = readJson(join(directory, 'package.json'));
        if (!manifest.name || packages.has(manifest.name)) throw new Error(`Invalid workspace name at ${location}`);
        packages.set(manifest.name, { name: manifest.name, location, directory, manifest });
    }
    return packages;
}

function workspaceGraph(root, locations) {
    const packages = readWorkspaces(root, locations);
    const { names, dependencies } = getPublishPlan(new Map([...packages].map(([name, entry]) => [name, entry.manifest])));
    const buildable = ([, { manifest }]) => manifest.private !== true && Object.hasOwn(manifest.scripts ?? {}, 'build');
    const workspaces = new Map([...packages].filter(buildable));
    const order = names.filter(name => workspaces.has(name));
    if (order.length === 0) throw new Error('No buildable workspaces discovered');
    return {
        workspaces, order,
        dependencies: new Map(order.map(name => [name, dependencies.get(name).filter(dep => workspaces.has(dep))]))
    };
}

function discover(root, listWorkspaces, log) {
    try {
        return { graph: workspaceGraph(root, listWorkspaces(root)), unknown: false };
    } catch (error) {
        log(`Workspace discovery failed; treating all changes as unknown: ${error.message}`);
        return { graph: workspaceGraph(root, listWorkspaceManifests(root)), unknown: true };
    }
}

function listGitInputs(root, location) {
    return execFileSync('git', ['ls-files', '-z', '-c', '-o', '--exclude-standard', '--', location], {
        cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024
    }).split('\0').filter(Boolean);
}

function isWorkspaceInput(path, location) {
    return path !== `${location}/dist` && !path.startsWith(`${location}/dist/`) && !path.split('/').includes('node_modules');
}

export function fingerprintInputs(root, location, listInputs = listGitInputs) {
    const paths = sorted(listInputs(root, location)).filter(path => isWorkspaceInput(path, location));
    return Object.fromEntries(paths.map(path => [path, hashFile(join(root, path))]).filter(([, hash]) => hash !== undefined));
}

function* outputPaths(root, directory, inDist = false, workspaceRoot = true) {
    for (const entry of readdirSync(join(root, directory), { withFileTypes: true })) {
        const path = posix.join(directory, entry.name);
        const dist = inDist || (workspaceRoot && entry.name === 'dist');
        if (entry.isDirectory()) {
            if (dist || entry.name !== 'node_modules') yield* outputPaths(root, path, dist, false);
        } else if (dist || isBuildInfo(path)) {
            yield path;
        }
    }
}

export function fingerprintOutputs(root, workspace) {
    return Object.fromEntries(sorted(outputPaths(root, workspace.location)).map(path => {
        const file = join(root, path);
        assertSafePath(workspace.directory, file);
        const hash = hashFile(file);
        if (hash === undefined) throw new Error(`Output disappeared while hashing: ${path}`);
        return [path, hash];
    }));
}

function readInputs(root, graph, listInputs, log) {
    try {
        return new Map(graph.order.map(name => [name, fingerprintInputs(root, graph.workspaces.get(name).location, listInputs)]));
    } catch (error) {
        log(`Input listing failed; treating all changes as unknown: ${error.message}`);
        return null;
    }
}

function collectCurrent({ root, graph, shared, inputs, discoveryUnknown }) {
    const workspaces = new Map();
    for (const name of graph.order) {
        const files = inputs?.get(name);
        const dependencyFingerprints = graph.dependencies.get(name).map(dep => [dep, workspaces.get(dep).fingerprint]);
        let outputs;
        try {
            outputs = fingerprintOutputs(root, graph.workspaces.get(name));
        } catch {
            outputs = null; // Unreadable or unsafe outputs cannot be verified.
        }
        workspaces.set(name, { inputs: files, outputs, fingerprint: hashList([shared, files, dependencyFingerprints]) });
    }
    return { shared, unknown: discoveryUnknown || !inputs, workspaces };
}

const isRecord = value => value !== null && typeof value === 'object' && !Array.isArray(value);

function readStamp(root) {
    try {
        const stamp = readJson(join(root, stampPath));
        const validWorkspace = entry => isRecord(entry) && typeof entry.fingerprint === 'string' &&
            isRecord(entry.inputs) && isRecord(entry.outputs);
        return stamp?.version === 1 && typeof stamp.shared === 'string' && isRecord(stamp.workspaces) &&
            Object.values(stamp.workspaces).every(validWorkspace) ? stamp : null;
    } catch {
        return null;
    }
}

function writeStamp(root, stamp) {
    const target = join(root, stampPath);
    const temporary = `${target}.${randomUUID()}.tmp`;
    mkdirSync(dirname(target), { recursive: true });
    try {
        writeFileSync(temporary, JSON.stringify(stamp) + '\n', { flag: 'wx' });
        renameSync(temporary, target);
    } finally {
        rmSync(temporary, { force: true });
    }
}

function outputProblem(previous, current) {
    if (!current) return 'outputs could not be verified';
    if (!Object.keys(previous).some(isBuildInfo)) return 'no build-info recorded';
    const changed = sorted([...Object.keys(previous), ...Object.keys(current)]).find(path => previous[path] !== current[path]);
    if (changed) return `output changed: ${changed}`;
}

function wipeReason({ full, stamps, previous, current, workspace }) {
    if (full) return '--full requested';
    if (stamps?.version !== 1) return 'no valid stamp';
    if (stamps.shared !== current.shared) return 'shared inputs changed';
    if (!previous) return 'workspace not stamped';
    if (current.unknown) return 'unknown changes';
    const deleted = Object.keys(previous.inputs).find(path => !Object.hasOwn(workspace.inputs, path));
    if (deleted) return `input deleted: ${deleted}`;
    return outputProblem(previous.outputs, workspace.outputs);
}

export function planBuild({ order, dependencies, stamps, current, full }) {
    const scheduled = new Set();
    return order.map(name => {
        const previous = stamps?.workspaces?.[name];
        const workspace = current.workspaces.get(name);
        const wipe = wipeReason({ full, stamps, previous, current, workspace });
        if (wipe) {
            scheduled.add(name);
            return { name, action: 'wipe+build', reason: wipe };
        }
        const changed = Object.keys(workspace.inputs).find(path => workspace.inputs[path] !== previous.inputs[path]);
        const dependency = dependencies.get(name).find(dep => scheduled.has(dep));
        const reason = changed ? `input changed: ${changed}` : dependency ? `dependency ${dependency} rebuilt` :
            workspace.fingerprint !== previous.fingerprint ? 'dependency fingerprint changed' : null;
        if (reason) {
            scheduled.add(name);
            return { name, action: 'build', reason };
        }
        return { name, action: 'skip', reason: 'up to date, outputs verified' };
    });
}

function wipeWorkspace(root, workspace) {
    const { directory, location } = workspace;
    assertSafePath(root, directory);
    const dist = join(directory, 'dist');
    const targets = [dist, ...[...outputPaths(root, location)].filter(isBuildInfo).map(path => join(root, path))];
    for (const path of targets) assertSafePath(directory, path);
    rmSync(dist, { recursive: true, force: true });
    for (const path of targets.slice(1)) rmSync(path, { force: true });
}

function defaultBuild({ directory }) {
    const result = spawnSync('yarn', ['build'], { cwd: directory, stdio: 'inherit' });
    if (result.error) throw result.error;
    return result.status ?? 1;
}

function invalidateFailedBuild(stamp, graph, failed) {
    const invalid = new Set([failed]);
    for (const name of graph.order) {
        if (graph.dependencies.get(name).some(dep => invalid.has(dep))) invalid.add(name);
        if (invalid.has(name)) delete stamp.workspaces[name];
    }
}

function buildWorkspace({ root, graph, build, log }, step, { stamp, current }) {
    const { name, action } = step;
    const workspace = graph.workspaces.get(name);
    const started = performance.now();
    if (action === 'wipe+build') wipeWorkspace(root, workspace);
    let status;
    try {
        status = build(workspace);
        if (status === 0) {
            const outputs = fingerprintOutputs(root, workspace);
            if (!current.unknown) stamp.workspaces[name] = { ...current.workspaces.get(name), outputs };
        }
    } catch (error) {
        log(`${name}: ${error.message}`);
        status = 1;
    }
    log(`${name}: build time ${elapsed(started)}`);
    if (status !== 0) {
        log(`${name}: build failed (${status})`);
        invalidateFailedBuild(stamp, graph, name);
    }
    // Unknown inputs must not turn into an apparently valid stamp on the next run.
    writeStamp(root, stamp);
    return status;
}

function preparePass({ root, graph, full, discoveryUnknown, listInputs, log }) {
    const stamps = readStamp(root);
    const shared = fingerprintShared(root);
    const inputs = readInputs(root, graph, listInputs, log);
    const current = collectCurrent({ root, graph, shared, inputs, discoveryUnknown });
    const plan = planBuild({ ...graph, stamps, current, full });
    const retained = !current.unknown && stamps?.shared === shared ? stamps.workspaces : {};
    const stamp = { version: 1, shared, workspaces: { __proto__: null, ...retained } };
    return { plan, current, stamp };
}

function runBuildPass(options) {
    const { plan, current, stamp } = preparePass(options);
    for (const step of plan) options.log(`${step.name}: ${step.action} — ${step.reason}`);
    if (options.dryRun) return 0;
    for (const step of plan) {
        if (step.action === 'skip') continue;
        const status = buildWorkspace(options, step, { stamp, current });
        if (status !== 0) return status;
    }
    return 0;
}

function snapshot(root, graph) {
    const entries = graph.order.flatMap(name => Object.entries(fingerprintOutputs(root, graph.workspaces.get(name))));
    return Object.fromEntries(entries.filter(([path]) => !isBuildInfo(path)));
}

function compareOutputs(root, graph, incremental, log) {
    const clean = snapshot(root, graph);
    const differences = sorted([...Object.keys(incremental), ...Object.keys(clean)])
        .filter(path => incremental[path] !== clean[path]);
    for (const path of differences) log(`Output differs from clean build: ${path}`);
    if (differences.length === 0) log('Incremental outputs match the clean build');
    return differences.length === 0 ? 0 : 1;
}

const elapsed = start => `${((performance.now() - start) / 1000).toFixed(3)} s`;

export function runIncrementalBuild({ root, listWorkspaces = listYarnWorkspaces, listInputs = listGitInputs,
    build = defaultBuild, log = console.log, full = false, dryRun = false, compareClean = false }) {
    const started = performance.now();
    try {
        root = realpathSync(root);
        const { graph, unknown } = discover(root, listWorkspaces, log);
        const options = { root, graph, dryRun, discoveryUnknown: unknown, listInputs, build, log };
        const status = runBuildPass({ ...options, full: full && !compareClean });
        if (status !== 0) return status;
        if (dryRun || !compareClean) return 0;
        const incremental = snapshot(root, graph);
        const cleanStatus = runBuildPass({ ...options, full: true });
        return cleanStatus !== 0 ? cleanStatus : compareOutputs(root, graph, incremental, log);
    } catch (error) {
        log(error.message);
        return 1;
    } finally {
        log(`Total execution time: ${elapsed(started)}`);
    }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
    const { values } = parseArgs({ options: {
        'dry-run': { type: 'boolean' }, full: { type: 'boolean' }, 'compare-clean': { type: 'boolean' }
    } });
    process.exitCode = runIncrementalBuild({
        root: process.cwd(), full: values.full, dryRun: values['dry-run'], compareClean: values['compare-clean']
    });
}
