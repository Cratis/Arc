// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import packageInfo from '../package.json' with { type: 'json' };

/** Baked into both package builds from the manifest stamped by the release workflow. */
export const arcCoreVersion: string = packageInfo.version;
