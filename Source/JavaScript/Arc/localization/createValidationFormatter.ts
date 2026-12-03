// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICommandResult } from '../commands/ICommandResult.js';
import type { ValidationMessageArguments, ValidationResult } from '../validation/ValidationResult.js';
import type { CatalogTranslator } from './createCatalogRegistry.js';
import { englishFeedback } from './englishFeedback.js';
import type { LocaleSnapshot } from './createLocale.js';
import { legacyFeedbackTranslator } from './formatValidationResult.js';
import { canonicalLocale, localeBase } from './localeBase.js';

/** The field displaying a validation failure, if the failure is attributed to a field. */
export interface ValidationResultDisplayContext {
    readonly fieldTitle?: string;
    readonly fieldName?: string;
}

/** App-defined mappings from `reason/reasonDetail` to full catalog IDs. */
export type ValidationDescriptors = Readonly<Record<string, string>>;

type CommandFeedback = Pick<ICommandResult, 'isAuthorized' | 'isSuccess' | 'validationResults'>;

/** Renders framework feedback using one catalog snapshot in any command surface. */
export interface ValidationFormatter {
    formatValidationResult(result: ValidationResult, context?: ValidationResultDisplayContext): string;
    formatCommandResult(result: CommandFeedback): readonly string[];
}

/** Displayable text, with a language tag only when authored text differs from the current UI language. */
export interface FeedbackMessage {
    readonly text: string;
    readonly lang?: string;
}

/** Formats retained results without changing their original text, descriptors or field associations. */
export interface FeedbackFormatter {
    formatAuthoredFeedback(text: string, replyLanguage?: string): FeedbackMessage;
    formatValidationFeedback(result: ValidationResult, context?: ValidationResultDisplayContext): FeedbackMessage;
    formatCommandFeedback(result: CommandFeedback, fieldContext?: (failure: ValidationResult) => ValidationResultDisplayContext | undefined): readonly FeedbackMessage[];
    /** Localized introduction to an announcement that contains foreign-language detail. */
    readonly refusalSummary: string;
}

const specificIds = new Map<string, string>([
    ['rule/Arc.PageMin', 'pageMin'],
    ['rule/Arc.PageSizeMin', 'pageSizeMin'],
    ['rule/Arc.ProtectedReadMissing', 'protectedReadMissing'],
    ['malformedRequest/Arc.ArgumentType', 'argumentType'],
    ['malformedRequest/Arc.CollectionArgument', 'collectionArgument'],
    ['malformedRequest/Arc.ExplicitOffset', 'explicitOffset'],
    ['malformedRequest/Arc.SortDirection', 'sortDirection'],
    ['dependencyUnavailable/Arc.TargetMissing', 'targetMissing'],
    ['dependencyUnavailable/Arc.TargetKeyMissing', 'targetKeyMissing'],
    ['concurrencyViolation/ReadChanged', 'readChanged'],
    ['concurrencyViolation/ReadIncomplete', 'readIncomplete'],
    ['concurrencyViolation/GeneratedIdentifierCollision', 'identifierCollision'],
    ['frameworkFailure/Arc.DefaultStreamCompletion', 'defaultStreamCompletion'],
]);

const genericIds = new Map<string, string>([
    ['validatorFailed', 'validatorFailed'],
    ['dependencyUnavailable', 'dependencyUnavailable'],
    ['malformedRequest', 'malformedRequest'],
    ['frameworkFailure', 'frameworkFailure'],
    ['concurrencyViolation', 'frameworkFailure'],
]);

/**
 * Creates a formatter for results received from Arc or constructed on the client.
 * Only recognized framework descriptors and explicit app mappings are translated; authored prose is never parsed.
 */
export function createValidationFormatter(translator: CatalogTranslator, descriptors: ValidationDescriptors = {}): ValidationFormatter {
    const feedback = feedbackFormatter(translator, undefined, descriptors);
    return {
        formatValidationResult: (result, context) => feedback.formatValidationFeedback(result, context).text,
        formatCommandResult: result => feedback.formatCommandFeedback(result).map(message => message.text),
    };
}

/** Creates a presentation formatter bound to the current UI language and catalog snapshot. */
export function createFeedbackFormatter(locale?: Pick<LocaleSnapshot, 'locale' | 't'>, descriptors: ValidationDescriptors = {}): FeedbackFormatter {
    const legacy = locale && !locale.t ? legacyFeedbackTranslator(locale.locale) : undefined;
    const translator: CatalogTranslator = {
        t: (id, values) => locale?.t?.(id, values) ?? legacy?.t(id, values) ?? englishFeedback(id, values),
    };
    return feedbackFormatter(translator, locale?.locale, descriptors);
}

function feedbackFormatter(translator: CatalogTranslator, locale: string | undefined, descriptors: ValidationDescriptors): FeedbackFormatter {
    const appIds = new Map(Object.entries(descriptors));
    const formatAuthoredFeedback = (text: string, reply?: string) => authoredFeedback(text, reply, locale);
    const formatValidationFeedback = (result: ValidationResult, context?: ValidationResultDisplayContext) => {
        const translated = translatedFailure(translator, appIds, result, context);
        return translated === undefined ? formatAuthoredFeedback(result.message, result.replyLanguage) : { text: translated };
    };

    return {
        formatAuthoredFeedback,
        formatValidationFeedback,
        formatCommandFeedback: (result, fieldContext) => commandFeedback(translator, result, failure => formatValidationFeedback(failure, fieldContext?.(failure))),
        get refusalSummary() { return translator.t('arc.commands.failed') ?? ''; },
    };
}

function translatedFailure(translator: CatalogTranslator, appIds: ReadonlyMap<string, string>, result: ValidationResult, context?: ValidationResultDisplayContext) {
    const reason = result.reason ?? 'rule';
    const descriptor = `${reason}/${result.reasonDetail ?? ''}`;
    const values = displayArguments(result.messageArguments, context);
    const appId = appIds.get(descriptor);
    const mapped = appId === undefined ? undefined : translator.t(appId, values);
    return mapped ?? frameworkCopy(translator, reason, descriptor, values);
}

function authoredFeedback(text: string, reply?: string, locale?: string): FeedbackMessage {
    if (!reply || !locale) return { text };
    const base = localeBase(reply);
    const uiBase = localeBase(locale);
    if (!base || !uiBase || canonicalLocale(base) === canonicalLocale(uiBase)) return { text };
    const lang = canonicalLocale(reply);
    return lang ? { text, lang } : { text };
}

function commandFeedback(translator: CatalogTranslator, result: CommandFeedback, formatFailure: (failure: ValidationResult) => FeedbackMessage): readonly FeedbackMessage[] {
    if (!result.isAuthorized) return [{ text: translator.t('arc.commands.unauthorized') ?? '' }];
    if (result.validationResults.length > 0) return result.validationResults.map(formatFailure);
    return result.isSuccess ? [] : [{ text: translator.t('arc.commands.failed') ?? '' }];
}

function displayArguments(values?: ValidationMessageArguments, context?: ValidationResultDisplayContext): ValidationMessageArguments | undefined {
    const field = context?.fieldTitle || context?.fieldName;
    return field ? { ...values, field } : values;
}

function frameworkCopy(translator: CatalogTranslator, reason: string, descriptor: string, values?: ValidationMessageArguments): string | undefined {
    if (descriptor === 'rule/Required') return requiredCopy(translator, values?.field);
    const specific = specificIds.get(descriptor);
    const specificCopy = specific && hasExpectedArguments(specific, values) ? translator.t(`arc.validation.${specific}`, values) : undefined;
    const generic = genericIds.get(reason) ?? (specific ? 'frameworkFailure' : undefined);
    return specificCopy ?? (generic ? translator.t(`arc.validation.${generic}`) ?? '' : undefined);
}

function requiredCopy(translator: CatalogTranslator, field: string | number | boolean | undefined): string {
    const named = typeof field === 'string' && field ? translator.t('arc.validation.requiredField', { field }) : undefined;
    return named ?? translator.t('arc.validation.required') ?? '';
}

function hasExpectedArguments(id: string, values?: ValidationMessageArguments): boolean {
    switch (id) {
        case 'argumentType': return typeof values?.field === 'string' && values.field.length > 0;
        case 'pageMin':
        case 'pageSizeMin': return typeof values?.min === 'number' && Number.isSafeInteger(values.min);
        default: return true;
    }
}
