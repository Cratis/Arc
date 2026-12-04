// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { skippedCategories } from './sharedVectors.js';

it.skip.each(skippedCategories)('does not execute the %s category, which has no client implementation', () => {});
