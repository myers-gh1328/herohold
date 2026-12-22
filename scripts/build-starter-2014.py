"""Extract the 2014 SRD spell catalog from the pinned Creative Commons PDF."""
import hashlib
import json
from collections import defaultdict
from pathlib import Path
import re
import subprocess
import sys

from starter_2014_classes import classes
from starter_2014_origins import backgrounds, feats, species
from starter_2014_equipment import equipment

PDF_SHA = "2504d2a0abb0a4d491a939be4f17910a2dde0312570ab8d208080225ccf0a1f0"
SOURCE = "SRD5.1"
SCHOOLS = {"abjuration": "A", "conjuration": "C", "divination": "D", "enchantment": "E",
           "evocation": "V", "illusion": "I", "necromancy": "N", "transmutation": "T"}


def extract(pdf):
    if hashlib.sha256(pdf.read_bytes()).hexdigest() != PDF_SHA:
        raise ValueError("Unexpected SRD PDF checksum")
    text = subprocess.check_output(["pdftotext", "-raw", str(pdf), "-"]).decode("utf-8")
    text = re.sub(r"\t\r\s*\xa0", " ", text)
    text = re.sub(r"\fSystem Reference Document 5\.1 +\d+ *\n?", "\n", text)
    text = re.sub(r"[-­‐‑]+", "-", text).replace("’", "'")
    return "\n".join(line.strip() for line in text.split("\n"))


def spells(text):
    lists, descriptions = text.split("\nSpell Lists\n", 1)[1].split("\nSpell Descriptions\n", 1)
    descriptions = descriptions.split("\nTraps\n", 1)[0]
    classes = defaultdict(list)
    levels = {}
    caster = None
    level = None
    for line in lists.splitlines():
        if line.endswith(" Spells"):
            caster = line[:-7]
        elif line.startswith("Cantrips"):
            level = 0
        elif re.fullmatch(r"[1-9](st|nd|rd|th) Level", line):
            level = int(line[0])
        elif line:
            if caster is None or level is None:
                raise ValueError(f"Spell outside class list: {line}")
            if line in levels and levels[line] != level:
                raise ValueError(f"Conflicting spell levels: {line}")
            classes[line].append(caster)
            levels[line] = level

    school = "|".join(SCHOOLS)
    header = rf"^([^\n]+)\n((?:[1-9](?:st|nd|rd|th)-level (?:{school})|(?:{school}) cantrip)(?: \(ritual\))?)\nCasting Time:"
    matches = list(re.finditer(header, descriptions, re.MULTILINE | re.IGNORECASE))
    if len(matches) != 319 or {match[1] for match in matches} != set(classes):
        raise ValueError("Spell descriptions do not match the 319 SRD spell-list entries")
    records = []
    for index, match in enumerate(matches):
        name, designation = match.groups()
        designation = designation.lower()
        spell_level = 0 if "cantrip" in designation else int(designation[0])
        if levels[name] != spell_level:
            raise ValueError(f"Conflicting spell description level: {name}")
        school = next(school for school in SCHOOLS if school in designation)
        end = matches[index + 1].start() if index + 1 < len(matches) else len(descriptions)
        body = descriptions[match.end():end]
        fields = re.fullmatch(r"(.*?)\nRange:(.*?)\nComponents?:(.*?)\nDuration:([^\n]*)\n(.*)", body, re.DOTALL)
        if not fields:
            raise ValueError(f"Incomplete spell fields: {name}")
        casting, spell_range, components, duration, description = [" ".join(field.split()) for field in fields.groups()]
        component_codes, _, material = components.partition("(")
        codes = [code.strip() for code in component_codes.split(",")]
        if any(code not in ("V", "S", "M") for code in codes):
            raise ValueError(f"Unrecognized components: {name}: {components}")
        record = dict(name=name, source=SOURCE, level=spell_level, school=school.title(), school_code=SCHOOLS[school],
                      classes=classes[name], description=description, casting_time=casting, range=spell_range,
                      components=codes, components_known=True, duration=duration, ritual="(ritual)" in designation)
        if material:
            record["material_description"] = material.removesuffix(")")
        if "System Reference Document" in description:
            raise ValueError(f"Unexpected page header: {name}")
        records.append(record)
    return records


def main():
    text = extract(Path(sys.argv[1]))
    records = spells(text)
    root = Path(__file__).resolve().parents[1] / "starter" / "2014"
    root.mkdir(parents=True, exist_ok=True)
    (root / "spells.json").write_text(json.dumps(records, indent=2, ensure_ascii=False) + "\n")
    raw = {"spell": [{"name": spell["name"], "source": SOURCE, "level": spell["level"],
                      "meta": {"ritual": spell["ritual"]}} for spell in records]}
    (root / "spells-raw.json").write_text(json.dumps(raw, indent=2, ensure_ascii=False) + "\n")
    for name, extract_records in (("classes", classes), ("species", species), ("backgrounds", backgrounds), ("feats", feats)):
        (root / f"{name}.json").write_text(json.dumps(extract_records(text, SOURCE), indent=2, ensure_ascii=False) + "\n")
    for name, records in equipment(text, SOURCE).items():
        (root / f"{name}.json").write_text(json.dumps(records, indent=2, ensure_ascii=False) + "\n")


if __name__ == "__main__":
    main()
