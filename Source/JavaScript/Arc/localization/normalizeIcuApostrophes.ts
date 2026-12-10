// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

type Context = 'text' | 'plural-text' | 'select' | 'plural' | 'style';

/** FormatJS quotes angle brackets even with tags disabled. In ICU MF1 text they are not syntax. */
export function normalizeIcuApostrophes(message: string): string {
    if (!/'[<>]/u.test(message)) return message;

    const contexts: Context[] = ['text'];
    // Match only enough of an argument header to identify the context of a following branch.
    const branchHeader = /[^,{}]*,\p{Pattern_White_Space}*(select|plural|selectordinal)\p{Pattern_White_Space}*,/uy;
    let quoted = false;
    return message.replace(/''|'|[{}]/gu, (token: string, index: number) => {
        const context = contexts[contexts.length - 1];
        if (token === "'") {
            const next = message[index + 1];
            if (!quoted && needsEscaping(context, next)) return "''";
            quoted = quotedAfterApostrophe(quoted, context, next);
            return token;
        }
        if (quoted) return token;
        switch (token) {
            case '{':
                branchHeader.lastIndex = index + 1;
                contexts.push(childContext(context, branchHeader, message));
                break;
            case '}':
                if (contexts.length > 1) contexts.pop();
                break;
        }
        return token;
    });
}

function isText(context: Context): boolean {
    return context === 'text' || context === 'plural-text';
}

function needsEscaping(context: Context, next: string): boolean {
    return isText(context) && (next === '<' || next === '>');
}

function quotedAfterApostrophe(quoted: boolean, context: Context, next: string): boolean {
    if (quoted) return false;
    // Simple argument styles quote any apostrophe; complex argument headers are not message text.
    if (context === 'style') return true;
    if (!isText(context)) return false;
    return next === '{' || next === '}' || (next === '#' && context === 'plural-text');
}

function childContext(parent: Context, branchHeader: RegExp, message: string): Context {
    switch (parent) {
        case 'style': return 'style';
        case 'select': return 'text';
        case 'plural': return 'plural-text';
        default: {
            const type = branchHeader.exec(message)?.[1];
            return type === 'select' ? 'select' : type ? 'plural' : 'style';
        }
    }
}
