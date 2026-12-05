// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICommandResult } from '@cratis/arc/commands';
import type { FeedbackFormatter, FeedbackMessage, ValidationResultDisplayContext } from '@cratis/arc/localization/catalog';
import { ValidationResult } from '@cratis/arc/validation';
import type { CommandFormContextValue } from './CommandFormContext.js';
import type { CommandFormFieldRegistrationDescriptor } from './CommandFormFieldRegistrationDescriptor.js';
import { memberMatchesField } from './memberMatchesField.js';
import { unattributedValidationResults } from './unattributedValidationResults.js';

type ValidationDisplay = (result: ValidationResult, context: ValidationResultDisplayContext) => FeedbackMessage;

export function validationDisplay(formatter: FeedbackFormatter, localized: boolean, override?: (result: ValidationResult, context: ValidationResultDisplayContext) => string): ValidationDisplay {
    if (!override) return localized ? formatter.formatValidationFeedback : asText;
    return (result, context) => {
        const text = override(result, context);
        return text === result.message ? formatter.formatAuthoredFeedback(text, result.replyLanguage) : { text };
    };
}

function asText({ message }: ValidationResult): FeedbackMessage { return { text: message }; }

export function fieldFeedback(
    fields: readonly CommandFormFieldRegistrationDescriptor[],
    customErrors: () => Record<string, string>,
    result: ICommandResult<unknown> | undefined,
    display: ValidationDisplay,
) {
    return (propertyName: string, fieldTitle?: string): FeedbackMessage | undefined => {
        const errors = customErrors();
        const customError = Object.hasOwn(errors, propertyName) && errors[propertyName];
        if (customError) return { text: customError };
        const failure = result?.validationResults?.find(failure => memberMatchesField(failure.members, propertyName));
        if (!failure) return undefined;
        const title = fieldTitle ?? fields.find(field => field.propertyName === propertyName)?.title;
        return display(failure, { fieldName: propertyName, fieldTitle: title });
    };
}

export function summaryFeedback(
    result: ICommandResult<unknown> | undefined,
    fieldNames: readonly string[],
    display: ValidationDisplay,
    custom: boolean,
) {
    const results = unattributedValidationResults(result?.validationResults ?? [], fieldNames);
    const feedback = results.map(result => custom ? asText(result) : display(result, {}));
    // Retain the string view consumed by existing custom summary components.
    const validationResults = results.map((result, index) => {
        const { text } = feedback[index];
        return text === result.message ? result : new ValidationResult(
            result.severity, text, result.members, result.state, result.reason, result.reasonDetail, result.messageArguments, result.replyLanguage, result.messageId,
        );
    });
    return { feedback, validationResults };
}

export function readFieldFeedback<TCommand>(context: CommandFormContextValue<TCommand>, propertyName: string, title?: string): FeedbackMessage | undefined {
    if (!propertyName) return undefined;
    if (context.getFieldFeedback) return context.getFieldFeedback(propertyName, title);
    const text = context.getFieldError(propertyName, title);
    return text === undefined ? undefined : { text };
}
