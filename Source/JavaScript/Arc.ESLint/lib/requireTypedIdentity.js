const ARC_PACKAGE = /^@cratis\/arc(\.[a-z]+)*(\/.+)?$/u;

// Arc identity APIs and the shape of their details type:
//   hook   - useIdentity(type?, default?) / useIdentity(default?), from @cratis/arc.react
//   static - IdentityProvider.getCurrent(type?) / IdentityProvider.refresh(type?), from @cratis/arc(/identity)
const HOOKS = new Set(['useIdentity']);
const PROVIDERS = new Set(['IdentityProvider']);
const PROVIDER_METHODS = new Set(['getCurrent', 'refresh']);

const isNothing = node => node.type === 'Identifier' && node.name === 'undefined'
    || node.type === 'Literal' && node.value === null && !node.regex && !node.bigint;

const isWeakType = node => node?.type === 'TSAnyKeyword' || node?.type === 'TSUnknownKeyword';

// Looks through `x as any`, `<any>x`, `x satisfies any`, `x!` and parentheses.
const isWeaklyTyped = node => {
    if (!node) return false;
    switch (node.type) {
        case 'TSAsExpression':
        case 'TSTypeAssertion':
        case 'TSSatisfiesExpression':
            return isWeakType(node.typeAnnotation);
        case 'TSNonNullExpression':
            return isWeaklyTyped(node.expression);
        default:
            return false;
    }
};

// Opt-in rule that keeps identity details from silently staying `any` / `unknown`. It resolves the call to an
// import from an `@cratis/arc*` package (named, aliased or namespace import) - a function that merely happens to be called
// `useIdentity` is never reported.
//
// Accepted: an explicit concrete type argument (`useIdentity<Details>()`), a details constructor
// (`useIdentity(Details)`, `IdentityProvider.getCurrent(Details)`), and a default that carries its own type (an object
// literal, `new Details()`, a typed variable). Reported: no type information at all, or `any` / `unknown` written out
// as the details type argument or as a cast on the argument.
//
// Note: a type argument is compile-time only. Only passing the constructor makes Arc deserialize the details into that
// class at runtime.
export const requireTypedIdentity = {
    meta: {
        type: 'suggestion',
        docs: {
            description: 'Require Arc identity calls to carry a concrete details type instead of leaving it any/unknown. Opt-in.',
            recommended: false,
            url: 'https://github.com/Cratis/Arc/blob/main/Source/JavaScript/Arc.ESLint/README.md',
        },
        schema: [],
        messages: {
            missing: "'{{name}}' has no details type, so the details stay untyped. Pass the details class (e.g. {{name}}(MyDetails)), or give a concrete type argument (e.g. {{name}}<MyDetails>()). A type argument alone is compile-time only; passing the class is what deserializes at runtime.",
            weak: "'{{name}}' declares its details as any/unknown. Use a concrete details type, passing the details class when runtime deserialization is needed.",
        },
    },
    create(context) {
        const sourceCode = context.sourceCode;

        // Resolves an identifier to its import binding, honouring shadowing.
        const importOf = identifier => {
            let scope = sourceCode.getScope(identifier);
            while (scope) {
                const variable = scope.set.get(identifier.name);
                if (variable) {
                    const definition = variable.defs[0];
                    if (definition?.type !== 'ImportBinding' || !ARC_PACKAGE.test(definition.parent.source.value)) return undefined;
                    const specifier = definition.node;
                    if (specifier.type === 'ImportNamespaceSpecifier') return { namespace: true };
                    if (specifier.type === 'ImportSpecifier') {
                        return { imported: specifier.imported.name ?? specifier.imported.value };
                    }
                    return undefined;
                }
                scope = scope.upper;
            }
            return undefined;
        };

        const propertyName = member => {
            if (!member.computed && member.property.type === 'Identifier') return member.property.name;
            if (member.computed && member.property.type === 'Literal') return String(member.property.value);
            return undefined;
        };

        // The imported Arc export that an expression refers to: `useIdentity`, `ns.useIdentity`, `Provider`, `ns.Provider`.
        const arcExport = node => {
            if (node.type === 'Identifier') return importOf(node)?.imported;
            if (node.type === 'MemberExpression' && node.object.type === 'Identifier' && importOf(node.object)?.namespace) {
                return propertyName(node);
            }
            return undefined;
        };

        const identityCall = callee => {
            const direct = arcExport(callee);
            if (direct && HOOKS.has(direct)) return { name: 'useIdentity', hook: true };
            if (callee.type === 'MemberExpression') {
                const method = propertyName(callee);
                const owner = arcExport(callee.object);
                if (method && PROVIDER_METHODS.has(method) && owner && PROVIDERS.has(owner)) {
                    return { name: `IdentityProvider.${method}`, hook: false };
                }
            }
            return undefined;
        };

        return {
            CallExpression(node) {
                const call = identityCall(node.callee);
                if (!call) return;

                const typeArguments = (node.typeArguments ?? node.typeParameters)?.params ?? [];
                const data = { name: call.name };

                if (typeArguments.some(isWeakType) || node.arguments.some(isWeaklyTyped)) {
                    context.report({ node, messageId: 'weak', data });
                    return;
                }
                if (typeArguments.length > 0) return;

                // Without type arguments the details type is only known through an argument.
                const informative = node.arguments.some(argument => argument.type !== 'SpreadElement' && !isNothing(argument));
                if (!informative) context.report({ node, messageId: 'missing', data });
            },
        };
    },
};

export default requireTypedIdentity;
