// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ValidationResult } from '../validation/ValidationResult.js';
import { ValidationResultReason } from '../validation/ValidationResultReason.js';
import { ValidationResultReasonDetail } from '../validation/ValidationResultReasonDetail.js';
import { defineTranslations } from './defineTranslations.js';
import type { ValidationResultDisplayContext } from './createValidationFormatter.js';
import type { CatalogTranslator } from './createCatalogRegistry.js';

export type { ValidationResultDisplayContext } from './createValidationFormatter.js';

const validationCopy = defineTranslations('en', {
    required: 'A value is required.',
    requiredField: ' is required.',
    validatorFailed: 'Validation could not be completed. Please try again.',
    dependencyUnavailable: 'Information needed for validation is unavailable. Please try again.',
    malformedRequest: 'The request could not be read. Check your input and try again.',
    frameworkFailure: 'The request could not be completed. Please try again.',
}, {
    nb: {
        required: 'En verdi er påkrevd.',
        requiredField: ' er påkrevd.',
        validatorFailed: 'Valideringen kunne ikke fullføres. Prøv igjen.',
        dependencyUnavailable: 'Informasjon som trengs for validering, er utilgjengelig. Prøv igjen.',
        malformedRequest: 'Forespørselen kunne ikke leses. Sjekk inndataene og prøv igjen.',
        frameworkFailure: 'Forespørselen kunne ikke fullføres. Prøv igjen.',
    },
});

const legacyBokmal = validationCopy.forLocale('nb');
let warnedAboutLegacyBokmal = false;

/**
 * Formats Arc-owned validation feedback in English or Bokmål, retaining the legacy wording.
 * @deprecated Use `createValidationFormatter` with an application catalog registry instead.
 */
export function formatValidationResult(
    result: ValidationResult,
    locale: string,
    context: ValidationResultDisplayContext = {},
): string {
    const copy = legacyValidationCopyForLocale(locale);
    switch (result.reason) {
        case ValidationResultReason.Rule:
            return result.reasonDetail === ValidationResultReasonDetail.Required
                ? formatRequired(copy, context)
                : result.message;
        case ValidationResultReason.ValidatorFailed: return copy.validatorFailed;
        case ValidationResultReason.DependencyUnavailable: return copy.dependencyUnavailable;
        case ValidationResultReason.MalformedRequest: return copy.malformedRequest;
        case ValidationResultReason.FrameworkFailure: return copy.frameworkFailure;
        default: return result.message;
    }
}

/** Keeps the built-in Bokmål wording available to locale stores without a catalog registry. */
export function legacyFeedbackTranslator(locale: string): CatalogTranslator {
    const copy = legacyValidationCopyForLocale(locale);
    const messages = new Map([
        ['arc.validation.required', copy.required],
        ['arc.validation.validatorFailed', copy.validatorFailed],
        ['arc.validation.dependencyUnavailable', copy.dependencyUnavailable],
        ['arc.validation.malformedRequest', copy.malformedRequest],
        ['arc.validation.frameworkFailure', copy.frameworkFailure],
        ['arc.commands.failed', copy.frameworkFailure],
    ]);
    const language = copy === legacyBokmal ? 'nb' : 'en';
    if (language === 'nb') {
        messages.set('arc.commands.unauthorized', 'Du har ikke tillatelse til å fullføre denne forespørselen.');
    }
    const t: CatalogTranslator['t'] = (id, values) => id === 'arc.validation.requiredField' && typeof values?.field === 'string'
        ? values.field + copy.requiredField
        : messages.get(id);
    return {
        t,
        tWithLocale(id, values) {
            const text = t(id, values);
            return text === undefined ? undefined : { text, locale: language };
        },
    };
}

function legacyValidationCopyForLocale(locale: string) {
    const copy = validationCopy.forLocale(locale);
    if (copy === legacyBokmal && !warnedAboutLegacyBokmal) {
        warnedAboutLegacyBokmal = true;
        console.warn('Built-in Bokmål validation is deprecated. Register a Bokmål catalog and use createValidationFormatter instead.');
    }
    return copy;
}

function formatRequired(
    copy: { readonly required: string; readonly requiredField: string },
    { fieldTitle, fieldName }: ValidationResultDisplayContext,
): string {
    const field = fieldTitle || fieldName;
    return field ? field + copy.requiredField : copy.required;
}
