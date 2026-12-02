// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { defineTranslations } from '../index.js';

const catalogue = defineTranslations('en', { title: 'Name' }, {
    nb: { title: 'Navn' },
    'nb-NO': { title: 'Fullt navn' },
    'zh-Hant': { title: '姓名' },
});

it.each([
    ['NB-no', 'Fullt navn'],
    ['nb-NO-u-ca-gregory', 'Fullt navn'],
    ['nb-SE', 'Navn'],
    ['zh-Hant-TW', '姓名'],
    ['de-CH', 'Name'],
    ['not_a_tag', 'Name'],
])('resolves %s to the most specific available pack or the fallback', (locale, title) => {
    expect(catalogue.forLocale(locale)).toEqual({ title });
});
