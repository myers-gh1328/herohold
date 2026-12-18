"""Convert the pinned SRD 5.2.1 archive into Herohold's introductory catalog."""
import hashlib
import json
from pathlib import Path
import sys
import tarfile

ARCHIVE_SHA = "1619908283abf77a15c38a10bb249682d08c1aed7f5540ed4950a3e3ed3f1dad"
SOURCE = "SRD5.2.1"
archive = Path(sys.argv[1])
assert hashlib.sha256(archive.read_bytes()).hexdigest() == ARCHIVE_SHA
with tarfile.open(archive) as tar:
    member = next(m for m in tar.getmembers() if m.isfile() and m.name.endswith("creator-content-2024-v1.json"))
    data = json.load(tar.extractfile(member))
root = Path(__file__).resolve().parents[1] / "starter"
normalized = root / "data/imported/5etools"
raw = root / "data/raw/5etools"
abilities = dict(zip("123456", ["Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"]))

def write(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, indent=2, ensure_ascii=False) + "\n")

def features(rows):
    levels = {}
    for row in rows:
        levels.setdefault(str(row["level"]), []).append(row["name"])
    return levels, {row["name"]: row["description"] for row in rows}

def packages(record):
    return [{"name": "Gold", "items": [str(option["gold"]) + " GP"]}
            for option in record["equipment"]["options"] if option.get("gold") is not None]

# The introductory release supports Fighter/Champion. Class resource thresholds
# are taken from the Fighter Features table in SRD 5.2.1.
fighter = next(c for c in data["classes"] if c["name"] == "Fighter")
levels, descriptions = features(fighter["features"])
champion = fighter["subclasses"][0]
sublevels, subdescriptions = features(champion["features"])
styles = ["Archery", "Defense", "Great Weapon Fighting", "Two-Weapon Fighting"]
progression = {}
for level in range(1, 21):
    names = levels.get(str(level), [])
    if level in (7, 10, 15, 18):
        names = names + ["Subclass Feature"]
    rows = []
    for name in names:
        kind = "subclass_choice" if name in ("Fighter Subclass", "Subclass Feature") else "asi_or_feat" if name in ("Ability Score Improvement", "Epic Boon") else "automatic_feature"
        rows.append({"id": f"fighter_{level}_{name.lower().replace(' ', '_')}", "type": kind, "name": name, "source": "Fighter", "level": level})
    progression[str(level)] = {"features": rows, "resources": {"second_wind": 2 if level < 4 else 3 if level < 10 else 4,
        "weapon_mastery_count": 3 if level < 4 else 4 if level < 10 else 5 if level < 16 else 6}}
cls = {"name": "Fighter", "source": SOURCE, "hit_die": fighter["hitDie"], "primary_ability": ["Strength", "Dexterity"],
    "saving_throw_proficiencies": [abilities[x] for x in fighter["saves"]],
    "skill_choices": {"choose": fighter["skills"]["count"], "from": fighter["skills"]["options"]},
    "armor_proficiencies": [x.title() for x in fighter["armorProficiencies"]], "weapon_proficiencies": [x.title() for x in fighter["weaponProficiencies"]],
    "level_1_features": levels["1"], "level_features": levels, "feature_descriptions": descriptions, "progression": progression,
    "level_1_rules": progression["1"]["resources"], "class_options": {"fighting_style": styles},
    "subclasses": [{"id": "champion", "name": "Champion", "short_name": "Champion", "source": SOURCE, "level_features": sublevels, "feature_descriptions": subdescriptions}],
    "equipment_packages": packages(fighter), "starting_equipment": packages(fighter)[0]["items"]}
write(normalized / "classes.json", [cls])
human = next(s for s in data["species"] if s["name"] == "Human")
traits = {x["name"]: x["description"] for x in human["features"]}
write(normalized / "species.json", [{"name": "Human", "source": SOURCE, "size": "Small or Medium", "speed": human["speed"],
    "skill_choices": {"choose": 1, "from": list(data["skills"])}, "traits": list(traits), "trait_descriptions": traits}])
write(raw / "races.json", {"race": [{"name": "Human", "source": SOURCE}]})
backgrounds = []
by_feat = {f["id"]: f for f in data["feats"]}
for b in data["backgrounds"]:
    if b["name"] not in ("Soldier", "Criminal"):
        continue
    feat = by_feat[b["featId"]]["name"]
    tool = b["tools"]["choice"]
    backgrounds.append({"name": b["name"], "source": SOURCE, "description": b["description"],
        "ability_options": {"mode": "choose_weighted", "abilities": [abilities[x] for x in b["abilityAllocation"]["allowedAbilityIds"]], "primary_bonus": 2, "secondary_bonus": 1},
        "origin_feats": [feat], "skill_proficiencies": b["skills"], "tool_proficiencies": b["tools"]["fixed"],
        "tool_choices": {"choose": 1, "from": ["Any gaming set"]} if tool else None, "equipment_packages": packages(b), "equipment": packages(b)[0]["items"]})
write(normalized / "backgrounds.json", backgrounds)
feats = []
for f in data["feats"]:
    name = f["name"].replace("Two Weapon Fighting", "Two-Weapon Fighting")
    if name not in styles + ["Alert", "Savage Attacker", "Skilled", "Ability Score Improvement"]:
        continue
    feats.append({"id": f["id"].split(":")[-1], "name": name, "category": f["category"].lower().replace(" ", "_"), "source": SOURCE,
                  "description": f["description"], "repeatable": f["repeatable"]})
write(normalized / "feats.json", feats)
write(raw / "feats.json", {"feat": []})
write(normalized / "rules.json", {"skills": {k: abilities[v] for k, v in data["skills"].items()}, "origin_feats": ["Alert", "Savage Attacker", "Skilled"]})
properties = {"Two-Handed": "2H", "Ammunition": "A", "Finesse": "F", "Heavy": "H", "Light": "L", "Loading": "LD", "Reach": "R", "Thrown": "T", "Versatile": "V"}
items, weapons = [], []
tool_codes = {name: code for group, code in [("artisan", "AT"), ("instrument", "INS"), ("gaming", "GS")] for name in data["toolCategories"][group]}
for item in data["items"]:
    if item["magic"]:
        continue
    name = item["name"]
    record = {"name": name, "source": SOURCE, "type": tool_codes.get(name, "G"), "entries": [item["description"] or ""]}
    if item["weight"] is not None:
        record["weight"] = item["weight"]
    if item["filterType"] == "Weapon" and item["weaponCategory"] in ("simple", "martial") and item["damage"]:
        record.update(type="R" if item["attackType"] == "ranged" else "M", weapon=True, weaponCategory=item["weaponCategory"],
                      dmg1=item["damage"], dmgType={"Piercing":"P","Slashing":"S","Bludgeoning":"B"}.get(item["damageType"], item["damageType"]),
                      property=[properties[p] for p in item["properties"] if p in properties], mastery=[item["mastery"]] if item["mastery"] else [])
        if item["versatile"]: record["dmg2"] = item["versatile"]
        weapons.append({"name": name, "category": item["weaponCategory"].title(), "damage": item["damage"], "damage_type": item["damageType"], "mastery": item["mastery"] or ""})
    if name == "Thieves' Tools": record["type"] = "T"
    if item["filterType"] == "Armor":
        record["type"] = {"1": "LA", "2": "MA", "3": "HA", "4": "S"}.get(str(item["armorTypeId"]).lower(), "G")
        record["ac"] = item["armorClass"]
        if item["strengthRequirement"] is not None: record["strength"] = str(item["strengthRequirement"])
        record["stealth"] = bool(item["stealthCheck"])
    items.append(record)
write(raw / "items-base.json", {"baseitem": items})
write(raw / "items.json", {"item": []})
write(normalized / "equipment.json", sorted({x["name"] for x in items}))
write(normalized / "weapons.json", weapons)
# Fighter has no spellcasting. Additional playable content is added only when mapped.
write(normalized / "spells.json", [])
write(raw / "spells/spells-xphb.json", {"spell": []})
write(normalized / "beasts.json", [])
(root / "ATTRIBUTION.txt").write_text(data["source"]["attribution"] + "\n\nSource transformation: Fatecasters SRD 5.2.1 data v1-r2 (https://fatecasters.com/downloads/), CC BY 4.0. Adapted to Herohold's schema; selected records and manually mapped Fighter progression.\n")
