// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ICanBeConfigured } from '@cratis/arc';
import type { ArcConfiguration } from './ArcContext.js';

/** Scopes Arc clients without requiring existing custom query implementations to add a method. */
export function configureRequestDefaults(client: ICanBeConfigured, arc: ArcConfiguration): void {
    if (client.setRequestDefaults) {
        client.setRequestDefaults({ locale: arc.localeStore, httpHeadersCallback: arc.httpHeadersCallback });
    } else {
        client.setHttpHeadersCallback(arc.httpHeadersCallback ?? (() => ({})));
    }
}
