#!/usr/bin/env python3
# Xbox Game Trainer, by edupode. The window texts in more languages:
#   python tests/lang.py keys     -> tests/lang/keys.json: every English text of App.L("en", "pt") in launcher/*.cs
#   python tests/lang.py build    -> launcher/LangData.cs from tests/lang/<code>.json ({"English text": "translation"})
# A text with no translation shows in English. Run "keys" after changing texts, translate the new ones, then "build".

import glob
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LANG = os.path.join(ROOT, "tests", "lang")
CODES = ["fr", "es", "de", "it"]

STR = r'"(?:[^"\\]|\\.)*"'
EXPR = r'(%s(?:\s*\+\s*%s)*)' % (STR, STR)
# App.L("en", "pt"), and T("en", "pt") (TrainerLauncher's text that is read again when the language changes)
CALL = re.compile(r'(?:App\.L|(?<![A-Za-z0-9_.])T)\(\s*' + EXPR + r'\s*,\s*' + EXPR + r'\s*\)', re.S)
ESC = {"n": "\n", "r": "\r", "t": "\t", "\\": "\\", '"': '"', "0": "\0", "'": "'"}


def unquote(expr):
    """A C# string expression of literals joined by + as its text."""
    out = []
    for lit in re.findall(STR, expr):
        body = lit[1:-1]

        def esc(m):
            e = m.group(1)
            return chr(int(e[1:], 16)) if e.startswith("u") else ESC.get(e, e)
        out.append(re.sub(r'\\(u[0-9a-fA-F]{4}|.)', esc, body))
    return "".join(out)


def keys():
    seen = []
    for f in sorted(glob.glob(os.path.join(ROOT, "launcher", "*.cs"))):
        if os.path.basename(f) == "LangData.cs":
            continue
        text = open(f, encoding="utf-8").read()
        for m in CALL.finditer(text):
            en = unquote(m.group(1))
            if en not in seen:
                seen.append(en)
    return seen


def cs(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"').replace("\r", "\\r").replace("\n", "\\n").replace("\t", "\\t") + '"'


def load(code):
    p = os.path.join(LANG, code + ".json")
    return json.load(open(p, encoding="utf-8")) if os.path.exists(p) else {}


def main():
    os.makedirs(LANG, exist_ok=True)
    ks = keys()
    if sys.argv[1:] == ["keys"]:
        json.dump(ks, open(os.path.join(LANG, "keys.json"), "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
        print(len(ks), "texts")
        for code in CODES:
            have = load(code)
            print(code, "missing", sum(1 for k in ks if k not in have))
        return
    out = ["// Xbox Game Trainer, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).",
           "// Made by tests/lang.py from tests/lang/*.json; do not edit by hand.",
           "",
           "using System.Collections.Generic;",
           "",
           "namespace XboxGameTrainer",
           "{",
           "    static class LangData",
           "    {",
           "        static Dictionary<string, Dictionary<string, string>> all;",
           "",
           "        /// The text in the language `code`, or null if it has none.",
           "        public static string Get(string code, string en)",
           "        {",
           "            if (all == null) all = Make();",
           "            Dictionary<string, string> d; string t;",
           "            return all.TryGetValue(code, out d) && d.TryGetValue(en, out t) ? t : null;",
           "        }",
           "",
           "        static Dictionary<string, Dictionary<string, string>> Make()",
           "        {",
           "            var made = new Dictionary<string, Dictionary<string, string>>();"]
    done = {}
    for code in CODES:
        have = load(code)
        out.append("            made[" + cs(code) + "] = Pairs(new[] {")
        n = 0
        for k in ks:
            if have.get(k):
                out.append("                " + cs(k) + ", " + cs(have[k]) + ",")
                n += 1
        out.append("            });")
        done[code] = n
    out += ["            return made;",
            "        }",
            "",
            "        static Dictionary<string, string> Pairs(string[] p)",
            "        {",
            "            var d = new Dictionary<string, string>();",
            "            for (int i = 0; i + 1 < p.Length; i += 2) d[p[i]] = p[i + 1];",
            "            return d;",
            "        }",
            "    }",
            "}",
            ""]
    open(os.path.join(ROOT, "launcher", "LangData.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(out))
    for code in CODES:
        print(code, done[code], "of", len(ks), "translated")


if __name__ == "__main__":
    main()
