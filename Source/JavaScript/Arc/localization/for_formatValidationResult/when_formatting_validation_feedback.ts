// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { ValidationResult, ValidationResultReason, ValidationResultReasonDetail, ValidationResultSeverity } from '../../validation/index.js';
import { formatValidationResult } from '../formatValidationResult.js';

it('warns only once when Bokmål is resolved by the legacy formatter', async () => {
    vi.resetModules();
    const { formatValidationResult: formatLegacy } = await import('../formatValidationResult.js');
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    try {
        const result = new ValidationResult(
            ValidationResultSeverity.Error, 'original', ['name'], undefined,
            ValidationResultReason.Rule, ValidationResultReasonDetail.Required,
        );
        expect(formatLegacy(result, 'en')).toBe('A value is required.');
        expect(warn).not.toHaveBeenCalled();
        expect(formatLegacy(result, 'nb-NO')).toBe('En verdi er påkrevd.');
        expect(warn).toHaveBeenCalledTimes(1);
        expect(formatLegacy(result, 'nb')).toBe('En verdi er påkrevd.');
        expect(warn).toHaveBeenCalledTimes(1);
    } finally {
        warn.mockRestore();
    }
});

it.each([
    ['en', { fieldTitle: 'Name', fieldName: 'name' }, 'Name is required.'],
    ['nb-NO', { fieldTitle: 'Navn', fieldName: 'name' }, 'Navn er påkrevd.'],
    ['en', { fieldName: 'name' }, 'name is required.'],
    ['nb', {}, 'En verdi er påkrevd.'],
    ['fr', {}, 'A value is required.'],
])('formats required feedback by reason/detail for %s and %j', (locale, field, expected) => {
    const result = new ValidationResult(
        ValidationResultSeverity.Error, 'original', ['name'], undefined,
        ValidationResultReason.Rule, ValidationResultReasonDetail.Required,
    );
    expect(formatValidationResult(result, locale, field)).toBe(expected);
});

it.each([
    [ValidationResultReason.Rule, undefined],
    [ValidationResultReason.Rule, 'app-owned-rule'],
    [ValidationResultReason.ConstraintViolation, 'my-constraint'],
    ['new-reason', ValidationResultReasonDetail.Required],
])('keeps authored copy for %s with detail %s regardless of its wording', (reason, detail) => {
    const message = 'Name is required.';
    const result = new ValidationResult(ValidationResultSeverity.Error, message, ['name'], undefined, reason, detail);
    expect(formatValidationResult(result, 'nb', { fieldTitle: 'Navn' })).toBe(message);
});

it('replaces an Arc refusal diagnostic with user-facing copy', () => {
    const result = new ValidationResult(
        ValidationResultSeverity.Error, 'internal diagnostic', [], undefined, ValidationResultReason.ValidatorFailed,
    );
    expect(formatValidationResult(result, 'nb')).toBe('Valideringen kunne ikke fullføres. Prøv igjen.');
});
