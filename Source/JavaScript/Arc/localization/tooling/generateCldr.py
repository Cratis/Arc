# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.
"""Regenerate with python3 generateCldr.py <extracted cldr-json release directory>."""
import json
import re
import sys
from pathlib import Path

REVISION = '4d06be52b51bb2f75688d0abe55c52a66afed790'
root = Path(sys.argv[1])
core = root / 'cldr-json/cldr-core'
if root.name != 'cldr-json-' + REVISION or json.loads((core / 'package.json').read_text())['version'] != '48.0.0':
    raise ValueError('Expected CLDR 48.0.0')


def supplemental(name, key):
    return json.loads((core / f'supplemental/{name}.json').read_text())['supplemental'][key]


def relation(text):
    operand, modulus, operator, values = re.fullmatch(r'([nivwfte])(?: % (\d+))? (!?=) ([\d.,]+)', text).groups()
    ranges = [list(map(int, part.split('..'))) for part in values.split(',')]
    return [operand, int(modulus or 0), operator == '!=', [[r[0], r[-1]] for r in ranges]]


def categories(raw):
    result = {}
    for key, value in raw.items():
        rule = value.split('@')[0].strip()
        if rule:
            result[key.removeprefix('pluralRule-count-')] = [[relation(term) for term in group.split(' and ')] for group in rule.split(' or ')]
    return result


plurals = supplemental('plurals', 'plurals-type-cardinal')
parents = supplemental('parentLocales', 'parentLocales')['parentLocale']
systems = supplemental('numberingSystems', 'numberingSystems')
profiles = []
locales = {}
for file in sorted((root / 'cldr-json/cldr-numbers-full/main').glob('*/numbers.json')):
    tag = file.parent.name
    numbers = json.loads(file.read_text())['main'][tag]['numbers']
    system = numbers['defaultNumberingSystem']
    pattern = numbers['decimalFormats-numberSystem-' + system]['standard']
    if not re.fullmatch(r'(?:#+,)+#+0\.###', pattern):
        raise ValueError(f'{tag}: unsupported decimal pattern {pattern}')
    groups = pattern.split('.')[0].split(',')
    symbols = numbers['symbols-numberSystem-' + system]
    rule_tag = tag
    while rule_tag and rule_tag not in plurals:
        rule_tag = parents.get(rule_tag, rule_tag.rpartition('-')[0])
    profile = dict(primary=len(groups[-1]), secondary=len(groups[-2] if len(groups) == 3 else groups[-1]),
                   minimum=int(numbers['minimumGroupingDigits']), decimal=symbols['decimal'], group=symbols['group'],
                   minus=symbols['minusSign'], digits=list(systems[system]['_digits']), rules=categories(plurals.get(rule_tag, {})))
    if profile not in profiles:
        profiles.append(profile)
    locales[tag] = profiles.index(profile)


def emit(name, value, type_name):
    return f'export const {name}: {type_name} = ' + json.dumps(value, ensure_ascii=True, separators=(',', ':')) + ';\n'


licenses = [(root / 'LICENSE').read_text(), (core / 'LICENSE').read_text()]
output = '// Copyright (c) Cratis. All rights reserved.\n// Licensed under the MIT license. See LICENSE file in the project root for full license information.\n\n'
output += f'// Generated from unicode-org/cldr-json@{REVISION} by generateCldr.py.\n'
output += emit('unicodeNotice', '\n'.join(dict.fromkeys(licenses)), 'string')
output += emit('localeIndex', locales, 'Readonly<Record<string, number>>')
output += emit('localeProfiles', profiles, 'readonly unknown[]')
Path(__file__).with_name('cldrData.ts').write_text(output)
