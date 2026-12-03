// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICommandResult } from '@cratis/arc/commands';
import type { ValidationDescriptors, ValidationResultDisplayContext } from '@cratis/arc/localization/catalog';
import type { ValidationResult } from '@cratis/arc/validation';
import { FeedbackAnnouncement } from './FeedbackAnnouncement.js';
import { useCommandFeedbackFormatter } from './useCommandFeedbackFormatter.js';

export interface CommandFeedbackProps {
    readonly result?: ICommandResult<unknown>;
    readonly descriptors?: ValidationDescriptors;
    /** Use the same field names and titles as the form to match its error wording. */
    readonly fieldContext?: (failure: ValidationResult) => ValidationResultDisplayContext | undefined;
    readonly className?: string;
}

/** Renders and announces a retained command outcome, for example inside a dialog or toast. */
export function CommandFeedback({ result, descriptors, fieldContext, className }: CommandFeedbackProps) {
    const formatter = useCommandFeedbackFormatter(descriptors);
    if (!result) return null;
    return <FeedbackAnnouncement messages={formatter.formatCommandFeedback(result, fieldContext)} summary={formatter.refusalSummary} summaryLanguage={formatter.refusalSummaryLanguage} className={className} />;
}
