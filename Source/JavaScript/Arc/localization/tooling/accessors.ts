// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { MessageArguments } from './messageArguments.js';
import { ValidationError, type EnglishCatalogs } from './project.js';

type Group = Map<string, string | Group>;

const invalidCharacter = /[^\p{ID_Continue}$]/gu;
const validStart = /^[\p{ID_Start}$_]/u;

/** The TypeScript object type of a message's values, or undefined for a message without placeholders. */
export function parameterShape(args: MessageArguments): string | undefined {
    return args.size > 0
        ? `{ ${[...args].map(([name, type]) => `readonly ${JSON.stringify(name)}: ${type}`).join('; ')} }`
        : undefined;
}

/**
 * Maps one message ID segment to an identifier. A character that cannot be part of an identifier
 * becomes `_`, and a result that cannot start an identifier is prefixed with `_`.
 */
export function accessorName(segment: string): string {
    const name = segment.replace(invalidCharacter, '_');
    return validStart.test(name) ? name : `_${name}`;
}

/** Generates one function per message, named by the ID's path below `app`, and the `m` object that groups them. */
export function generateAccessors(english: EnglishCatalogs, shapes: ReadonlyMap<string, string | undefined>, banner: string): string {
    const { ids, root } = accessorTree(english);
    const functions = [...ids.keys()].sort().map(name => {
        const id = ids.get(name)!;
        const shape = shapes.get(id);
        const template = JSON.stringify(english.messages.get(id)!.message).replaceAll('*/', '*\\/');
        return `/** English: ${template} */
export function ${name}(${shape ? `values: ${shape}` : ''}): string {
    return format(${JSON.stringify(id)}${shape ? ', values' : ''});
}\n`;
    });
    const runtime = functions.length === 0 ? '' : `
import { Globals } from '@cratis/arc';

function format(id: string, values?: Readonly<Record<string, string | number | boolean>>): string {
    return Globals.locale?.getSnapshot().t?.(id, values) ?? id;
}

${functions.join('\n')}`;
    return `${banner}${runtime}\nexport const m = {${renderGroup(root, '    ')}} as const;\n`;
}

/** Places every message ID in the tree of `m`, failing when two IDs need the same name. */
function accessorTree(english: EnglishCatalogs): { ids: Map<string, string>; root: Group } {
    const ids = new Map<string, string>();
    const root: Group = new Map();
    const describe = (id: string) => `${id} (${english.messages.get(id)!.file})`;
    const conflict = (first: string, second: string, reason: string) =>
        new ValidationError(`Message IDs ${describe(first)} and ${describe(second)} ${reason}; rename one of them.`);
    const sharedName = (taken: string | Group, id: string, name: string) =>
        conflict(ids.get(firstAccessor(taken))!, id, `need ${name} to be both a message and a group of messages`);

    for (const id of [...english.messages.keys()].sort()) {
        const path = id.split('.').slice(1).map(accessorName);
        const name = path.join('_');
        const duplicate = ids.get(name);
        if (duplicate) throw conflict(duplicate, id, `both map to the accessor ${name}`);
        ids.set(name, id);

        const leaf = path.pop()!;
        const group = path.reduce((parent, segment) => {
            const child = parent.get(segment) ?? new Map();
            if (typeof child === 'string') throw sharedName(child, id, segment);
            parent.set(segment, child);
            return child;
        }, root);
        const existing = group.get(leaf);
        if (existing) throw sharedName(existing, id, leaf);
        group.set(leaf, name);
    }
    return { ids, root };
}

function firstAccessor(node: string | Group): string {
    return typeof node === 'string' ? node : firstAccessor(node.values().next().value!);
}

function renderGroup(group: Group, indent: string): string {
    const lines = [...group.keys()].sort().map(name => {
        const child = group.get(name)!;
        // A plain __proto__ key would set the prototype of the object literal instead of a property.
        const key = name === '__proto__' ? "['__proto__']" : name;
        const value = typeof child === 'string' ? child : `{${renderGroup(child, `${indent}    `)}${indent}}`;
        return `${indent}${key}: ${value},\n`;
    });
    return lines.length > 0 ? `\n${lines.join('')}` : '';
}
