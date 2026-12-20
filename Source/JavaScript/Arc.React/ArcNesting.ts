// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';

/**
 * True inside an `<Arc>`. An `<Arc>` nested in another one, such as a provider a host gives a plugged-in part with its own
 * `apiBasePath`, leaves the process-wide fallback (`Globals`, the root identity provider) to the outermost one: otherwise the
 * last provider to render would redirect every command or query made outside React to the nested part's API.
 */
export const ArcNestingContext = React.createContext(false);
