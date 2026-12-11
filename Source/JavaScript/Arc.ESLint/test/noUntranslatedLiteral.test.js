import { RuleTester } from 'eslint';
import { afterAll, describe, it } from 'vitest';
import { noUntranslatedLiteral } from '../lib/noUntranslatedLiteral.js';

RuleTester.afterAll = afterAll;
RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const ruleTester = new RuleTester({
    languageOptions: { ecmaVersion: 'latest', sourceType: 'module', parserOptions: { ecmaFeatures: { jsx: true } } },
});

ruleTester.run('no-untranslated-literal', noUntranslatedLiteral, {
    valid: [
        "const a = <h1>{t('app.hours.title')}</h1>;",
        "const a = <input placeholder={t('app.hours.search')} />;",
        'const a = <span>{count}</span>;',
        'const a = <span>42</span>;',
        'const a = <span> - </span>;',
        'const a = <span>{1}</span>;',
        "const a = <button data-testid=\"save-button\" className=\"primary\" type=\"submit\" />;",
        "const a = <img src=\"/logo.png\" alt={t('app.shell.logo')} />;",
        "const a = <Field label={cond ? t('app.a.b') : t('app.a.c')} />;",
        "const a = <Field label={`${prefix}`} />;",
        "const a = <Field label=\"\" />;",
        "const a = 'Plain strings outside JSX are not checked';",
        { code: 'const a = <b>OK</b>;', options: [{ allow: ['OK'] }] },
        { code: 'const a = <b>v1.2 build</b>;', options: [{ allow: ['/^v\\d/'] }] },
        { code: 'const a = <Field tooltip="Some text" />;' },
        { code: 'const a = <Field tooltip="Some text" />;', options: [{ props: ['label'] }] },
    ],
    invalid: [
        { code: 'const a = <h1>Hours</h1>;', errors: [{ messageId: 'jsxText', data: { text: 'Hours' } }] },
        { code: 'const a = <p>\n  Register hours\n</p>;', errors: [{ messageId: 'jsxText', data: { text: 'Register hours' } }] },
        { code: "const a = <p>{'Hello'}</p>;", errors: [{ messageId: 'jsxText', data: { text: 'Hello' } }] },
        { code: 'const a = <p>{`Hello ${name}`}</p>;', errors: [{ messageId: 'jsxText', data: { text: 'Hello' } }] },
        { code: "const a = <p>{ok && 'Saved'}</p>;", errors: [{ messageId: 'jsxText', data: { text: 'Saved' } }] },
        { code: "const a = <p>{ok ? 'Saved' : t('app.a.b')}</p>;", errors: [{ messageId: 'jsxText', data: { text: 'Saved' } }] },
        { code: 'const a = <input placeholder="Search" />;', errors: [{ messageId: 'prop', data: { prop: 'placeholder', text: 'Search' } }] },
        { code: "const a = <Field label={'Name'} />;", errors: [{ messageId: 'prop', data: { prop: 'label', text: 'Name' } }] },
        { code: 'const a = <Field title={`Edit ${name}`} />;', errors: [{ messageId: 'prop', data: { prop: 'title', text: 'Edit' } }] },
        { code: 'const a = <button aria-label="Close" />;', errors: [{ messageId: 'prop', data: { prop: 'aria-label', text: 'Close' } }] },
        { code: 'const a = <img alt="Logo" />;', errors: [{ messageId: 'prop', data: { prop: 'alt', text: 'Logo' } }] },
        { code: 'const a = <Table header="Name" />;', errors: [{ messageId: 'prop', data: { prop: 'header', text: 'Name' } }] },
        { code: "const a = <Field label={ok ? 'Yes' : 'No'} />;", errors: [{ messageId: 'prop' }, { messageId: 'prop' }] },
        { code: 'const a = <Field tooltip="Some text" />;', options: [{ additionalProps: ['tooltip'] }], errors: [{ messageId: 'prop' }] },
        { code: 'const a = <b>Cancel</b>;', options: [{ allow: ['OK'] }], errors: [{ messageId: 'jsxText' }] },
    ],
});
