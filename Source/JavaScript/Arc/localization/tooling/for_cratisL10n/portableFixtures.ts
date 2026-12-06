// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { unicodeNotice } from '../cldrData.js';
import { numberProfile } from '../portableCatalog.js';
import { portableMessage } from '../portableMessage.js';
import { ValidationError } from '../project.js';

interface Layer { locale: string; source: string; messages: Record<string, string> }
export interface PortableCase { id: string; category: string; default?: string; locale?: string; message?: string; catalogs?: Layer[] }

export function compileVectors(vectors: readonly PortableCase[], builtin: Record<string, string>) {
    const profiles = new Map<string, unknown>();
    function layer({ locale, source, messages }: Layer) {
        profiles.set(locale, numberProfile(locale));
        const compiled = Object.entries(messages).flatMap(([id, text]) => {
            try { return [[id, portableMessage(text, id)]]; }
            catch (error) {
                if (!(error instanceof ValidationError)) throw error;
                return []; // An invalid template is unavailable, never an empty string.
            }
        });
        return { locale, source, messages: Object.fromEntries(compiled) };
    }
    const cases = vectors.map(spec => ({
        id: spec.id,
        defaultLocale: spec.default ?? 'en',
        layers: spec.catalogs ? spec.catalogs.map(layer) : [layer({ locale: spec.locale!, source: 'app', messages: { message: spec.message! } })],
    }));
    const english = layer({ locale: 'en', source: 'builtin', messages: builtin });
    const parity = ['en', 'nb', 'fr', 'hi', 'ar-EG', 'fa', 'pt-PT', 'pl'].map(locale => layer({
        locale, source: 'app', messages: { parity: '{n, number}/{n, plural, one {one} few {few} other {other}}' },
    }));
    return { unicodeNotice, parity, profiles: Object.fromEntries(profiles), builtin: english, cases };
}
