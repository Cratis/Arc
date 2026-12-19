// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { MessageArguments } from './messageArguments.js';
import { ValidationError, type EnglishCatalogs } from './project.js';

type Group = Map<string, string | Group>;

// A fixed ASCII alphabet, so the names do not change with the Unicode tables of the Node version that runs the build.
const invalidCharacter = /[^A-Za-z0-9_$]/gu;
const validStart = /^[A-Za-z_$]/u;

// Each helper is emitted only when the module uses it, so the module also compiles under noUnusedLocals.
const formatHelper = `import { Globals } from '@cratis/arc';

function format(id: string, values?: Readonly<Record<string, string | number | boolean>>): string {
    return Globals.locale?.getSnapshot().t?.(id, values) ?? id;
}
`;
const exactHelper = `type AllKeys<T> = T extends unknown ? keyof T : never;

/** Rejects a property that the message has no placeholder for, also in one member of a union and when the values come from a variable. */
type Exact<Shape, T> = T & { readonly [K in Exclude<AllKeys<T>, keyof Shape>]: never };
`;

// A private member is neither readable from outside nor part of keyof, so each class hides one name that
// TypeScript would otherwise resolve on Object. A group that has a message with that name leaves the class out.
const inherited = ['constructor', 'hasOwnProperty', 'isPrototypeOf', 'propertyIsEnumerable', 'toLocaleString', 'toString', 'valueOf'];
const hidden = (name: string) => `No${name[0].toUpperCase()}${name.slice(1)}`;
const groupHelper = `${inherited.map(name => `declare class ${hidden(name)} { private ['${name}']: never; }`).join('\n')}

/** A group of accessors: only its own members, none inherited from Object. */
type Group<T> = Readonly<T>
${inherited.map(name => `    & ('${name}' extends keyof T ? unknown : ${hidden(name)})`).join('\n')};

function group<T extends object>(members: T): Group<T> {
    return Object.assign(Object.create(null), members);
}
`;

/** The TypeScript object type of a message's values, or undefined for a message without placeholders. */
export function parameterShape(args: MessageArguments): string | undefined {
    return args.size > 0
        ? `{ ${[...args].map(([name, type]) => `readonly ${JSON.stringify(name)}: ${type}`).join('; ')} }`
        : undefined;
}

/**
 * Maps one message ID segment to an identifier. Every character (Unicode code point) outside
 * `A-Z`, `a-z`, `0-9`, `_` and `$` becomes `_`, and a result that is empty or starts with a digit
 * is prefixed with `_`.
 */
export function accessorName(segment: string): string {
    const name = segment.replace(invalidCharacter, '_');
    return validStart.test(name) ? name : `_${name}`;
}

/** The generated export name and member path below `m` for a message ID. */
export function accessorNames(id: string): { name: string; path: string[] } {
    const path = id.split('.').slice(1).map(accessorName);
    return { name: path.join('_'), path };
}

/** Generates one function per message, named by the ID's path below `app`, and the `m` object that groups them. */
export function generateAccessors(english: EnglishCatalogs, shapes: ReadonlyMap<string, string | undefined>, banner: string): string {
    const { ids, root } = accessorTree(english);
    const functions = [...ids.keys()].sort().map(name => {
        const id = ids.get(name)!;
        const shape = shapes.get(id);
        const template = JSON.stringify(english.messages.get(id)!.message).replaceAll('*/', '*\\/');
        const signature = shape ? `<T extends ${shape}>(values: Exact<${shape}, T>)` : '()';
        return `/** English: ${template} */
export function ${name}${signature}: string {
    return format(${JSON.stringify(id)}${shape ? ', values' : ''});
}
`;
    });
    const helpers = [
        ...(functions.length > 0 ? [formatHelper] : []),
        ...([...ids.values()].some(id => shapes.get(id)) ? [exactHelper] : []),
        groupHelper,
    ];
    return `${banner}\n${[...helpers, ...functions].join('\n')}\nexport const m = ${renderGroup(root, '')};\n`;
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
        const { name, path } = accessorNames(id);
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

function renderGroup(members: Group, indent: string): string {
    const lines = [...members.keys()].sort().map(name => {
        const child = members.get(name)!;
        // A plain __proto__ key would set the prototype of the object literal instead of a property.
        const key = name === '__proto__' ? "['__proto__']" : name;
        return `${indent}    ${key}: ${typeof child === 'string' ? child : renderGroup(child, `${indent}    `)},\n`;
    });
    // The annotation lets a bundler drop the group, and with it the accessors, when nothing reads it.
    return `/* @__PURE__ */ group({${lines.length > 0 ? `\n${lines.join('')}${indent}` : ''}})`;
}
