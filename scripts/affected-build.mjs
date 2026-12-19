// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Opt-in local helper: builds with the analyzers limited to what your uncommitted and committed changes reach. It reuses the
// scope the pull request build uses (analyzer-scope.mjs), so the affected projects and everything that references them are
// analyzed and every other project is only compiled. Nothing in CI or in the build props calls it, and it is not a validation
// gate: the full analyzer run on main and in the pull request legs stays as strict as before.
//
// Usage: node scripts/affected-build.mjs [--base <ref>] [-- <command>]
// Without a command it prints a shell assignment of CratisAnalyzerProjects (nothing when the scope is full, so a build
// without it is unchanged). With a command, such as `-- dotnet build Source/DotNET/Arc.Core`, it runs the command with
// CratisAnalyzerProjects in its environment. The list goes through the environment, as in the pull request build, because
// MSBuild splits a -p: value at its semicolons.
import { spawnSync, execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { computeScope, loadProjects, loadShard2 } from './analyzer-scope.mjs';

/** Merges the lines of the tracked diff and the untracked files into one list of changed paths. */
export function changedPaths(diff, untracked) {
    const lines = `${diff}\n${untracked}`.split('\n').map(line => line.trim()).filter(line => line.length > 0);
    return [...new Set(lines)];
}

/** The environment that limits the analyzers to a scope, or no variables when the scope is full. */
export function analyzerEnvironment(scope) {
    return scope.mode === 'affected' ? { CratisAnalyzerProjects: `;${scope.names.join(';')};` } : {};
}

/** The environment as POSIX shell assignments, each value single-quoted so its semicolons stay part of it. */
export function shellAssignments(environment) {
    return Object.entries(environment).map(([name, value]) => `export ${name}='${value.replaceAll("'", "'\\''")}'`).join('\n');
}

const git = (...args) => execFileSync('git', args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });

function resolveBase(requested) {
    return requested ?? git('merge-base', 'HEAD', 'origin/main').trim();
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
    const separator = process.argv.indexOf('--');
    const flags = separator >= 0 ? process.argv.slice(2, separator) : process.argv.slice(2);
    const command = separator >= 0 ? process.argv.slice(separator + 1) : [];
    const baseIndex = flags.indexOf('--base');
    let scope;
    try {
        const base = resolveBase(baseIndex >= 0 ? flags[baseIndex + 1] : undefined);
        const changed = changedPaths(
            git('diff', '--name-only', '--no-renames', base),
            git('ls-files', '--others', '--exclude-standard'));
        scope = computeScope(changed, loadProjects(), loadShard2());
    } catch (error) {
        // Never narrow the analysis because the changes could not be read.
        console.error(`Could not compute the affected projects, analyzing everything: ${error.message}`);
        scope = { mode: 'full', names: [], shards: [1, 2] };
    }

    const environment = analyzerEnvironment(scope);
    console.error(scope.mode === 'affected' ? `Analyzing ${scope.names.length} affected project(s): ${scope.names.join(', ')}` : 'Analyzing every project (full scope).');
    if (command.length === 0) {
        console.log(shellAssignments(environment));
    } else {
        process.exit(spawnSync(command[0], command.slice(1), { stdio: 'inherit', env: { ...process.env, ...environment } }).status ?? 1);
    }
}
