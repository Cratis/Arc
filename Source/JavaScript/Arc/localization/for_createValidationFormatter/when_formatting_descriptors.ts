// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { CommandResult } from '../../commands/CommandResult.js';
import { ValidationResult, ValidationResultSeverity, type ValidationMessageArguments } from '../../validation/index.js';
import { QueryResultWithState } from '../../queries/QueryResultWithState.js';
import { PagingInfo } from '../../queries/PagingInfo.js';
import { createCatalogRegistry, createValidationFormatter, formatMappedFailureFeedback } from '../catalog.js';
import { createFeedbackFormatter } from '../index.js';

function failure(reason: string, detail: string, args?: ValidationMessageArguments, message = 'legacy message', messageId?: string) {
    return new ValidationResult(ValidationResultSeverity.Error, message, ['name'], {}, reason, detail, args, 'en', messageId);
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

const bookingCatalog = createCatalogRegistry({ default: 'en', catalog: [{
    en: () => ({ 'booking.seatsRemaining': '{field}: {count, number} seats remain.', 'booking.legacy': 'Previous mapping', 'storage.temporarilyUnavailable': 'Storage is busy (attempt {attempts, number}).' }),
    nb: () => ({ 'storage.temporarilyUnavailable': 'Lagringen er opptatt (forsøk {attempts, number}).' }),
}] });

it('prefers an explicit rule ID with authored scalars and does not inject the display field', async () => {
    const formatter = createValidationFormatter(await bookingCatalog.load('en'), { 'rule/SeatLimit': 'booking.legacy' });
    const result = failure('rule', 'SeatLimit', { field: 'Balcony', count: 3 }, 'Only three seats remain.', 'booking.seatsRemaining');

    expect(formatter.formatValidationResult(result, { fieldTitle: 'Seats' })).toBe('Balcony: 3 seats remain.');
    expect(formatter.formatValidationResult(failure('rule', 'SeatLimit', undefined, 'fallback', 'booking.missing'))).toBe('Previous mapping');
});

it.each(['booking.missing', 'booking.seatsRemaining'])('preserves server prose and attribution when %s cannot format', async id => {
    const translator = await bookingCatalog.load('nb');
    const formatter = createFeedbackFormatter({ ...translator, locale: 'nb' });
    const result = failure('rule', 'SeatLimit', {}, 'Only three seats remain.', id);

    expect(formatter.formatValidationFeedback(result)).toEqual({ text: result.message, lang: 'en' });
});

it.each([
    ['rule', 'Required', {}],
    ['rule', 'Arc.PageMin', { min: 3 }],
    ['malformedRequest', 'Arc.ArgumentType', {}],
] as const)('keeps %s/%s on the framework path despite an explicit ID', async (reason, detail, args) => {
    const formatter = createValidationFormatter(await bookingCatalog.load('en'));
    const display = { fieldTitle: 'Seats' };
    const result = failure(reason, detail, args, 'raw', 'booking.legacy');

    expect(formatter.formatValidationResult(result, display)).toBe(formatter.formatValidationResult(failure(reason, detail, args), display));
});

it('formats the same retained query failure against two snapshots, without reading diagnostic fields', async () => {
    const result = new QueryResultWithState(
        [], PagingInfo.noPaging, false, true, true, [], true, ['private'], 'private trace', false,
        undefined, true, '', false, 'namespace_closing', { messageId: 'storage.temporarilyUnavailable', messageArguments: { attempts: 2 } },
    );
    const english = { ...await bookingCatalog.load('en'), locale: 'en' };
    const norwegian = { ...await bookingCatalog.load('nb'), locale: 'nb' };

    expect(formatMappedFailureFeedback(english, result)).toEqual({ text: 'Storage is busy (attempt 2).' });
    expect(formatMappedFailureFeedback(norwegian, result)).toEqual({ text: 'Lagringen er opptatt (forsøk 2).' });
    for (const fields of [
        { isAuthorized: false }, { isRetryable: true }, { isReady: false }, { isSuccess: true },
        { hasExceptions: false }, { isValid: false }, { errorCode: undefined }, { feedback: undefined },
        { feedback: { messageId: 'missing' } },
        { feedback: { messageId: 'storage.temporarilyUnavailable', messageArguments: ['private'] } },
    ]) {
        expect(formatMappedFailureFeedback(norwegian, { ...result, ...fields })).toBeUndefined();
    }
});

it('uses the mapped copy only when it resolves, otherwise keeps generic command feedback', async () => {
    const translator = await bookingCatalog.load('en');
    const formatter = createFeedbackFormatter({ ...translator, locale: 'en' });
    const result = {
        isAuthorized: true, isSuccess: false, isValid: true, hasExceptions: true, validationResults: [],
        exceptionMessages: ['private'], errorCode: 'namespace_closing',
    };

    expect(formatter.formatCommandFeedback({ ...result, feedback: { messageId: 'storage.temporarilyUnavailable', messageArguments: { attempts: 2 } } }))
        .toEqual([{ text: 'Storage is busy (attempt 2).' }]);
    expect(formatter.formatCommandFeedback({ ...result, feedback: { messageId: 'missing' } }))
        .toEqual([{ text: formatter.refusalSummary }]);
});
