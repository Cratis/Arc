// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as sinon from 'sinon';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { createFetchHelper } from '../../helpers/fetchHelper.js';
import { executeQueryHttpRequest, resetQueryHttpMethodResolution } from '../QueryHttpRequest.js';
import { QueryHttpMethod } from '../QueryHttpMethod.js';
import { setLocalizationDiagnosticsForTesting } from '../../localization/localizationDiagnostics.js';
import { makeOptions } from './options.js';

describe('when the server replies in another language', () => {
    let fetchStub: sinon.SinonStub;
    let fetchHelper: { stubFetch: () => sinon.SinonStub; restore: () => void };
    let warn: ReturnType<typeof vi.spyOn>;

    beforeEach(() => {
        resetQueryHttpMethodResolution();
        fetchHelper = createFetchHelper();
        fetchStub = fetchHelper.stubFetch();
        setLocalizationDiagnosticsForTesting(true);
        warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    });

    afterEach(() => {
        warn.mockRestore();
        setLocalizationDiagnosticsForTesting(undefined);
        fetchHelper.restore();
    });

    it('warns once in development', async () => {
        fetchStub.callsFake(async () => new Response('[]', { status: 200, headers: { 'Content-Language': 'en' } }));

        await executeQueryHttpRequest(QueryHttpMethod.Get, makeOptions({ headers: { 'Accept-Language': 'fr' } }));
        await executeQueryHttpRequest(QueryHttpMethod.Get, makeOptions({ headers: { 'Accept-Language': 'fr' } }));

        expect(warn).toHaveBeenCalledTimes(1);
    });
});
