// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import commands from './locales/en/commands.json' with { type: 'json' };
import validation from './locales/en/validation.json' with { type: 'json' };
import type { ValidationMessageArguments } from '../validation/ValidationResult.js';

const messages = new Map(Object.entries({ ...commands, ...validation }));
const numberFormat = new Intl.NumberFormat('en');

/** Formats only the built-in English feedback. Applications supply an ICU translator for catalogs. */
export function englishFeedback(id: string, values?: ValidationMessageArguments): string | undefined {
    const template = messages.get(id);
    if (!template) return undefined;
    if (template.includes('{field}')) {
        return typeof values?.field === 'string' ? template.replace('{field}', () => String(values.field)) : undefined;
    }
    if (template.includes('{min, number}')) {
        return typeof values?.min === 'number' ? template.replace('{min, number}', numberFormat.format(values.min)) : undefined;
    }
    return template;
}
