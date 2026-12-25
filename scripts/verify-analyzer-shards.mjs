// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// The analyzer build is split into two shards by the project list in Directory.Build.props. Every project outside
// the list is in shard 1, so no project can be left out; what can go wrong is a listed name that no longer matches a
// project, which silently moves nothing and unbalances the shards. This fails on such a name.
//
// Each framework leg analyzes the shipped libraries for its own framework only and leaves the frameworks listed in
// CratisAnalyzerFrameworks to their own legs. A listed framework without a leg would never be analyzed, so this also
// fails unless the list and the analyzers matrix in dotnet-build.yml name the same frameworks.
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';

const props = readFileSync('Directory.Build.props', 'utf8');
const listed = /<CratisAnalyzerShard2Projects>([^<]*)<\/CratisAnalyzerShard2Projects>/.exec(props);
if (!listed) {
    console.error('Directory.Build.props does not define CratisAnalyzerShard2Projects.');
    process.exit(1);
}

const names = listed[1].split(';').map(name => name.trim()).filter(name => name.length > 0);
const projects = new Set(
    [...readFileSync('Arc.slnx', 'utf8').matchAll(/Path="([^"]+\.csproj)"/g)]
        .map(match => basename(match[1].replaceAll('\\', '/'), '.csproj')));

const unknown = names.filter(name => !projects.has(name));
const duplicated = names.filter((name, index) => names.indexOf(name) !== index);

for (const name of unknown) console.error(`Analyzer shard 2 lists '${name}', which is not a project in Arc.slnx.`);
for (const name of duplicated) console.error(`Analyzer shard 2 lists '${name}' more than once.`);

const frameworkList = /<CratisAnalyzerFrameworks>([^<]*)<\/CratisAnalyzerFrameworks>/.exec(props);
const frameworks = (frameworkList?.[1] ?? '').split(';').filter(name => name.length > 0).sort();
const analyzersJob = /^ {2}analyzers:\n(?:(?: {3,}.*)?\n)*/m.exec(readFileSync('.github/workflows/dotnet-build.yml', 'utf8'));
const matrix = /^ +spec-framework: \[([^\]]*)\]/m.exec(analyzersJob?.[0] ?? '');
const legs = (matrix?.[1] ?? '').split(',').map(name => name.trim()).filter(name => name.length > 0).sort();
const frameworksDiffer = frameworks.length === 0 || frameworks.join() !== legs.join();
if (frameworksDiffer) {
    console.error(`CratisAnalyzerFrameworks is '${frameworks.join(', ')}', but the analyzers matrix runs '${legs.join(', ')}'.`);
}

if (frameworksDiffer || names.length === 0 || unknown.length > 0 || duplicated.length > 0) {
    process.exit(1);
}

console.log(`Analyzer shard 2 lists ${names.length} projects; the other ${projects.size - names.length} are in shard 1.`);
