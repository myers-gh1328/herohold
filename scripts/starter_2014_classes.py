"""Class table extraction for the original SRD 5.1 PDF."""
import re

# Table column definitions follow the published class tables. Prefix columns
# precede feature names and suffix columns follow them, even across line wraps.
TABLES = {
    "Barbarian": ("Rage", [], ["rages", "rage_damage"], "Primal Path"),
    "Bard": ("Spellcasting", [], ["cantrips", "known", *range(1, 10)], "Bard College"),
    "Cleric": ("Spellcasting", [], ["cantrips", *range(1, 10)], "Divine Domain"),
    "Druid": ("Druidic", [], ["cantrips", *range(1, 10)], "Druid Circle"),
    "Fighter": ("Fighting Style", [], [], "Martial Archetype"),
    "Monk": ("Unarmored Defense", ["martial_arts_die", "ki_points", "unarmored_movement"], [], "Monastic Tradition"),
    "Paladin": ("Divine Sense", [], list(range(1, 6)), "Sacred Oath"),
    "Ranger": ("Favored Enemy", [], ["known", *range(1, 6)], "Ranger Archetype"),
    "Rogue": ("Expertise", ["sneak_attack"], [], "Roguish Archetype"),
    "Sorcerer": ("Spellcasting", ["sorcery_points"], ["cantrips", "known", *range(1, 10)], "Sorcerous Origin"),
    "Warlock": ("Otherworldly Patron", [], ["cantrips", "known", "spell_slot_count", "pact_slot_level", "eldritch_invocations"], "Otherworldly Patron"),
    "Wizard": ("Spellcasting", [], ["cantrips", *range(1, 10)], "Arcane Tradition"),
}
CASTING = {"Bard": "Charisma", "Cleric": "Wisdom", "Druid": "Wisdom", "Paladin": "Charisma",
           "Ranger": "Wisdom", "Sorcerer": "Charisma", "Warlock": "Charisma", "Wizard": "Intelligence"}
SUBCLASSES = {
    "Barbarian": ("Path of the Berserker", {3: ["Frenzy"], 6: ["Mindless Rage"], 10: ["Intimidating Presence"], 14: ["Retaliation"]}),
    "Bard": ("College of Lore", {3: ["Bonus Proficiencies", "Cutting Words"], 6: ["Additional Magical Secrets"], 14: ["Peerless Skill"]}),
    "Cleric": ("Life Domain", {1: ["Bonus Proficiency", "Disciple of Life"], 2: ["Channel Divinity: Preserve Life"], 6: ["Blessed Healer"], 8: ["Divine Strike"], 17: ["Supreme Healing"]}),
    "Druid": ("Circle of the Land", {2: ["Bonus Cantrip", "Natural Recovery"], 3: ["Circle Spells"], 6: ["Land's Stride"], 10: ["Nature's Ward"], 14: ["Nature's Sanctuary"]}),
    "Fighter": ("Champion", {3: ["Improved Critical"], 7: ["Remarkable Athlete"], 10: ["Additional Fighting Style"], 15: ["Superior Critical"], 18: ["Survivor"]}),
    "Monk": ("Way of the Open Hand", {3: ["Open Hand Technique"], 6: ["Wholeness of Body"], 11: ["Tranquility"], 17: ["Quivering Palm"]}),
    "Paladin": ("Oath of Devotion", {3: ["Oath Spells", "Channel Divinity"], 7: ["Aura of Devotion"], 15: ["Purity of Spirit"], 20: ["Holy Nimbus"]}),
    "Ranger": ("Hunter", {3: ["Hunter's Prey"], 7: ["Defensive Tactics"], 11: ["Multiattack"], 15: ["Superior Hunter's Defense"]}),
    "Rogue": ("Thief", {3: ["Fast Hands", "Second-Story Work"], 9: ["Supreme Sneak"], 13: ["Use Magic Device"], 17: ["Thief's Reflexes"]}),
    "Sorcerer": ("Draconic Bloodline", {1: ["Dragon Ancestor", "Draconic Resilience"], 6: ["Elemental Affinity"], 14: ["Dragon Wings"], 18: ["Draconic Presence"]}),
    "Warlock": ("The Fiend", {1: ["Expanded Spell List", "Dark One's Blessing"], 6: ["Dark One's Own Luck"], 10: ["Fiendish Resilience"], 14: ["Hurl Through Hell"]}),
    "Wizard": ("School of Evocation", {2: ["Evocation Savant", "Sculpt Spells"], 6: ["Potent Cantrip"], 10: ["Empowered Evocation"], 14: ["Overchannel"]}),
}


def value(token):
    if token in ("—", "̶"):
        return 0
    if token == "Unlimited":
        return token
    if re.fullmatch(r"\d+d\d+", token):
        return token
    return int(re.sub(r"(?:st|nd|rd|th)$", "", token))


def progression(name, text):
    first_heading, prefix, suffix, subclass_choice = TABLES[name]
    table = text.split(f"\nThe {name}\n", 1)[1]
    table_start = re.search(r"^1st +\+2 +", table, re.MULTILINE).start()
    table_end = re.search(r"^20th +\+6 +", table, re.MULTILINE).start()
    table = table[table_start:table_end] + table[table_end:].split(f"\n{first_heading}\n", 1)[0]
    rows = list(re.finditer(r"^(\d+)(?:st|nd|rd|th) +\+(\d) +", table, re.MULTILINE))
    if [int(row[1]) for row in rows] != list(range(1, 21)):
        raise ValueError(f"Invalid levels in {name} table")
    result = {}
    for index, row in enumerate(rows):
        level = index + 1
        if int(row[2]) != 2 + index // 4:
            raise ValueError(f"Invalid proficiency: {name} {level}")
        end = rows[index + 1].start() if level < 20 else len(table)
        content = " ".join(table[row.end():end].split()).replace("ʼ", "'").replace(" ft.", "")
        # The PDF places the last word of Relentless Rage after its numeric columns.
        if name == "Barbarian" and level == 11:
            content = content.replace("Relentless 4 +3 Rage", "Relentless Rage 4 +3")
        tokens = content.split()
        prefix_values = tokens[:len(prefix)]
        suffix_values = tokens[-len(suffix):] if suffix else []
        fields = {key: value(token) for key, token in zip(prefix + suffix, prefix_values + suffix_values)}
        feature_text = " ".join(tokens[len(prefix):len(tokens)-len(suffix)])
        names = [] if feature_text in ("—", "̶") else feature_text.split(", ")
        records = []
        for feature in names:
            kind = "subclass_choice" if feature == subclass_choice else "asi_or_feat" if feature == "Ability Score Improvement" else "automatic_feature"
            records.append({"id": f"{name.lower()}_{level}_{re.sub(r'[^a-z0-9]+', '_', feature.lower()).strip('_')}",
                            "name": feature, "type": kind, "source": name, "level": level})
        slot_counts = {str(key): amount for key, amount in fields.items() if isinstance(key, int) and amount}
        if name == "Warlock":
            slot_counts[str(fields["pact_slot_level"])] = fields["spell_slot_count"]
        resources = {key: amount for key, amount in fields.items() if isinstance(key, str) and key not in ("cantrips", "known")}
        if name == "Fighter":
            resources.update(second_wind=1, action_surge=0 if level < 2 else 1 if level < 17 else 2,
                             indomitable=0 if level < 9 else 1 if level < 13 else 2 if level < 17 else 3)
        if name == "Paladin":
            resources["lay_on_hands_pool"] = 5 * level
        if name == "Cleric":
            resources["channel_divinity"] = 0 if level < 2 else 1 if level < 6 else 2 if level < 18 else 3
        entry = {"features": records, "resources": resources, "spell_slots": slot_counts}
        if "cantrips" in fields:
            entry["cantrips_known"] = fields["cantrips"]
        if "known" in fields:
            entry["known_spells"] = fields["known"]
        if name == "Wizard":
            entry.update(known_spells=6 + 2 * index, spellbook_spells_added=6 if level == 1 else 2)
        result[str(level)] = entry
    return result


SKILLS = ["Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception", "History", "Insight",
          "Intimidation", "Investigation", "Medicine", "Nature", "Perception", "Performance", "Persuasion",
          "Religion", "Sleight of Hand", "Stealth", "Survival"]
ARMOR = {"All armor, shields": ["Light Armor", "Medium Armor", "Heavy Armor", "Shields"],
         "Light armor": ["Light Armor"], "Light armor, medium armor, shields": ["Light Armor", "Medium Armor", "Shields"],
         "None": []}
WEAPONS = {"simple weapons": "Simple Weapons", "martial weapons": "Martial Weapons", "hand crossbows": "Hand Crossbow",
           "longswords": "Longsword", "rapiers": "Rapier", "shortswords": "Shortsword", "clubs": "Club", "daggers": "Dagger",
           "darts": "Dart", "javelins": "Javelin", "maces": "Mace", "quarterstaffs": "Quarterstaff", "scimitars": "Scimitar",
           "sickles": "Sickle", "slings": "Sling", "spears": "Spear", "light crossbows": "Light Crossbow"}
PRIMARY = {"Barbarian": ["Strength"], "Bard": ["Charisma"], "Cleric": ["Wisdom"], "Druid": ["Wisdom"],
           "Fighter": ["Strength", "Dexterity"], "Monk": ["Dexterity", "Wisdom"], "Paladin": ["Strength", "Charisma"],
           "Ranger": ["Dexterity", "Wisdom"], "Rogue": ["Dexterity"], "Sorcerer": ["Charisma"], "Warlock": ["Charisma"], "Wizard": ["Intelligence"]}


def skill_choices(text):
    if text == "Choose any three":
        return {"choose": 3, "from": SKILLS}
    match = re.fullmatch(r"Choose (two|three|four)(?: skills)? from (.*)", text)
    count = {"two": 2, "three": 3, "four": 4}[match[1]]
    choices = match[2].replace(", and ", ", ").split(", ")
    if any(choice not in SKILLS for choice in choices):
        raise ValueError(f"Invalid skill list: {text}")
    return {"choose": count, "from": choices}


def feature_descriptions(section, feature_levels):
    names = {name for names in feature_levels.values() for name in names}
    headings = {re.sub(r" \(.*\)$", "", name) for name in names}
    pattern = r"^(?:" + "|".join(re.escape(name) for name in sorted(headings)) + r")$"
    matches = list(re.finditer(pattern, section, re.MULTILINE))
    descriptions = {}
    for index, match in enumerate(matches):
        end = matches[index + 1].start() if index + 1 < len(matches) else len(section)
        for name in sorted(names):
            if re.sub(r" \(.*\)$", "", name) == match[0]:
                descriptions[name] = " ".join(section[match.end():end].split())
    return descriptions


def classes(text, source):
    records = []
    names = list(TABLES)
    for index, name in enumerate(names):
        start = text.index(f"\n{name}\n")
        end = text.index(f"\n{names[index + 1]}\n", start) if index + 1 < len(names) else text.index("\nBeyond 1st Level\n", start) if "\nBeyond 1st Level\n" in text[start:] else text.index("\nSpell Lists\n", start)
        section = text[start:end]
        intro = section.split(f"\nThe {name}\n", 1)[0]
        hit_die = int(re.search(r"Hit Dice: 1d(\d+)", intro)[1])
        proficiencies = " ".join(intro.split("\nProficiencies\n", 1)[1].split("\nEquipment\n", 1)[0].split())
        proficiencies = re.fullmatch(r"Armor: (.*?) Weapons: (.*?) Tools: (.*?) Saving Throws: (.*?) Skills: (.*)", proficiencies).groups()
        progression_table = progression(name, section)
        feature_levels = {level: [feature["name"] for feature in entry["features"]] for level, entry in progression_table.items()}
        subclass, subclass_levels = SUBCLASSES[name]
        subclass_section = section.split(f"\n{subclass}\n", 1)[1]
        headings = [feature for entries in subclass_levels.values() for feature in entries]
        descriptions = {}
        for i, feature in enumerate(headings):
            marker = f"\n{feature}\n"
            if marker not in "\n" + subclass_section:
                raise ValueError(f"Missing subclass feature: {name}: {feature}")
            tail = ("\n" + subclass_section).split(marker, 1)[1]
            if i + 1 < len(headings):
                tail = tail.split(f"\n{headings[i+1]}\n", 1)[0]
            else:
                # Keep the final description bounded by known supplemental section headings.
                tail = re.split(r"\n(?:Sacred Plants and Wood|Breaking Your Oath|Your Pact Boon|Your Spellbook|Multiclassing)\n", tail, 1)[0]
            descriptions[feature] = " ".join(tail.split())
        records.append({"name": name, "source": source, "hit_die": hit_die,
                        "saving_throw_proficiencies": proficiencies[3].split(", "),
                        "primary_ability": PRIMARY[name], "skill_choices": skill_choices(proficiencies[4]),
                        "armor_proficiencies": ARMOR[proficiencies[0].split(" (")[0]],
                        "weapon_proficiencies": [WEAPONS[weapon.lower()] for weapon in proficiencies[1].split(", ")],
                        "tool_proficiencies": [proficiencies[2]] if name in ("Druid", "Rogue") else [],
                        "tool_choices": {"choose": 3, "from": ["Any musical instrument"]} if name == "Bard" else
                                        {"choose": 1, "from": ["Any artisan's tools", "Any musical instrument"]} if name == "Monk" else None,
                        "feature_descriptions": feature_descriptions(section.split(f"\n{subclass}\n", 1)[0].split(f"\nThe {name}\n", 1)[1], feature_levels),
                        "original_proficiency_text": dict(zip(("armor", "weapons", "tools", "saving_throws", "skills"), proficiencies)),
                        "original_starting_equipment": " ".join(intro.split("\nEquipment\n", 1)[1].split()),
                        "level_1_features": feature_levels["1"], "level_features": feature_levels, "progression": progression_table,
                        "spellcasting": {"ability": CASTING[name], "spell_list": name, **({"prepared_class_level_divisor": 2 if name == "Paladin" else 1} if name in ("Cleric", "Druid", "Paladin", "Wizard") else {})} if name in CASTING else None,
                        "subclasses": [{"name": subclass, "source": source, "level_features": subclass_levels,
                                         "feature_descriptions": descriptions}]})
    return records
