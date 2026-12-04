// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { givenProject } from './given.js';

const project = givenProject();

it('prints help without a localization project', () => {
    const result = project.cli('--root', 'missing', '--help');
    expect(result.status).toBe(0);
    expect(result.stdout).toMatch(/cratis-l10n/);
});

it.each([[], ['bad'], ['add'], ['check', 'fr'], ['--root'], ['--nope'], ['check', '--server'], ['build', '--server', 'appsettings.json']])('returns a usage error for %j', (...args) => {
    expect(project.cli(...args).status).toBe(2);
});

it.each([['build'], ['add', 'fr'], ['export'], ['check']])('returns an I/O error from %j if the project cannot be read', (...args) => {
    expect(project.cli('--root', 'missing', ...args).status).toBe(2);
});
