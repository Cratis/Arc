// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { defineTranslations } from '@cratis/arc/localization';

const fallback = { form: { label: 'Name', choices: [{ title: 'First' }] } } as const;
const complete = { nb: { form: { label: 'Navn', choices: [{ title: 'Første' }, { title: 'Andre' }] } } } as const;
const missing = { nb: { form: { label: 'Navn' } } };
const extra = { nb: { form: { label: 'Navn', choices: [{ title: 'Første', description: 'Extra' }] } } };
const wrongLeaf = { nb: { form: { label: ['Navn'], choices: [{ title: 'Første' }] } } };

export function translationTypes() {
    const tree = defineTranslations('en', fallback, complete).forLocale('nb');
    const localizedLabel: string = tree.form.label;
    // @ts-expect-error A pack supplied via a variable still needs every key.
    defineTranslations('en', fallback, missing);
    // @ts-expect-error Extra keys in array elements supplied via variables are rejected.
    defineTranslations('en', fallback, extra);
    // @ts-expect-error An array cannot replace a string.
    defineTranslations('en', fallback, wrongLeaf);
    // @ts-expect-error A direct object literal is also checked for extra keys.
    defineTranslations('en', fallback, { nb: { ...fallback, unexpected: 'extra' } });
    // @ts-expect-error The inferred translation shape is read-only.
    tree.form.label = 'changed';
    return localizedLabel;
}
