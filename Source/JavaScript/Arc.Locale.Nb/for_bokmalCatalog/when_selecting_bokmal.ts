// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { createCatalogRegistry, createValidationFormatter, type ArcCatalogPackManifest } from '../../Arc/localization/catalog.js';
import { createLocale } from '../../Arc/localization/index.js';
import { ValidationResult, ValidationResultReason, ValidationResultReasonDetail, ValidationResultSeverity } from '../../Arc/validation/index.js';

const required = new ValidationResult(
    ValidationResultSeverity.Error, 'original', ['code'], undefined,
    ValidationResultReason.Rule, ValidationResultReasonDetail.Required,
);
const incompatibleRange = '>=0.0.0 <0.1.0';

it.each([
    { scenario: 'the pack is not registered', register: false, expected: 'Code is required.' },
    { scenario: 'the matching pack is registered', register: true, expected: 'Code er påkrevd.' },
    {
        scenario: 'the pack requires a different core minor', register: true, expected: 'Code is required.',
        overrides: { coreRange: incompatibleRange },
        diagnostic: { severity: 'error', message: expect.stringContaining(incompatibleRange) },
    },
    {
        scenario: 'only the English template revision differs', register: true, expected: 'Code er påkrevd.',
        overrides: { sourceTemplateRevision: 'different' },
        diagnostic: { severity: 'warning', message: expect.any(String) },
    },
])('formats validation for nb-NO when $scenario', async ({ register, expected, overrides, diagnostic }) => {
    const nb = vi.fn(async () => {
        const { default: messages, manifest } = await import('@cratis/arc.locale.nb');
        return { messages, manifest: { ...manifest, ...overrides } satisfies ArcCatalogPackManifest };
    });
    const onDiagnostic = vi.fn();
    const registry = createCatalogRegistry({ default: 'en', catalog: register ? [{ nb }] : [], onDiagnostic });
    const locale = createLocale({ supported: ['en', 'nb-NO'], defaultLocale: 'en', catalogRegistry: registry });
    expect(await locale.ready).toBe(true);
    expect(nb).not.toHaveBeenCalled();

    expect(await locale.setLanguage('nb-NO')).toBe(true);
    expect(locale.getSnapshot().locale).toBe('nb-NO');
    const formatter = createValidationFormatter(locale);
    expect(formatter.formatValidationResult(required, { fieldTitle: 'Code' })).toBe(expected);
    expect(nb).toHaveBeenCalledTimes(register ? 1 : 0);
    expect(onDiagnostic.mock.calls).toEqual(diagnostic ? [[diagnostic]] : []);
});
