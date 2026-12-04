// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** The writing direction of a language. */
export type LocaleDirection = 'ltr' | 'rtl';

const rightToLeftScripts = new Set(['Adlm', 'Arab', 'Hebr', 'Mand', 'Mend', 'Nkoo', 'Rohg', 'Samr', 'Syrc', 'Thaa']);

type DirectionalLocale = Intl.Locale & {
    getTextInfo?: () => { direction?: string };
    textInfo?: { direction?: string };
};

/**
 * Resolves the writing direction for a language tag, for `<html dir>` and layout decisions.
 * @param tag A BCP 47 language tag.
 * @returns `rtl` for right-to-left languages; `ltr` otherwise, including for an invalid tag.
 */
export function localeDirection(tag: string): LocaleDirection {
    try {
        const locale = new Intl.Locale(tag) as DirectionalLocale;
        const info = locale.getTextInfo?.() ?? locale.textInfo;
        const direction = typeof info === 'object' && info !== null ? info.direction : undefined;
        if (direction === 'rtl' || direction === 'ltr') return direction;
        const script = locale.script ?? locale.maximize().script;
        return script && rightToLeftScripts.has(script) ? 'rtl' : 'ltr';
    } catch {
        return 'ltr';
    }
}
