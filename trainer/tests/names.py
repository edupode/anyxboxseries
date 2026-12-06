# Xbox Game Trainer, by edupode. Makes launcher/SaveNamesData.cs: the lower-case names written as string literals in
# our own launcher/*.cs (the save modules' tables), so the everything view can put a name on a hashed key.
# Nothing of the game is read. Run again after the tables change:  python tests/names.py
import glob, os, re
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'launcher')
names = set()
for f in glob.glob(os.path.join(root, '*.cs')):
    if f.endswith('SaveNamesData.cs'):
        continue
    for lit in re.findall(r'"([^"\\r\n]{3,48})"', open(f, encoding='utf-8').read()):
        if re.fullmatch(r'[a-z][a-z0-9_]{2,47}', lit) and not re.fullmatch(r'[0-9a-f]{8}([a-z][0-9])?', lit):
            names.add(lit)
out = ['// Xbox Game Trainer, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).',
       '// Made by tests/names.py from the string literals of our own launcher/*.cs; do not edit by hand.',
       '', 'namespace XboxGameTrainer', '{', '    static class SaveNamesData', '    {',
       '        public static readonly string[] Names =', '        {']
row = []
for n in sorted(names):
    row.append('"%s",' % n)
    if sum(len(x) + 1 for x in row) > 100:
        out.append('            ' + ' '.join(row)); row = []
if row:
    out.append('            ' + ' '.join(row))
out += ['        };', '    }', '}', '']
open(os.path.join(root, 'SaveNamesData.cs'), 'w', encoding='utf-8', newline='\n').write('\n'.join(out))
print(len(names), 'names')
