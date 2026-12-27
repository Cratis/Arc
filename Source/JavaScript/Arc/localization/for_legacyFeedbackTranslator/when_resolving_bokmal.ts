// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';

describe('when resolving Bokmål', () => {
    it('warns only once', async () => {
        vi.resetModules();
        const { legacyFeedbackTranslator } = await import('../legacyFeedbackTranslator.js');
        const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
        try {
            legacyFeedbackTranslator('en');
            expect(warn).not.toHaveBeenCalled();
            legacyFeedbackTranslator('nb-NO');
            expect(warn).toHaveBeenCalledTimes(1);
            legacyFeedbackTranslator('nb');
            expect(warn).toHaveBeenCalledTimes(1);
        } finally {
            warn.mockRestore();
        }
    });
});
