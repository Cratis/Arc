// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { GetHttpHeaders } from './GetHttpHeaders.js';
import type { LocaleStore } from './localization/index.js';

/** Request defaults scoped to an Arc client instead of inherited from Globals. */
export interface RequestDefaults {
    readonly locale?: LocaleStore;
    readonly httpHeadersCallback?: GetHttpHeaders;
}
