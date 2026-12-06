// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parseMessage } from './messageArguments.js';
import { ValidationError } from './project.js';

type Program = Instruction[];
type Instruction = ['text' | 'arg' | 'number', string] | ['pound'] | ['select' | 'plural', string, Record<string, Program>];

/** Compile only the portable MF1 subset; the ordinary browser build accepts richer messages. */
export function portableMessage(message: string, label: string): Program {
    const unsupported = () => new ValidationError(`${label}: unsupported portable message syntax.`);
    function compile(nodes: ReturnType<typeof parseMessage>, depth: number): Program {
        if (depth > 24) throw new ValidationError(`${label}: portable messages allow at most 24 nested branches.`);
        return nodes.map(node => {
            switch (node.type) {
                case 0: return ['text', node.value];
                case 1: return ['arg', node.value];
                case 2: if (!node.style) return ['number', node.value]; break;
                case 7: return ['pound'];
                case 5:
                case 6: {
                    if (node.type === 6 && (node.offset !== 0 || node.pluralType !== 'cardinal')) break;
                    const branches = Object.keys(node.options).sort().map(key => {
                        if (node.type === 6 && key.startsWith('=')) {
                            const number = Number(key.slice(1));
                            if (!Number.isSafeInteger(number) || key !== `=${number}`) throw new ValidationError(`${label}: noncanonical exact selector ${key}.`);
                        }
                        return [key, compile(node.options[key].value, depth + 1)];
                    });
                    return [node.type === 5 ? 'select' : 'plural', node.value, Object.fromEntries(branches)];
                }
            }
            throw unsupported();
        });
    }
    return compile(parseMessage(message, label), 0);
}
