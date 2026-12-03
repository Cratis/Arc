// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { basename, isAbsolute, relative, sep } from 'node:path';
import type { buildLocalization } from '@cratis/arc/localization/build';
import { normalizePath, type Plugin, type ResolvedConfig } from 'vite';

const catalogEvents = new Set(['add', 'change', 'unlink']);

function localizationInput(root: string, file: string): boolean {
    const path = relative(root, file);
    if (isAbsolute(path) || path.split(sep)[0] === '..') return false;
    return path === 'localization.json' || path.startsWith(`locales${sep}`) || basename(path) === 'messages.en.json';
}

/** Generate an app's localization types and lazy loaders before build and as catalogs change in dev. */
export function localization(): Plugin {
    let config: ResolvedConfig;
    let build: typeof buildLocalization | undefined;
    let previousFiles: readonly string[] = [];

    function generate(generateLocalization: typeof buildLocalization) {
        const result = generateLocalization(config.root, message => config.logger.warn(`cratis-l10n: ${message}`));
        const obsolete = previousFiles.filter(file => !result.generatedFiles.includes(file));
        previousFiles = result.generatedFiles;
        return [...result.changedFiles, ...obsolete];
    }

    return {
        name: 'cratis-localization',
        configResolved(resolved) { config = resolved; },
        async buildStart() {
            build ??= (await import('@cratis/arc/localization/build')).buildLocalization;
            generate(build);
        },
        configureServer(server) {
            server.watcher.on('all', (event, file) => {
                if (!build) return;
                if (!catalogEvents.has(event) || !localizationInput(config.root, file)) return;
                try {
                    const changed = generate(build);
                    for (const path of changed) {
                        const modules = server.moduleGraph.getModulesByFile(normalizePath(path));
                        for (const module of modules ?? []) server.moduleGraph.invalidateModule(module);
                    }
                    if (changed.length > 0) server.ws.send({ type: 'full-reload' });
                } catch (error) {
                    server.config.logger.error(`cratis-l10n: ${error instanceof Error ? error.message : String(error)}`);
                }
            });
        },
    };
}
