// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { IntlMessageFormat } from 'intl-messageformat';
import { normalizeIcuApostrophes } from '../normalizeIcuApostrophes.js';
import { ValidationError } from './project.js';

type Ast = ReturnType<IntlMessageFormat['getAst']>;
// Numeric discriminants from the MF1 AST exposed by IntlMessageFormat.getAst().
const Element = { Argument: 1, Number: 2, Date: 3, Time: 4, Select: 5, Plural: 6 } as const;
type ElementType = typeof Element[keyof typeof Element];

export const scalarArgumentType = 'string | number | boolean';
type ArgumentType = 'number' | 'string' | typeof scalarArgumentType;
export type MessageArguments = ReadonlyMap<string, ArgumentType>;

export function parseMessage(message: string, label: string): Ast {
    try {
        return new IntlMessageFormat(normalizeIcuApostrophes(message), 'en', undefined, { ignoreTag: true, requiresOtherClause: true }).getAst();
    } catch (error) {
        throw new ValidationError(`${label}: invalid ICU MessageFormat (${error instanceof Error ? error.message : String(error)}).`);
    }
}

function* placeholders(nodes: Ast): Generator<[string, ElementType]> {
    for (const node of nodes) {
        switch (node.type) {
            case Element.Select:
            case Element.Plural:
                for (const branch of Object.values(node.options)) yield* placeholders(branch.value);
                yield [node.value, node.type];
                break;
            case Element.Argument:
            case Element.Number:
            case Element.Date:
            case Element.Time:
                yield [node.value, node.type];
        }
    }
}

export function messageArguments(message: string, label: string): MessageArguments {
    const uses = new Map<string, Set<ElementType>>();
    for (const [name, type] of placeholders(parseMessage(message, label))) {
        const types = uses.get(name) ?? new Set<ElementType>();
        types.add(type);
        uses.set(name, types);
    }
    return new Map([...uses.keys()].sort().map(name => {
        const types = uses.get(name)!;
        const numeric = [...types].some(type => type !== Element.Select && type !== Element.Argument);
        const select = types.has(Element.Select);
        if (numeric && select) throw new ValidationError(`${label}: conflicting types for placeholder ${name}.`);
        return [name, numeric ? 'number' : select ? 'string' : scalarArgumentType];
    }));
}
