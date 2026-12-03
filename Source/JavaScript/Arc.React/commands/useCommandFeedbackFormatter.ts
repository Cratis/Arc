// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useMemo } from 'react';
import { createFeedbackFormatter, type FeedbackFormatter } from '@cratis/arc/localization';
import type { ValidationDescriptors } from '@cratis/arc/localization/catalog';
import { useLocale } from '../localization/useLocale.js';

/** Formats a retained command result against the current Arc root's language and catalogs. */
export function useCommandFeedbackFormatter(descriptors?: ValidationDescriptors): FeedbackFormatter {
    const locale = useLocale();
    return useMemo(() => createFeedbackFormatter(locale, descriptors), [locale, descriptors]);
}
