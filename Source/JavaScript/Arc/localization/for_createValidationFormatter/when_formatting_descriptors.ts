// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { CommandResult } from '../../commands/CommandResult.js';
import { ValidationResult, ValidationResultSeverity, type ValidationMessageArguments } from '../../validation/index.js';
import { createCatalogRegistry, createValidationFormatter } from '../catalog.js';
import { createFeedbackFormatter } from '../index.js';

function failure(reason: string, detail: string, args?: ValidationMessageArguments, message = 'legacy message') {
    return new ValidationResult(ValidationResultSeverity.Error, message, ['name'], {}, reason, detail, args);
}

it.each([[1, '1 plik'], [2, '2 pliki'], [5, '5 plików'], [22, '22 pliki']])('uses Polish plural rules for %s', async (count, expected) => {
    const registry = createCatalogRegistry({
        default: 'en',
        catalog: [{ pl: () => ({ 'app.upload.files': '{count, plural, one {# plik} few {# pliki} many {# plików} other {# pliku}}' }) }],
    });
    const formatter = createValidationFormatter(await registry.load('pl-PL'), { 'constraintViolation/FileLimit': 'app.upload.files' });

    expect(formatter.formatValidationResult(failure('constraintViolation', 'FileLimit', { count }))).toBe(expected);
});

it('renders a client validation result and server command result using the same copy', async () => {
    const registry = createCatalogRegistry({
        default: 'en',
        catalog: [{ fr: () => ({ 'arc.validation.requiredField': 'Champ obligatoire : {field}.' }) }],
    });
    const formatter = createValidationFormatter(await registry.load('fr'));
    const input = failure('rule', 'Required', { field: 'name' });
    const client = CommandResult.validationFailed([input]);
    const server = new CommandResult({
        correlationId: CommandResult.empty.correlationId.toString(),
        isSuccess: false, isAuthorized: true, isValid: false, hasExceptions: false, validationResults: [input],
        exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '', response: null,
    }, Object, false);

    const formCopy = formatter.formatValidationResult(client.validationResults[0], { fieldName: 'name' });
    expect(formCopy).toBe('Champ obligatoire : name.');
    expect(formatter.formatCommandResult(server)).toEqual([formCopy]);
    expect(formatter.formatCommandResult(client)).toEqual([formCopy]);
    expect(formatter.formatValidationResult(input, { fieldTitle: 'Nom' })).toBe('Champ obligatoire : Nom.');
});

it.each([
    ['rule', 'AuthoredRule'],
    ['newReason', 'Required'],
    ['constraintViolation', 'UnmappedConstraint'],
])('leaves authored prose for %s/%s unchanged', async (reason, detail) => {
    const registry = createCatalogRegistry({ default: 'en' });
    const formatter = createValidationFormatter(await registry.load('en'));

    expect(formatter.formatValidationResult(failure(reason, detail, {}, 'Specific {authored} message.'))).toBe('Specific {authored} message.');
});

it('uses safe copy for missing arguments, invalid templates, and command exceptions', async () => {
    const registry = createCatalogRegistry({
        default: 'en',
        catalog: [{ fr: () => ({ 'arc.validation.malformedRequest': 'La demande est invalide.', 'arc.validation.argumentType': '{invalid' }) }],
    });
    const formatter = createValidationFormatter(await registry.load('fr'));

    expect(formatter.formatValidationResult(failure('malformedRequest', 'Arc.ArgumentType'))).toBe('La demande est invalide.');
    expect(formatter.formatValidationResult(failure('rule', 'Required'))).toBe('A value is required.');
    expect(formatter.formatCommandResult(CommandResult.failed(['internal diagnostic']))).toEqual(['The request could not be completed. Please try again.']);
});

it.each([
    failure('rule', 'Required', { field: 'Literal $& {min, number}' }),
    failure('rule', 'Arc.PageMin', { min: 12345 }),
    failure('malformedRequest', 'Arc.ArgumentType'),
])('matches the English catalog for $reason/$reasonDetail without a registered catalog', async result => {
    const translator = await createCatalogRegistry({ default: 'en' }).load('en');
    const expected = createValidationFormatter(translator).formatValidationResult(result);

    expect(createFeedbackFormatter().formatValidationFeedback(result)).toEqual({ text: expected });
});
