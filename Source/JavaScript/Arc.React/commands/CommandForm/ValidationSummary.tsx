// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ValidationResult } from '@cratis/arc/validation';

import type { FeedbackMessage } from '@cratis/arc/localization/catalog';
import { FeedbackAnnouncement } from '../FeedbackAnnouncement.js';

/** Validation failures not attributed to any registered field, without exception diagnostics. */
export interface ValidationSummaryProps {
    validationResults: readonly ValidationResult[];
    /** Formatted text with language tags for any foreign-language details. */
    feedback?: readonly FeedbackMessage[];
    /** Localized introduction to foreign-language feedback. */
    refusalSummary?: string;
    /** Language of the introduction if it falls back to English. */
    refusalSummaryLanguage?: string;
}

/** Accessible default display for form-level validation failures. */
export function ValidationSummary({ validationResults, feedback, refusalSummary, refusalSummaryLanguage }: ValidationSummaryProps) {
    const messages = feedback ?? validationResults.map(({ message }) => ({ text: message }));
    return <FeedbackAnnouncement messages={messages} summary={refusalSummary} summaryLanguage={refusalSummaryLanguage} className='command-form-validation-summary' />;
}
