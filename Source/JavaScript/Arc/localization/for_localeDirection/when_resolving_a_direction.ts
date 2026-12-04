// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { localeDirection } from '../index.js';

describe('when resolving a direction', () => {
    it.each([
        ['ar', 'rtl'], ['he', 'rtl'], ['fa', 'rtl'], ['az-Arab', 'rtl'],
        ['en', 'ltr'], ['nb-NO', 'ltr'], ['zh-Hant', 'ltr'], ['not a tag', 'ltr'],
    ] as const)('gives %s the direction %s', (tag, direction) => {
        expect(localeDirection(tag)).toBe(direction);
    });
});
