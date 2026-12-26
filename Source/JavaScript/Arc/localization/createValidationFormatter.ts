// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICommandResult } from '../commands/ICommandResult.js';
import { readMappedFailureFeedback, readMessageArguments, readMessageId, type FailureFeedbackResult } from '../resultFeedback.js';
import type { ValidationMessageArguments, ValidationResult } from '../validation/ValidationResult.js';
import type { CatalogTranslator } from './createCatalogRegistry.js';
import { englishFeedback } from './englishFeedback.js';
import type { LocaleSnapshot } from './createLocale.js';
import { legacyFeedbackTranslator } from './legacyFeedbackTranslator.js';
import { canonicalLocale, localeBase } from './localeBase.js';

/** The field displaying a validation failure, if the failure is attributed to a field. */
export interface ValidationResultDisplayContext {
    readonly fieldTitle?: string;
    readonly fieldName?: string;
}

/** App-defined mappings from `reason/reasonDetail` to full catalog IDs. */
export type ValidationDescriptors = Readonly<Record<string, string>>;

type CommandFeedback = Pick<ICommandResult, 'validationResults'> & FailureFeedbackResult;

/** Renders framework feedback using one catalog snapshot in any command surface. */
export interface ValidationFormatter {
    formatValidationResult(result: ValidationResult, context?: ValidationResultDisplayContext): string;
    formatCommandResult(result: CommandFeedback): readonly string[];
}

/** Displayable text, with a language tag only when the text differs from the current UI language. */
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
    /** Language tag for the refusal summary when it falls back to English. */
    readonly refusalSummaryLanguage?: string;
}

type FeedbackLocale = Pick<LocaleSnapshot, 'locale' | 't' | 'tWithLocale'>;

type TranslateFeedback = (id: string, values?: ValidationMessageArguments) => FeedbackMessage | undefined;

const emptyFeedback: FeedbackMessage = { text: '' };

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
 * Translates recognized framework descriptors, explicit app mappings and authored message IDs; never parses prose.
 */
export function createValidationFormatter(translator: CatalogTranslator, descriptors: ValidationDescriptors = {}): ValidationFormatter {
    const feedback = feedbackFormatter((id, values) => asFeedback(translator.t(id, values)), undefined, descriptors);
    return {
        formatValidationResult: (result, context) => feedback.formatValidationFeedback(result, context).text,
        formatCommandResult: result => feedback.formatCommandFeedback(result).map(message => message.text),
    };
}

/** Creates a presentation formatter bound to the current UI language and catalog snapshot. */
export function createFeedbackFormatter(locale?: FeedbackLocale, descriptors: ValidationDescriptors = {}): FeedbackFormatter {
    const translateCatalog = catalogTranslation(locale);
    const translate: TranslateFeedback = (id, values) => translateCatalog(id, values)
        ?? asFeedback(englishFeedback(id, values), englishFallbackTag('en', locale?.locale));
    return feedbackFormatter(translate, locale?.locale, descriptors, translateCatalog);
}

/** Formats explicitly mapped command or query failure feedback. When unresolved, use the surface's existing safe fallback. */
export function formatMappedFailureFeedback(locale: FeedbackLocale | undefined, result: FailureFeedbackResult): FeedbackMessage | undefined {
    return mappedFailureFeedback(catalogTranslation(locale), result);
}

function catalogTranslation(locale?: FeedbackLocale): TranslateFeedback {
    const catalog = locale?.t ? locale : locale && legacyFeedbackTranslator(locale.locale);
    return (id, values) => catalogFeedback(catalog, id, values, locale?.locale);
}

function mappedFailureFeedback(translate: TranslateFeedback, result: FailureFeedbackResult): FeedbackMessage | undefined {
    const feedback = readMappedFailureFeedback(result);
    return feedback && translate(feedback.messageId, feedback.messageArguments);
}

function catalogFeedback(catalog: Partial<CatalogTranslator> | undefined, id: string, values: ValidationMessageArguments | undefined, locale?: string) {
    if (!catalog?.tWithLocale) return asFeedback(catalog?.t?.(id, values));
    const localized = catalog.tWithLocale(id, values);
    return localized && asFeedback(localized.text, englishFallbackTag(localized.locale, locale));
}

function englishFallbackTag(source: string, locale?: string): string | undefined {
    const language = (tag: string) => tag.split('-', 1)[0].toLowerCase();
    return locale && language(locale) !== 'en' && language(source) === 'en' ? 'en' : undefined;
}

function asFeedback(text: string | undefined, lang?: string): FeedbackMessage | undefined {
    if (text === undefined) return undefined;
    return lang ? { text, lang } : { text };
}

function feedbackFormatter(translate: TranslateFeedback, locale: string | undefined, descriptors: ValidationDescriptors, translateCatalog = translate): FeedbackFormatter {
    const appIds = new Map(Object.entries(descriptors));
    const formatAuthoredFeedback = (text: string, reply?: string) => authoredFeedback(text, reply, locale);
    const formatValidationFeedback = (result: ValidationResult, context?: ValidationResultDisplayContext) => {
        const translated = authoredValidationFeedback(translateCatalog, result) ?? translatedFailure(translate, appIds, result, context);
        return translated ?? formatAuthoredFeedback(result.message, result.replyLanguage);
    };

    return {
        formatAuthoredFeedback,
        formatValidationFeedback,
        formatCommandFeedback: (result, fieldContext) => commandFeedback(translate, translateCatalog, result, failure => formatValidationFeedback(failure, fieldContext?.(failure))),
        get refusalSummary() { return translate('arc.commands.failed')?.text ?? ''; },
        get refusalSummaryLanguage() { return translate('arc.commands.failed')?.lang; },
    };
}

function authoredValidationFeedback(translate: TranslateFeedback, result: ValidationResult): FeedbackMessage | undefined {
    const id = readMessageId(result.messageId);
    if (id === undefined || (result.reason ?? 'rule') !== 'rule') return undefined;
    const detail = result.reasonDetail ?? '';
    if (detail === 'Required' || specificIds.has(`rule/${detail}`)) return undefined;
    return translate(id, readMessageArguments(result.messageArguments));
}

function translatedFailure(translate: TranslateFeedback, appIds: ReadonlyMap<string, string>, result: ValidationResult, context?: ValidationResultDisplayContext) {
    const reason = result.reason ?? 'rule';
    const descriptor = `${reason}/${result.reasonDetail ?? ''}`;
    const values = displayArguments(result.messageArguments, context);
    const appId = appIds.get(descriptor);
    const mapped = appId === undefined ? undefined : translate(appId, values);
    return mapped ?? frameworkCopy(translate, reason, descriptor, values);
}

function authoredFeedback(text: string, reply?: string, locale?: string): FeedbackMessage {
    if (!reply || !locale) return { text };
    const base = localeBase(reply);
    const uiBase = localeBase(locale);
    if (!base || !uiBase || canonicalLocale(base) === canonicalLocale(uiBase)) return { text };
    const lang = canonicalLocale(reply);
    return lang ? { text, lang } : { text };
}

function commandFeedback(translate: TranslateFeedback, translateCatalog: TranslateFeedback, result: CommandFeedback, formatFailure: (failure: ValidationResult) => FeedbackMessage): readonly FeedbackMessage[] {
    if (!result.isAuthorized) return [translate('arc.commands.unauthorized') ?? emptyFeedback];
    if (result.validationResults.length > 0) return result.validationResults.map(formatFailure);
    return result.isSuccess ? [] : [mappedFailureFeedback(translateCatalog, result) ?? translate('arc.commands.failed') ?? emptyFeedback];
}

function displayArguments(values?: ValidationMessageArguments, context?: ValidationResultDisplayContext): ValidationMessageArguments | undefined {
    const field = context?.fieldTitle || context?.fieldName;
    return field ? { ...values, field } : values;
}

function frameworkCopy(translate: TranslateFeedback, reason: string, descriptor: string, values?: ValidationMessageArguments): FeedbackMessage | undefined {
    if (descriptor === 'rule/Required') return requiredCopy(translate, values?.field);
    const specific = specificIds.get(descriptor);
    const specificCopy = specific && hasExpectedArguments(specific, values) ? translate(`arc.validation.${specific}`, values) : undefined;
    const generic = genericIds.get(reason) ?? (specific ? 'frameworkFailure' : undefined);
    return specificCopy ?? (generic ? translate(`arc.validation.${generic}`) ?? emptyFeedback : undefined);
}

function requiredCopy(translate: TranslateFeedback, field: string | number | boolean | undefined): FeedbackMessage {
    const named = typeof field === 'string' && field ? translate('arc.validation.requiredField', { field }) : undefined;
    return named ?? translate('arc.validation.required') ?? emptyFeedback;
}

function hasExpectedArguments(id: string, values?: ValidationMessageArguments): boolean {
    switch (id) {
        case 'argumentType': return typeof values?.field === 'string' && values.field.length > 0;
        case 'pageMin':
        case 'pageSizeMin': return typeof values?.min === 'number' && Number.isSafeInteger(values.min);
        default: return true;
    }
}
