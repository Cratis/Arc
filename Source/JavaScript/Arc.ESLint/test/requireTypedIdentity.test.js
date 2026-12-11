import tsParser from '@typescript-eslint/parser';
import { RuleTester } from 'eslint';
import { afterAll, describe, it } from 'vitest';
import { requireTypedIdentity } from '../lib/requireTypedIdentity.js';

RuleTester.afterAll = afterAll;
RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const ruleTester = new RuleTester({
    languageOptions: { parser: tsParser, ecmaVersion: 'latest', sourceType: 'module' },
});

const react = "import { useIdentity } from '@cratis/arc.react';\n";
const provider = "import { IdentityProvider } from '@cratis/arc/identity';\n";

ruleTester.run('require-typed-identity', requireTypedIdentity, {
    valid: [
        // explicit concrete generics
        react + 'useIdentity<Details>();',
        provider + 'IdentityProvider.getCurrent<Details>();',
        // constructor-based inference, including the overload with a default
        react + 'useIdentity(Details);',
        react + 'useIdentity(Details, defaults);',
        provider + 'IdentityProvider.getCurrent(Details);',
        provider + 'IdentityProvider.refresh(Details);',
        // typed defaults and inferred details
        react + 'useIdentity({ name: "" });',
        react + 'useIdentity(new Details());',
        react + 'useIdentity(defaults);',
        react + 'useIdentity(defaults as Details);',
        react + 'useIdentity<Details>(undefined);',
        // import aliases and namespace imports
        "import { useIdentity as useWho } from '@cratis/arc.react';\nuseWho(Details);",
        "import * as arc from '@cratis/arc.react';\narc.useIdentity(Details);",
        "import * as arc from '@cratis/arc';\narc.IdentityProvider.getCurrent<Details>();",
        "import { IdentityProvider as Ids } from '@cratis/arc';\nIds.getCurrent(Details);",
        // unrelated functions and packages with the same names
        'function useIdentity() {}\nuseIdentity();',
        "import { useIdentity } from './local';\nuseIdentity();",
        "import { useIdentity } from 'other-lib';\nuseIdentity<any>();",
        "import { IdentityProvider } from 'other-lib';\nIdentityProvider.getCurrent();",
        "import { useIdentity } from '@cratis/arc.react';\nfunction f(useIdentity) { useIdentity(); }",
        // other methods of the provider are not identity reads
        provider + 'IdentityProvider.clearCache();',
        provider + 'IdentityProvider.getCurrentSomething();',
        // not a call
        react + 'const hook = useIdentity;',
    ],
    invalid: [
        { code: react + 'useIdentity();', errors: [{ messageId: 'missing' }] },
        { code: react + 'useIdentity(undefined);', errors: [{ messageId: 'missing' }] },
        { code: react + 'useIdentity(null);', errors: [{ messageId: 'missing' }] },
        { code: react + 'useIdentity<any>();', errors: [{ messageId: 'weak' }] },
        { code: react + 'useIdentity<unknown>();', errors: [{ messageId: 'weak' }] },
        { code: react + 'useIdentity<any>(Details);', errors: [{ messageId: 'weak' }] },
        { code: react + 'useIdentity({} as any);', errors: [{ messageId: 'weak' }] },
        { code: react + 'useIdentity(defaults as unknown);', errors: [{ messageId: 'weak' }] },
        { code: provider + 'IdentityProvider.getCurrent();', errors: [{ messageId: 'missing' }] },
        { code: provider + 'IdentityProvider.refresh();', errors: [{ messageId: 'missing' }] },
        { code: provider + 'IdentityProvider.getCurrent<unknown>();', errors: [{ messageId: 'weak' }] },
        { code: "import { useIdentity as useWho } from '@cratis/arc.react';\nuseWho();", errors: [{ messageId: 'missing' }] },
        { code: "import * as arc from '@cratis/arc.react';\narc.useIdentity();", errors: [{ messageId: 'missing' }] },
        { code: "import * as arc from '@cratis/arc/identity';\narc.IdentityProvider.getCurrent();", errors: [{ messageId: 'missing' }] },
        { code: "import { IdentityProvider as Ids } from '@cratis/arc';\nIds.getCurrent<any>();", errors: [{ messageId: 'weak' }] },
    ],
});
