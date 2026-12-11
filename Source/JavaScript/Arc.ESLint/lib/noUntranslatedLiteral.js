const DEFAULT_PROPS = ['label', 'title', 'placeholder', 'aria-label', 'alt', 'header'];
const HAS_LETTER = /\p{L}/u;

// Opt-in rule for applications migrating to message catalogs. It flags human-readable string literals
// written straight into JSX text or into common label props, so new hard-coded English does not creep in
// while text is being moved to `t('app.<feature>.<key>')`.
//
// Accepted without a report: t() and other calls, numbers, identifiers, test ids and any other prop, text without
// a letter (punctuation, digits, symbols), and anything matching the `allow` option. Opt out for one place with
// `// eslint-disable-next-line @cratis/arc/no-untranslated-literal` (or `{/* eslint-disable-next-line ... */}` in JSX).
export const noUntranslatedLiteral = {
    meta: {
        type: 'suggestion',
        docs: {
            description: 'Disallow hard-coded text in JSX text and label props; use a localized message instead. Opt-in.',
            recommended: false,
            url: 'https://github.com/Cratis/Arc/blob/main/Source/JavaScript/Arc.ESLint/README.md',
        },
        schema: [{
            type: 'object',
            properties: {
                props: { type: 'array', items: { type: 'string' }, description: 'Props whose string value is user-visible text. Replaces the defaults.' },
                additionalProps: { type: 'array', items: { type: 'string' } },
                allow: { type: 'array', items: { type: 'string' }, description: 'Exact texts, or /regex/ entries, that are accepted.' },
            },
            additionalProperties: false,
        }],
        messages: {
            jsxText: "Hard-coded text '{{text}}' in JSX. Use a localized message such as t('app.<feature>.<key>').",
            prop: "Hard-coded text '{{text}}' in the '{{prop}}' prop. Use a localized message such as t('app.<feature>.<key>').",
        },
    },
    create(context) {
        const options = context.options[0] ?? {};
        const props = new Set([...(options.props ?? DEFAULT_PROPS), ...(options.additionalProps ?? [])]);
        const allowed = (options.allow ?? []).map(entry => {
            const regex = /^\/(.+)\/([a-z]*)$/u.exec(entry);
            return regex ? { test: text => new RegExp(regex[1], regex[2]).test(text) } : { test: text => text === entry };
        });

        const isReportable = text => {
            const trimmed = text.replace(/\s+/gu, ' ').trim();
            return HAS_LETTER.test(trimmed) && !allowed.some(entry => entry.test(trimmed)) ? trimmed : undefined;
        };

        // The literal text a value can render, looking through conditionals and logical expressions.
        function* textsOf(node) {
            if (!node) return;
            switch (node.type) {
                case 'Literal':
                    if (typeof node.value === 'string') yield { node, text: node.value };
                    break;
                case 'TemplateLiteral': {
                    const text = node.quasis.map(quasi => quasi.value.cooked ?? '').join(' ');
                    yield { node, text };
                    break;
                }
                case 'ConditionalExpression':
                    yield* textsOf(node.consequent);
                    yield* textsOf(node.alternate);
                    break;
                case 'LogicalExpression':
                    yield* textsOf(node.right);
                    break;
                default:
                    break;
            }
        }

        return {
            JSXText(node) {
                const text = isReportable(node.value);
                if (text) context.report({ node, messageId: 'jsxText', data: { text } });
            },
            JSXExpressionContainer(node) {
                if (node.parent.type === 'JSXAttribute') return;
                for (const found of textsOf(node.expression)) {
                    const text = isReportable(found.text);
                    if (text) context.report({ node: found.node, messageId: 'jsxText', data: { text } });
                }
            },
            JSXAttribute(node) {
                const name = node.name.type === 'JSXNamespacedName' ? `${node.name.namespace.name}:${node.name.name.name}` : node.name.name;
                if (!props.has(name) || !node.value) return;
                const value = node.value.type === 'JSXExpressionContainer' ? node.value.expression : node.value;
                for (const found of textsOf(value)) {
                    const text = isReportable(found.text);
                    if (text) context.report({ node: found.node, messageId: 'prop', data: { prop: name, text } });
                }
            },
        };
    },
};

export default noUntranslatedLiteral;
