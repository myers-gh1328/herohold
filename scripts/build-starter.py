"""Convert the pinned SRD 5.2.1 archive into Herohold's bundled catalog."""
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

def clean(text):
    return text.replace("’", "'").replace("–", "-")

# Resource thresholds from the SRD class tables.
def resources(name, level, casting):
    r = {}
    if name == "Fighter":
        r = {"second_wind": 2 if level < 4 else 3 if level < 10 else 4, "weapon_mastery_count": 3 if level < 4 else 4 if level < 10 else 5 if level < 16 else 6}
    elif name == "Barbarian":
        r = {"rages": 2 if level < 3 else 3 if level < 6 else 4 if level < 12 else 5 if level < 17 else 6, "rage_damage": 2 if level < 9 else 3 if level < 16 else 4, "weapon_mastery_count": 2 if level < 4 else 3 if level < 10 else 4}
    elif name == "Bard":
        r = {"bardic_die": f"1d{6 if level < 5 else 8 if level < 10 else 10 if level < 15 else 12}"}
    elif name == "Cleric":
        r = {"channel_divinity": 0 if level < 2 else 2 if level < 6 else 3 if level < 18 else 4}
    elif name == "Druid":
        r = {"wild_shape": 0 if level < 2 else 2 if level < 6 else 3 if level < 17 else 4}
    elif name == "Monk":
        r = {"martial_arts_die": f"1d{6 if level < 5 else 8 if level < 11 else 10 if level < 17 else 12}", "focus_points": level if level >= 2 else 0, "unarmored_movement": 0 if level < 2 else 10 if level < 6 else 15 if level < 10 else 20 if level < 14 else 25 if level < 18 else 30}
    elif name == "Paladin":
        r = {"lay_on_hands_pool": 5 * level, "channel_divinity": 0 if level < 3 else 2 if level < 11 else 3, "weapon_mastery_count": 2}
    elif name == "Ranger":
        r = {"favored_enemy": 2 if level < 5 else 3 if level < 9 else 4 if level < 13 else 5 if level < 17 else 6, "weapon_mastery_count": 2}
    elif name == "Rogue":
        r = {"sneak_attack": f"{(level+1)//2}d6", "weapon_mastery_count": 2}
    elif name == "Sorcerer":
        r = {"sorcery_points": level if level >= 2 else 0}
    elif name == "Warlock":
        slots = casting["slots"][level]
        count = next(n for n in reversed(slots) if n)
        r = {"eldritch_invocations": 1 if level == 1 else 3 if level < 5 else 5 if level < 7 else 6 if level < 9 else 7 if level < 12 else 8 if level < 15 else 9 if level < 18 else 10,
             "spell_slot_count": count, "pact_slot_level": len(slots)}
    return r

styles = ["Archery", "Defense", "Great Weapon Fighting", "Two-Weapon Fighting"]
short_names = {"College of Lore": "Lore", "Life Domain": "Life", "Circle of the Land": "Land", "Path of the Berserker": "Berserker",
               "Warrior of the Open Hand": "Open Hand", "Oath of Devotion": "Devotion", "Draconic Sorcery": "Draconic", "Fiend Patron": "Fiend"}
classes = []
for c in data["classes"]:
    name = c["name"]
    levels, descriptions = features(c["features"])
    levels = {k: [clean(n) for n in v] for k,v in levels.items()}
    descriptions = {clean(k): v for k,v in descriptions.items()}
    sub = c["subclasses"][0]
    sl, sd = features(sub["features"])
    sl = {k: [clean(n) for n in v] for k,v in sl.items()}
    sd = {clean(k): v for k,v in sd.items()}
    sn = sub["name"]
    subclass = {"id": sub.get("canonicalId",sub["id"]).split(":")[-1], "name": sn, "short_name": short_names.get(sn,sn), "source": SOURCE,
                "level_features": sl, "feature_descriptions": sd,
                "grants_by_level": {k: {"always_prepared_spells": [clean(x) for x in v]} for k,v in (sub.get("alwaysPrepared") or {}).items()}}
    if name == "Ranger": subclass["subclass_options"] = {"hunters_prey":{"choose":1,"from":["Colossus Slayer","Horde Breaker"]}}
    if name == "Druid":
        subclass["subclass_options"] = {"structured_spell_choice":{"id":"land_spell_group","type":"structured_spell_choice","name":"Subclass spell group","required":True,"choose":1,
            "options":[{"id":o["id"],"name":o["name"],"granted_spells_by_level":{**o["spellsByDruidLevel"],"3":[o["cantrip"],*o["spellsByDruidLevel"]["3"]]}} for o in data["options"]["land-types"]]}}
    if name == "Bard": subclass["subclass_options"] = {"lore_skills":{"choose":3,"from":list(data["skills"])}}
    if name == "Wizard": subclass["subclass_options"] = {"savant_spells":{"choose":2,"from":{"class":"Wizard","school":"V"}}, "savant_spell_choices_by_level":{str(l):{"choose":2 if l==3 else 1,"maximum_spell_level":(l+1)//2,"from":{"class":"Wizard","school":"V"}} for l in range(3,18,2)}}
    options = {}
    if name in ("Fighter","Ranger","Paladin"):
        options["fighting_style"] = styles + (["Blessed Warrior"] if name=="Paladin" else ["Druidic Warrior"] if name=="Ranger" else [])
    if name == "Cleric": options["divine_order"] = [o["name"] for o in data["options"]["divine-order"]]
    if name == "Druid": options["primal_order"] = [o["name"] for o in data["options"]["primal-order"]]
    if name == "Rogue": options["expertise"] = {"choose":2,"from":"proficient_skills"}
    if name == "Warlock":
        options["eldritch_invocations"] = {"choose":1,"options":[{"name":clean(o["name"]),"source":SOURCE,"description":o["description"],
            "prerequisites":{"minimum_warlock_level":o.get("prerequisites",{}).get("level",1)}} for o in data["options"]["eldritch-invocations"]]}
    casting = c["casting"]
    progression = {}
    for level in range(1,21):
        names = levels.get(str(level),[])
        if str(level) in sl and level != 3: names = names + ["Subclass Feature"]
        rows = []
        for n in names:
            kind = "subclass_choice" if n.endswith(" Subclass") or n == "Subclass Feature" else "asi_or_feat" if n in ("Ability Score Improvement","Epic Boon") else "automatic_feature"
            rows.append({"id":f"{name.lower()}_{level}_{n.lower().replace(' ','_')}","type":kind,"name":n,"source":name,"level":level})
        if level == 3 and not any(r["type"]=="subclass_choice" for r in rows):
            rows.append({"id":f"{name.lower()}_subclass","type":"subclass_choice","name":name+" Subclass","source":name,"level":level})
        entry = {"features":rows,"resources":resources(name,level,casting)}
        if casting:
            entry.update(spell_slots={str(i+1):v for i,v in enumerate(casting["slots"][level]) if v},cantrips_known=casting["cantrips"][level],prepared_spells=casting["prepared"][level])
            if name=="Wizard": entry.update(known_spells=6+2*(level-1),spellbook_spells_added=6 if level==1 else 2)
        progression[str(level)] = entry
    spellcasting = None
    if casting:
        spellcasting={"ability":abilities[casting["ability"]],"spell_list":name,"cantrips_known":casting["cantrips"][1],"prepared_spells":casting["prepared"][1]}
        if name=="Wizard": spellcasting["known_spells"]=6
    tool = c["tools"]["choice"]
    tool_labels={"artisan":"Any artisan's tools","instrument":"Any musical instrument","gaming":"Any gaming set"}
    classes.append({"name":name,"source":SOURCE,"hit_die":c["hitDie"],"primary_ability":c["primaryAbility"].replace(" or ",",").replace(" and ",",").split(","),
       "saving_throw_proficiencies":[abilities[x] for x in c["saves"]],"skill_choices":{"choose":c["skills"]["count"],"from":c["skills"]["options"]},
       "armor_proficiencies":[x.title() for x in c["armorProficiencies"]],"weapon_proficiencies":[x.title() for x in c["weaponProficiencies"]],
       "tool_proficiencies":c["tools"]["fixed"],"tool_choices":{"choose":tool["count"],"from":[tool_labels[x] for x in tool["categories"]]} if tool else None,
       "level_1_features":levels.get("1",[]),"level_features":levels,"feature_descriptions":descriptions,"progression":progression,"level_1_rules":progression["1"]["resources"],
       "class_options":options,"subclasses":[subclass],"spellcasting":spellcasting,"equipment_packages":packages(c),"starting_equipment":packages(c)[0]["items"]})
write(normalized / "classes.json", classes)

species, raw_species = [], []
for s in data["species"]:
    name=s["name"]; choices=s["choices"]; traits={clean(x["name"]):x["description"] for x in s["features"]}
    record={"name":name,"source":SOURCE,"size":" or ".join(s["sizeOptions"]) if s.get("sizeOptions") else s["size"],"speed":s["speed"],"traits":list(traits),"trait_descriptions":traits}
    raw_record={"name":name,"source":SOURCE,"darkvision":s["darkvision"],"resist":s["damageResistances"]}
    skill=choices.get("skill")
    if skill: record["skill_choices"]={"choose":skill.get("count",1),"from":list(data["skills"]) if skill["options"]=="any" else skill["options"]}
    if choices.get("options"):
        opts=choices["options"]
        if choices.get("spellAbility"):
            record["lineage_options"]=[]
            raw_record["_versions"]=[]
            for o in opts:
                cantrips=o.get("cantrips", [o["cantrip"]] if o.get("cantrip") else [])
                if name=="Tiefling": cantrips += ["Thaumaturgy"]
                spells={k:{"daily":{"1":[clean(v)]}} for k,v in o.get("spells",{}).items()}
                if name=="Gnome" and o["name"]=="Forest Gnome": spells={"1":{"daily":{"pb":["Speak with Animals"]}}}
                record["lineage_options"].append({"name":clean(o["name"]),"level_1_spells":cantrips,"spellcasting_abilities":["Intelligence","Wisdom","Charisma"]})
                variant={"name":clean(o["name"]),"additionalSpells":[{"name":clean(o["name"]),"ability":{"choose":["int","wis","cha"]},"known":{"_":cantrips},"innate":spells}]}
                if o.get("resistance"): variant["resist"]=[o["resistance"]]
                if o.get("darkvision"): variant["darkvision"]=o["darkvision"]
                raw_record["_versions"].append(variant)
        else:
            key={"Dragonborn":"draconic_ancestry","Goliath":"giant_ancestry"}.get(name,"lineage")
            record["choice_options"]={"name":choices["label"],"key":key,"options":[clean(o["name"]) for o in opts]}
    species.append(record);raw_species.append(raw_record)
write(normalized / "species.json", species)
write(raw / "races.json", {"race":raw_species})
backgrounds = []
by_feat = {f["id"]: f for f in data["feats"]}
for b in data["backgrounds"]:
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
    feat = {"id":f["id"].split(":")[-1],"name":name,"category":f["category"].lower().replace(" ","_"),"source":SOURCE,"description":f["description"],"repeatable":f["repeatable"]}
    pre=f["prerequisites"]
    feat["prerequisites"]={"minimum_level":pre.get("level"),"any":[{"minimum_level":pre.get("level") or 0,
        "spellcasting":bool(pre.get("spellcasting")), "features":["Fighting Style"] if pre.get("fightingStyle") else []}]}
    if pre.get("anyOf"):
        feat["prerequisites"]["any"]=[{"minimum_level":next((x["minimum"] for x in group["allOf"] if x["kind"]=="level"),0),
          "ability_scores":[{abilities[x["abilityId"]]:x["minimum"]} for x in group["allOf"] if x["kind"]=="ability"],
          "spellcasting":any(x["kind"]=="feature" and x["name"]=="spellcasting" for x in group["allOf"])} for group in pre["anyOf"]]
    increase=f["abilityIncrease"]
    if increase and increase["mode"]=="choice": feat["ability_increase"]={"mode":"choose","choose":1,"from":[abilities[x] for x in increase["options"]],"amount":1,"maximum":increase["maximum"]}
    if name.startswith("Magic Initiate ("): feat["magic_initiate_class"]=name.split("(")[1][:-1]
    feats.append(feat)
write(normalized / "feats.json", feats)
write(raw / "feats.json", {"feat": []})
write(normalized / "rules.json", {"skills": {k: abilities[v] for k, v in data["skills"].items()}, "origin_feats": [f["name"] for f in feats if f["category"]=="origin"]})
properties = {"Two-Handed": "2H", "Ammunition": "A", "Finesse": "F", "Heavy": "H", "Light": "L", "Loading": "LD", "Reach": "R", "Thrown": "T", "Versatile": "V"}
items, weapons = [], []
tool_codes = {name: code for group, code in [("artisan", "AT"), ("instrument", "INS"), ("gaming", "GS")] for name in data["toolCategories"][group]}
for item in data["items"]:
    if item["magic"]:
        kind = {"Potion":"P","Scroll":"SC"}.get(item["filterType"], "G")
        magic = {"name":clean(item["name"]),"source":SOURCE,"type":kind,"entries":[item.get("description") or ""]}
        if item.get("weight") is not None: magic["weight"] = item["weight"]
        if item.get("attunement") and "Requires Attunement" in item["attunement"]: magic["reqAttune"] = True
        if item.get("consumable"): magic["miscTags"] = ["CNS"]
        items.append(magic)
        continue
    name = clean(item["name"])
    record = {"name": name, "source": SOURCE, "type": tool_codes.get(name, "G"), "entries": [item["description"] or ""]}
    if item["weight"] is not None:
        record["weight"] = item["weight"]
    if item["filterType"] == "Weapon" and item["weaponCategory"] in ("simple", "martial") and item["damage"]:
        record.update(type="R" if item["attackType"] == "ranged" else "M", weapon=True, weaponCategory=item["weaponCategory"],
                      dmg1=item["damage"], dmgType={"Piercing":"P","Slashing":"S","Bludgeoning":"B"}.get(item["damageType"], item["damageType"]),
                      property=[properties[p] for p in item["properties"] if p in properties], mastery=[item["mastery"]] if item["mastery"] else [])
        if item["versatile"]: record["dmg2"] = item["versatile"]
        weapons.append({"name": name, "category": item["weaponCategory"].title(), "damage": item["damage"], "damage_type": item["damageType"], "mastery": item["mastery"] or ""})
    if name in ("Thieves' Tools","Herbalism Kit","Disguise Kit","Forgery Kit","Navigator's Tools","Poisoner's Kit"): record["type"] = "T"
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
schools={"Abjuration":"A","Conjuration":"C","Divination":"D","Enchantment":"E","Evocation":"V","Illusion":"I","Necromancy":"N","Transmutation":"T"}
spells, raw_spells = [], []
import re
for s in data["spells"]:
    name=clean(s["name"])
    components=[c for c in "VSM" if c in (s["components"] or "")]
    spell={"name":name,"source":SOURCE,"level":s["level"],"school":s["school"],"school_code":schools.get(s["school"],""),"classes":s["classes"],
           "description":s["description"],"casting_time":s["castingTime"],"range":s["range"],"components":components,"components_known":True,"duration":("Concentration, " if s["concentration"] and "concentration" not in s["duration"].lower() else "") + s["duration"],"ritual":s["ritual"],"material_description":s["material"] or ""}
    text=s["description"] or ""
    if s["requiresAttackRoll"]:
        if "ranged spell attack" in text.lower(): spell["spell_attack_kind"]="ranged"
        elif "melee spell attack" in text.lower(): spell["spell_attack_kind"]="melee"
    spells.append(spell)
    damage=list({m.lower() for m in re.findall(r"\b(Acid|Bludgeoning|Cold|Fire|Force|Lightning|Necrotic|Piercing|Poison|Psychic|Radiant|Slashing|Thunder) damage",text,re.I)})
    raw_spells.append({"name":name,"source":SOURCE,"level":s["level"],"meta":{"ritual":s["ritual"]},"damageInflict":sorted(damage)})
write(normalized / "spells.json", spells)
write(raw / "spells/spells-xphb.json", {"spell":raw_spells})
write(normalized / "beasts.json", [{"name":b["name"],"creature_type":b["creatureType"],"challenge_rating":b["cr"],"speeds":{"fly":b["speeds"].get("fly",0)}} for b in data["beasts"] if b["wildShapeEligible"] and b["cr"] is not None])
(root / "ATTRIBUTION.txt").write_text(data["source"]["attribution"] + "\n\nSource transformation: Fatecasters SRD 5.2.1 data v1-r2 (https://fatecasters.com/downloads/), CC BY 4.0. Adapted to Herohold's schema; adapted class progression tables and catalog fields.\n")
