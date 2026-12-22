"""Original SRD races, their subraces, the Acolyte background and Grappler feat."""
import re

ABILITIES = ("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma")
# The original SRD includes one subrace each for dwarf, elf, halfling and gnome.
RACES = {
    "Dwarf": ("Medium", 25, {"Constitution": 2}, ["Common", "Dwarvish"],
              ["Darkvision", "Dwarven Resilience", "Dwarven Combat Training", "Tool Proficiency", "Stonecunning"],
              ("Hill Dwarf", {"Wisdom": 1}, ["Dwarven Toughness"])),
    "Elf": ("Medium", 30, {"Dexterity": 2}, ["Common", "Elvish"], ["Darkvision", "Keen Senses", "Fey Ancestry", "Trance"],
            ("High Elf", {"Intelligence": 1}, ["Elf Weapon Training", "Cantrip", "Extra Language"])),
    "Halfling": ("Small", 25, {"Dexterity": 2}, ["Common", "Halfling"], ["Lucky", "Brave", "Halfling Nimbleness"],
                 ("Lightfoot", {"Charisma": 1}, ["Naturally Stealthy"])),
    "Human": ("Medium", 30, dict.fromkeys(ABILITIES, 1), ["Common"], [], None),
    "Dragonborn": ("Medium", 30, {"Strength": 2, "Charisma": 1}, ["Common", "Draconic"],
                   ["Draconic Ancestry", "Breath Weapon", "Damage Resistance"], None),
    "Gnome": ("Small", 25, {"Intelligence": 2}, ["Common", "Gnomish"], ["Darkvision", "Gnome Cunning"],
              ("Rock Gnome", {"Constitution": 1}, ["Artificer's Lore", "Tinker"])),
    "Half-Elf": ("Medium", 30, {"Charisma": 2}, ["Common", "Elvish"], ["Darkvision", "Fey Ancestry", "Skill Versatility"], None),
    "Half-Orc": ("Medium", 30, {"Strength": 2, "Constitution": 1}, ["Common", "Orc"], ["Darkvision", "Menacing", "Relentless Endurance", "Savage Attacks"], None),
    "Tiefling": ("Medium", 30, {"Intelligence": 1, "Charisma": 2}, ["Common", "Infernal"], ["Darkvision", "Hellish Resistance", "Infernal Legacy"], None),
}


def trait_descriptions(section, traits):
    text = " ".join(section.split())
    descriptions = {}
    for index, name in enumerate(traits):
        if name + ". " not in text:
            raise ValueError(f"Missing race trait: {name}")
        tail = text.split(name + ". ", 1)[1]
        next_names = traits[index+1:] + ["Languages"]
        for next_name in next_names:
            tail = tail.split(next_name + ". ", 1)[0]
        descriptions[name] = tail.strip()
    return descriptions


def species(text, source):
    names = list(RACES)
    records = []
    for index, name in enumerate(names):
        size, speed, bonuses, languages, traits, subrace = RACES[name]
        next_heading = names[index+1] if index+1 < len(names) else "Barbarian"
        section = text.split(f"\n{name}\n", 1)[1].split(f"\n{next_heading}\n", 1)[0]
        base = section.split(f"\n{subrace[0]}\n", 1)[0] if subrace else section
        record = {"name": name, "source": source, "size": size, "speed": speed, "languages": languages,
                  "ability_bonuses": bonuses, "traits": traits, "trait_descriptions": trait_descriptions(base, traits),
                  "original_traits_text": " ".join(section.split())}
        if subrace:
            subname, subbonuses, subtraits = subrace
            subtext = section.split(f"\n{subname}\n", 1)[1]
            record["subraces"] = [{"name": subname, "ability_bonuses": subbonuses, "traits": subtraits,
                                    "trait_descriptions": trait_descriptions(subtext, subtraits)}]
        if name == "Half-Elf":
            record["ability_bonus_choices"] = {"choose": 2, "bonus": 1, "from": [ability for ability in ABILITIES if ability != "Charisma"]}
            record["skill_choices"] = {"choose": 2, "from": ["Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception", "History", "Insight", "Intimidation", "Investigation", "Medicine", "Nature", "Perception", "Performance", "Persuasion", "Religion", "Sleight of Hand", "Stealth", "Survival"]}
        if name == "Elf":
            record["skill_proficiencies"] = ["Perception"]
        if name == "Half-Orc":
            record["skill_proficiencies"] = ["Intimidation"]
        if name in ("Human", "Half-Elf"):
            record["language_choices"] = 1
        if name == "Dragonborn":
            record["choice_options"] = {"name": "Draconic Ancestry", "key": "draconic_ancestry", "options": ["Black", "Blue", "Brass", "Bronze", "Copper", "Gold", "Green", "Red", "Silver", "White"]}
        records.append(record)
    return records


def backgrounds(text, source):
    section = text.split("\nAcolyte\n", 1)[1].split("\nSuggested Characteristics\n", 1)[0]
    feature = "Shelter of the Faithful"
    description, feature_text = section.split(f"\nFeature: {feature}\n", 1)
    return [{"name": "Acolyte", "source": source, "description": " ".join(description.split()),
             "skill_proficiencies": ["Insight", "Religion"], "language_choices": 2, "feature": feature,
             "feature_descriptions": {feature: " ".join(feature_text.split())},
             "equipment": ["Holy Symbol", "Prayer Book", "Incense (5)", "Vestments", "Common Clothes", "Pouch", "15 GP"],
             "equipment_packages": [{"name": "Prayer Book", "items": ["Holy Symbol", "Prayer Book", "Incense (5)", "Vestments", "Common Clothes", "Pouch", "15 GP"]},
                                    {"name": "Prayer Wheel", "items": ["Holy Symbol", "Prayer Wheel", "Incense (5)", "Vestments", "Common Clothes", "Pouch", "15 GP"]}]}]


def feats(text, source):
    section = text.split("\nGrappler\n", 1)[1].split("\nUsing Ability\n", 1)[0]
    return [{"name": "Grappler", "id": "grappler", "source": source, "category": "general", "repeatable": False,
             "description": " ".join(section.split()), "prerequisites": {"any": [{"ability_scores": [{"Strength": 13}]}]}}]
