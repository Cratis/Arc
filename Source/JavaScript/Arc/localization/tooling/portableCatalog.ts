// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { join, resolve } from 'node:path';
import { compatibleArguments } from './check.js';
import { localeIndex, localeProfiles, unicodeNotice } from './cldrData.js';
import { messageArguments } from './messageArguments.js';
import { platformTemplates, requireLocalizationNode } from './packs.js';
import { portableMessage } from './portableMessage.js';
import { fileExists, localeChain, readDictionary, readEnglish, readProject, ValidationError, writeText, type Dictionary } from './project.js';

export function numberProfile(tag: string): unknown {
    const match = localeChain(tag).find(candidate => Object.hasOwn(localeIndex, candidate));
    if (!match) throw new ValidationError(`${tag}: no pinned CLDR number profile.`);
    return localeProfiles[localeIndex[match]];
}

// The portable artifact carries base tags only; the .NET reader rejects extensions and private-use subtags.
function catalogTag(tag: string): string {
    return new Intl.Locale(tag).baseName;
}

function layer(locale: string, source: 'app' | 'builtin', entries: [string, string, string][]) {
    const messages = Object.fromEntries(entries.sort(([a], [b]) => a < b ? -1 : a > b ? 1 : 0).map(([id, message, file]) =>
        [id, portableMessage(message, `${file}: ${id}`)]));
    const largest = entries.reduce((best, [id, message, file]) => message.length > best.size ? { label: `${file}: ${id}`, size: message.length } : best, { label: '', size: -1 });
    return { data: { locale, source, messages }, largest };
}

function translation(locale: string, file: string, source: Dictionary) {
    const entries = Object.entries(readDictionary(file)).map(([id, message]): [string, string, string] => {
        const label = `${file}: ${id}`;
        if (!Object.hasOwn(source, id)) throw new ValidationError(`${label}: unknown message ID.`);
        const signature = messageArguments(message, label);
        if (!compatibleArguments(signature, messageArguments(source[id], id))) {
            throw new ValidationError(`${label}: changed placeholder names or types.`);
        }
        return [id, message, file];
    });
    return layer(locale, 'app', entries);
}

/** Build the versioned .NET artifact instead of generating browser loaders. No locale pack discovery. */
export function buildPortableCatalog(root: string, output: string): void {
    requireLocalizationNode();
    const project = readProject(root);
    const english = readEnglish(project);
    const builtin = platformTemplates(project, 'arc', message => { throw new ValidationError(message); });
    if (!builtin) throw new ValidationError('Cannot locate built-in Arc English catalog.');
    for (const [id, { file, message }] of english.messages) messageArguments(message, `${file}: ${id}`);
    const layers = [
        layer('en', 'builtin', Object.entries(builtin.messages).map(([id, message]) => [id, message, 'Arc English'])),
        layer('en', 'app', [...english.messages].map(([id, { message, file }]) => [id, message, file])),
    ];
    for (const tag of [...new Set(project.languages.flatMap(localeChain))].sort()) {
        if (tag === 'en') continue;
        for (const namespace of [...english.features.keys(), 'overrides'].sort()) {
            const file = join(root, 'locales', tag, `${namespace}.json`);
            if (!fileExists(file)) continue;
            const feature = english.features.get(namespace);
            const components = !feature && Object.keys(readDictionary(file)).some(id => id.startsWith('components.'))
                ? platformTemplates(project, 'components', message => { throw new ValidationError(message); }) : undefined;
            layers.push(translation(catalogTag(tag), file, feature?.messages ?? { ...builtin.messages, ...components?.messages }));
        }
    }
    const profiles = Object.fromEntries([...new Set(layers.map(item => item.data.locale))].sort().map(tag => [tag, numberProfile(tag)]));
    const artifact = { version: 1, unicodeNotice, defaultLocale: catalogTag(project.defaultLocale), profiles, layers: layers.map(layer => layer.data) };
    const text = `${JSON.stringify(artifact, undefined, 2)}\n`;
    if (Buffer.byteLength(text) > 1048576) {
        const largest = layers.map(layer => layer.largest).reduce((a, b) => a.size >= b.size ? a : b);
        throw new ValidationError(`${output}: portable catalog exceeds 1 MiB (largest source message: ${largest.label}).`);
    }
    writeText(resolve(root, output), text);
}
