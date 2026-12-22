"""Extract original SRD mundane equipment, armor and weapon tables."""
from fractions import Fraction
import re

PROPERTY_CODES = {"Ammunition": "A", "Finesse": "F", "Heavy": "H", "Light": "L", "Loading": "LD",
                  "Reach": "R", "Special": "S", "Thrown": "T", "Two-handed": "2H", "Versatile": "V"}
CURRENCY = {"cp": 1, "sp": 10, "gp": 100, "pp": 1000}


def table(text, heading, columns, end):
    return text.split(f"\n{heading}\n{columns}\n", 1)[1].split(f"\n{end}\n", 1)[0]


def price(text):
    amount, currency = text.split()
    return int(amount.replace(",", "")) * CURRENCY[currency]


def weight(text):
    if text == "—":
        return 0
    amount = text.split(" lb.")[0]
    if amount.endswith("½"):
        return float(Fraction(amount[:-1] or "0") + Fraction(1, 2))
    return float(Fraction(amount))


def name_of(text):
    if text.startswith("Crossbow, "):
        text = text.split(", ")[1] + " crossbow"
    return text.title().replace("'S", "'s").replace(" Of ", " of ").replace(" And ", " and ").replace(" Or ", " or ")


def equipment(text, source):
    weapons = []
    items = []
    category = None
    for line in table(text, "Weapons", "Name  Cost  Damage  Weight  Properties", "Adventuring Gear").splitlines():
        if line.endswith(" Weapons"):
            category, distance, _ = line.split()
            continue
        fields = re.split(r" {2,}", line)
        if len(fields) != 5 or category is None:
            raise ValueError(f"Invalid weapon row: {line}")
        label, cost, damage, pounds, properties = fields
        name = name_of(label)
        dice, _, damage_type = damage.partition(" ")
        codes = []
        for prop in re.split(r", (?![^()]*\))", properties):
            if prop != "—":
                codes.append(PROPERTY_CODES[prop.split(" (")[0].capitalize()])
        record = {"name": name, "source": source, "type": "M" if distance == "Melee" else "R", "weapon": True,
                  "weaponCategory": category.lower(), "weight": weight(pounds), "value": price(cost),
                  "property": codes, "entries": [properties]}
        if damage_type:
            record.update(dmg1=dice, dmgType=damage_type[0].upper())
        versatile = re.search(r"versatile \(([^)]+)\)", properties, re.IGNORECASE)
        if versatile:
            record["dmg2"] = versatile[1]
        reach = re.search(r"range (\d+/\d+)", properties)
        if reach:
            record["range"] = reach[1]
        items.append(record)
        weapons.append({"name": name, "category": category, "damage": dice if damage_type else "", "damage_type": damage_type.title(), "mastery": ""})
    if len(weapons) != 37:
        raise ValueError(f"Expected 37 original weapons, got {len(weapons)}")

    armor_type = None
    armor_types = {"Light Armor": "LA", "Medium Armor": "MA", "Heavy Armor": "HA", "Shield": "S"}
    armor_table = table(text, "Armor", "Armor  Cost  Armor Class (AC)  Strength  Stealth  Weight", "Getting Into and Out of Armor")
    for line in armor_table.splitlines():
        if line in armor_types:
            armor_type = armor_types[line]
            continue
        fields = re.split(r" {2,}", line)
        # The PDF has a single space between the shield's AC and strength columns.
        if line.startswith("Shield  "):
            fields = ["Shield", "10 gp", "+2", "—", "—", "6 lb."]
        if len(fields) != 6 or armor_type is None:
            raise ValueError(f"Invalid armor row: {line}")
        label, cost, ac, strength, stealth, pounds = fields
        record = {"name": name_of(label), "source": source, "type": armor_type, "value": price(cost), "weight": weight(pounds),
                  "ac": int(ac.split()[0]), "stealth": stealth == "Disadvantage", "entries": [f"Armor Class: {ac}."]}
        if strength.startswith("Str "):
            record["strength"] = strength.split()[1]
        items.append(record)

    groups = {"Ammunition": "A", "Arcane focus": "SCF", "Druidic focus": "SCF", "Holy symbol": "SCF",
              "Artisan's tools": "AT", "Gaming set": "GS", "Musical instrument": "INS"}
    group_members = {"Ammunition": 4, "Arcane focus": 5, "Druidic focus": 4, "Holy symbol": 3,
                     "Artisan's tools": 17, "Gaming set": 2, "Musical instrument": 10}
    for heading, end in (("Adventuring Gear", "Container Capacity"), ("Tools", "Artisan's Tools. These special tools include the")):
        gear_table = table(text, heading, "Item  Cost  Weight", end)
        group = None
        remaining = 0
        for line in gear_table.splitlines():
            if line in groups:
                group = groups[line]
                remaining = group_members[line]
                continue
            fields = re.split(r" {2,}", line)
            if len(fields) == 1 or line.startswith("Vehicles (land or water)"):
                continue
            if len(fields) != 3:
                raise ValueError(f"Invalid gear row: {line}")
            label, cost, pounds = fields
            item_type = group if remaining else "T" if heading == "Tools" else "G"
            remaining = max(0, remaining - 1)
            item = {"name": name_of(label), "source": source, "type": item_type, "value": price(cost), "weight": weight(pounds)}
            if label == "Potion of healing":
                item.update(type="P", entries=["You regain 2d4 + 2 hit points when you drink this potion."])
            items.append(item)

    names = sorted({item["name"] for item in items})
    return {"weapons": weapons, "equipment": names, "items-base": {"baseitem": items}}
