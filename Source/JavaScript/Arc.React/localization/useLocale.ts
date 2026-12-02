// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useContext } from 'react';
import type { TranslationCatalogue } from '@cratis/arc/localization';
import { ArcContext, type ArcLocale } from '../ArcContext.js';

/** Returns the provider's current locale and actions, or undefined if it did not opt in. */
export function useLocale(): ArcLocale | undefined {
    return useContext(ArcContext).locale;
}

/** Selects a translation pack, using the catalogue fallback outside a localized Arc provider. */
export function useTranslation<Tree>(catalogue: TranslationCatalogue<Tree>): Tree {
    return catalogue.forLocale(useLocale()?.locale ?? catalogue.fallbackLocale);
}
