// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from './Availability.js';
import { AvailabilityNode } from './AvailabilityNode.js';
import { AvailabilityShape, AvailabilityTree } from './AvailabilityShape.js';
import { PartAvailability } from './PartAvailability.js';

const reserved: readonly string[] = ['isAvailable', 'reason'];

/**
 * Builds the tree to navigate for what is available, from the decision the server last reported.
 *
 * A part answers for itself. A module, feature, sub-feature or slice is available when at least one part below it is, and
 * when it is not, its reason is the reason of the first part below it. Gates and suspensions cascade down from a level to
 * its parts on the server, so a level that is closed or suspended has no part left to use.
 * @param shape The structure of the application, as generated.
 * @param availability What the server reported.
 * @returns The tree, typed like the shape.
 */
export function buildAvailabilityTree<TShape extends AvailabilityShape>(shape: TShape, availability: Availability): AvailabilityTree<TShape> {
    return levelOf(shape, availability, []).node as AvailabilityTree<TShape>;
}

function levelOf(shape: AvailabilityShape, availability: Availability, path: string[]): { node: AvailabilityNode; answers: PartAvailability[] } {
    const node: Record<string, unknown> = {};
    const answers: PartAvailability[] = [];

    for (const [name, child] of Object.entries(shape)) {
        if (reserved.includes(name)) {
            throw new Error(`'${[...path, name].join('.')}' cannot be part of an availability tree: '${name}' is reserved.`);
        }

        if (typeof child === 'string') {
            const answer = availability.availabilityOf(child);
            node[name] = nodeOf([answer]);
            answers.push(answer);
        } else {
            const level = levelOf(child, availability, [...path, name]);
            node[name] = level.node;
            answers.push(...level.answers);
        }
    }

    return { node: Object.assign(node, nodeOf(answers)), answers };
}

function nodeOf(answers: PartAvailability[]): AvailabilityNode {
    const available = answers.find(_ => _.isAvailable);
    if (available !== undefined) {
        return { isAvailable: true };
    }

    return { isAvailable: false, reason: answers.find(_ => _.reason !== undefined)?.reason };
}
