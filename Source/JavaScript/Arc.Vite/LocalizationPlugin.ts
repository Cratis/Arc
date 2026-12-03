// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { basename, isAbsolute, relative, resolve, sep } from 'node:path';
import type { buildLocalization } from '@cratis/arc/localization/build';
import { normalizePath, type Plugin, type ResolvedConfig, type ViteDevServer } from 'vite';

const catalogEvents = new Set(['add', 'change', 'unlink']);

function isOutsideRoot(relativePath: string): boolean {
    return isAbsolute(relativePath) || relativePath.split(sep)[0] === '..';
}

function localizationInput(root: string, file: string): boolean {
    const path = relative(root, file);
    if (isOutsideRoot(path)) return false;
    return path === 'localization.json' || path.startsWith(`locales${sep}`) || basename(path) === 'messages.en.json';
}

function watchExternalRoot(server: ViteDevServer, root: string) {
    if (isOutsideRoot(relative(server.config.root, root))) server.watcher.add(root);
}

/** Options for the {@link localization} Vite plugin. */
export interface LocalizationPluginOptions {
    /** Localization project root. Relative paths are resolved against the Vite root, which is also the default. */
    root?: string;
}

/** Generate an app's localization types and lazy loaders before build and as catalogs change in dev. */
export function localization(options: LocalizationPluginOptions = {}): Plugin {
    let config: ResolvedConfig;
    let root: string;
    let build: typeof buildLocalization | undefined;
    let previousFiles: readonly string[] = [];

    function generate(generateLocalization: typeof buildLocalization) {
        const result = generateLocalization(root, message => config.logger.warn(`cratis-l10n: ${message}`));
        const obsolete = previousFiles.filter(file => !result.generatedFiles.includes(file));
        previousFiles = result.generatedFiles;
        return [...result.changedFiles, ...obsolete];
    }

    return {
        name: 'cratis-localization',
        configResolved(resolved) {
            config = resolved;
            root = options.root === undefined ? resolved.root : resolve(resolved.root, options.root);
        },
        async buildStart() {
            build ??= (await import('@cratis/arc/localization/build')).buildLocalization;
            generate(build);
        },
        configureServer(server) {
            server.watcher.on('all', (event, file) => {
                if (!build) return;
                if (!catalogEvents.has(event) || !localizationInput(root, file)) return;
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
            watchExternalRoot(server, root);
        },
    };
}
