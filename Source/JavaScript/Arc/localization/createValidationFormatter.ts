// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICommandResult } from '../commands/ICommandResult.js';
import type { ValidationMessageArguments, ValidationResult } from '../validation/ValidationResult.js';
import type { CatalogTranslator } from './createCatalogRegistry.js';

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
    const appIds = new Map(Object.entries(descriptors));

    function formatValidationResult(result: ValidationResult, context?: ValidationResultDisplayContext): string {
        const reason = result.reason ?? 'rule';
        const descriptor = `${reason}/${result.reasonDetail ?? ''}`;
        const values = displayArguments(result.messageArguments, context);
        const appId = appIds.get(descriptor);
        const mapped = appId === undefined ? undefined : translator.t(appId, values);
        return mapped ?? frameworkCopy(translator, reason, descriptor, values) ?? result.message;
    }

    return {
        formatValidationResult,
        formatCommandResult: result => commandCopy(translator, result, formatValidationResult),
    };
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

function commandCopy(translator: CatalogTranslator, result: CommandFeedback, formatFailure: (failure: ValidationResult) => string): readonly string[] {
    if (!result.isAuthorized) return [translator.t('arc.commands.unauthorized') ?? ''];
    if (result.validationResults.length > 0) return result.validationResults.map(formatFailure);
    return result.isSuccess ? [] : [translator.t('arc.commands.failed') ?? ''];
}
