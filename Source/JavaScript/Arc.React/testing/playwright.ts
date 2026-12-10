// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

type HttpHeaders = Record<string, string>;
type HeadersFixture = (
    fixtures: { extraHTTPHeaders: HttpHeaders | undefined },
    use: (headers: HttpHeaders) => Promise<void>
) => Promise<void>;

/** Overrides the browser locale fixtures for a Playwright file or group. Pass the result to `test.use`. */
export function playwrightLocaleFixture(locale: string, acceptLanguage?: string): {
    locale: string;
    extraHTTPHeaders?: HeadersFixture;
} {
    if (acceptLanguage === undefined) return { locale };

    return {
        locale,
        extraHTTPHeaders: async ({ extraHTTPHeaders }, use) => {
            const headers = Object.fromEntries(Object.entries(extraHTTPHeaders ?? {})
                .filter(([name]) => name.toLowerCase() !== 'accept-language'));
            await use({ ...headers, 'Accept-Language': acceptLanguage });
        },
    };
}
