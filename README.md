# Herohold

A local D&D 2024 character sheet and play companion, built with .NET 11 and Blazor Server.

## Run

```sh
./dotnet/run.sh
```

Then open `http://127.0.0.1:8510`. Characters are stored in a SQLite database,
`.tmp/herohold-dotnet-data/herohold.db`, unless `Herohold:DatabasePath` (or `Herohold:DataDirectory`) is set.

Only player-owned facts are stored: build choices, HP, inventory, journal, spent resources, combat
and undo state. Everything the rules can work out (scores, proficiencies, AC, attacks, spells, slots,
descriptions) is recalculated when a character is loaded. The schema is managed by EF Core migrations
in `dotnet/Herohold.Storage/Migrations` and applied automatically on start.

Items are one shared catalog (`items`). Official items are copied in on start from the 2024 books in
`data/raw/5etools/items*.json` and cannot be edited; homebrew items belong to their owner and are shared
by all of that owner's characters. A character's `character_items` rows keep only which item and its own
state (quantity, equipped, attuned, carried, charges left, the spell on a scroll). An item typed or
imported by name becomes the official item it names, unless it has bonuses or effects of its own.

Ammunition is not counted unless a character turns on **Count ammunition** in Inventory. Then each
attack with a bow, crossbow, sling or other Ammunition weapon spends one matching item (Arrow, Bolt,
Sling Bullet), the attack is blocked when none are carried, and **Recover** returns half of what was
fired, rounded down.

A healing potion heals when used. With **Roll digitally** chosen at the top of the app, Herohold rolls
its dice (2d4 + 2 for a Potion of Healing) and shows them; with physical dice you enter the total,
which must be one the dice can give. Homebrew items can heal too: give them dice under
*Weight, healing, throwing & charges*.

Acid, Alchemist's Fire, Holy Water, Net and Oil are thrown in place of an attack. They sit with the
attacks and show the save DC (8 + Dexterity modifier + Proficiency Bonus), range and damage; in combat
a throw uses one attack of the Attack action. Throwing spends one, and the damage follows the dice
choice.

A Spell Scroll is read from Inventory. Its spell must be on one of the character's class spell lists,
or the scroll is unintelligible. A spell above the highest slot level the character has needs a
spellcasting ability check (DC 10 + spell level, rolled or entered per the dice choice); on a failure
the scroll is lost. The scroll's own save DC and attack bonus are shown, a Concentration spell starts
Concentration, and in combat the scroll takes the spell's casting time.

Saves from before the database (one JSON file per character) are imported once with:

```sh
dotnet run --project dotnet/Herohold.Web -- import-json <old saves folder> <database file>
```

A character is imported only if the rules rebuild it exactly as it was saved; otherwise the
differences are listed and it is left out. `--accept-recalculated` imports it with the recalculated
values.

## Character import edition

New JSON and embedded PDF exports carry a `rules_edition` field. The import screen
selects the original 2014 or revised 2024 rules catalog for review and adoption.
Untagged legacy JSON defaults to 2024 unless the player selects 2014. Editable
PDFs without embedded edition evidence require an explicit choice. Conflicting edition
evidence is rejected. Characters of either edition can coexist in one library.

The 2014 import preview includes all twelve SRD 5.1 classes and their SRD subclasses,
nine races, four subraces, Acolyte, Grappler, 319 spells and 184 mundane equipment
entries. It supports JSON and compatible editable PDFs, including embedded Herohold
state. Basic class progression, racial ability increases, spell quotas, equipment,
resource recovery and edition-specific persistence are implemented. Some advanced
class choices, spell effects, material components and combat effects require manual
tracking. Original magic item variants and full automation are still in development.
Regenerate the catalog with `python3 scripts/build-starter-2014.py /path/to/SRD_CC_v5.1.pdf`
using the official Creative Commons PDF and `pdftotext`.

## Rules data

Herohold includes the SRD 5.2.1 catalog with all twelve classes and their SRD subclasses, nine species, four backgrounds, 19 feats, 339 spells and 648 equipment names. Some effects and advanced choices are table-managed. The catalog includes the gold starting-equipment option for each class and background. A full user-provided rules bundle can add other 2024 content.

Full user-provided rules catalogs and the official character sheet stay local and git-ignored:

| Path | Contents |
| --- | --- |
| `data/raw/5etools/` | Source catalogs (classes, races, spells, items, feats) |
| `data/imported/5etools/` | Normalized catalogs the app loads |
| `data/parity/` | Golden rules snapshots used by `Herohold.Parity.Tests` |
| `templates/pdf/5E_CharacterSheet_Fillable.pdf` | Fillable sheet used for PDF export |

A fresh clone uses the included starter catalog. Editable PDF import works without the optional export template. PDF export requires the optional sheet. The solution builds; tests that need these files are tagged `[TestCategory("RulesData")]`.

### Bring your own rules bundle

The current importer accepts a directory containing the normalized and raw JSON
catalogs in the layout above. It validates the same parsers used by the running
app. It does not convert arbitrary raw catalogs or PDFs.

With the .NET 11 SDK installed, run:

```sh
dotnet run --project dotnet/Herohold.Web -- validate-rules /path/to/content
dotnet run --project dotnet/Herohold.Web -- import-rules /path/to/content .
```

Import creates the destination's data directory only after validation succeeds.
If the destination already has data, use a separate empty directory and
configure `Herohold:RepositoryRoot` to point there. Supply content you have
permission to use.

### Local Docker Compose

Install Docker with Compose and run:

```sh
docker compose up --build -d
```

Open http://127.0.0.1:8510. The named volume retains characters across container
restarts. The application listens on a dedicated container network; if its
subnet overlaps an existing network, change the network, static IP and listener
together. The published port is local to the machine.

To use a full rules bundle, mount your imported data directory over /content/data in a Compose override. PDF export requires a user-supplied fillable sheet. See the Container section for its optional runtime mount.

## Test

```sh
dotnet build dotnet/Herohold.slnx
pwsh dotnet/Herohold.Browser.Tests/bin/Debug/net11.0/playwright.ps1 install chromium   # once per machine
dotnet test dotnet/Herohold.slnx
```

Browser tests (`Herohold.Browser.Tests`, Playwright for .NET) start the real app on a free loopback
port with an empty workspace per test and build their fictional characters through the native
workflow.

CI has no rules data, so it runs only the tests that do not need it:

```sh
dotnet test dotnet/Herohold.slnx --filter "TestCategory!=RulesData"
```

Run the full suite locally before merging. A new test that reads the rules data needs the
`RulesData` category, or CI fails on it.

## Layout

| Project | Purpose |
| --- | --- |
| `Herohold.Core` | Character model, calculations, play and combat rules, the stored character record |
| `Herohold.Storage` | SQLite tables, EF Core migrations and the character record store |
| `Herohold.Rules` | Class, species, feat, spell and equipment rules over the catalogs |
| `Herohold.Documents`, `Herohold.PdfWorker` | PDF import/export in an isolated worker process |
| `Herohold.Web` | Blazor UI, workspace session and service registration |
| `Herohold.Parity` | Runs the rules over `dotnet/fixtures` for the golden tests |
| `*.Tests` | MSTest suites (unit, rules, component, HTTP, documents, integration, parity, browser) |

Rules contracts live beside the code (`dotnet/Herohold.Rules/*CONTRACT.md`, `dotnet/Herohold.Core/*.md`).

## Custom option packs

Open **Character library → Custom options**, choose a JSON file, review its contents, and select
**Import pack**. The pack adds spells to the listed class spell lists and general feats to the
level-up picker. Spell descriptions and feat text are references for the table. Herohold
handles spell preparation and casting resources, plus the optional feat skill proficiencies and
+1 ability increase shown below.

```json
{
  "formatVersion": 1,
  "id": "table-extras",
  "revision": 1,
  "spells": [
    {
      "id": "lantern-spark",
      "name": "Lantern Spark",
      "description": "Light a nearby unattended candle.",
      "level": 0,
      "classes": ["Wizard"],
      "school": "Evocation",
      "castingTime": "1 action",
      "range": "30 feet",
      "duration": "Instantaneous",
      "components": ["V", "S"]
    }
  ],
  "feats": [
    {
      "id": "trail-reader",
      "name": "Trail Reader",
      "description": "Increase Wisdom by 1 and gain proficiency in Survival.",
      "abilityIncrease": "Wisdom",
      "skillProficiencies": ["Survival"]
    }
  ]
}
```

Use distinct lowercase IDs with letters, digits, and hyphens. Both lists are optional if the pack
contains at least one option. Spell packs can also include `ritual`, `material`, `materialCostCp`
(cost in copper pieces), and `materialConsumed`. Use the exact class, school, skill, and ability
names shown in Herohold.

Increase `revision` when changing a pack. Herohold retains installed revisions so existing
characters continue to use the options they selected. Back up the `.custom-options.json` file next
to the character database along with the database. When sharing a character with custom options,
share the original pack and have the recipient import the same revision before importing the character.

## Journal subjects and optional AI

Open **Journal → Add subject note** to file a dated note about a person, place,
enemy, or other subject. Use the same name and type to group notes in **Browse
subjects**. Link related notes when adding or editing an entry. Subject notes work
with no model configured.

Set these environment variables on the Herohold server to use your own
OpenAI-compatible model. The base URL should point to the API root that serves
`models` and `chat/completions`.

```sh
export Herohold__JournalAI__Enabled=true
export Herohold__JournalAI__BaseUrl=http://127.0.0.1:8080/v1
export Herohold__JournalAI__Model=your-model-id
# Optional for a provider that requires authentication
export Herohold__JournalAI__ApiKey=your-api-key
```

Restart Herohold after changing the configuration. The assistant buttons appear
when the endpoint reports the configured model. **Draft with AI** sends your
instruction and prepares an editable note. **Ask Herohold** opens a chat about
the active sheet and journal. Answers can use recorded allies and companions,
matching active notes, and recent turns from the current chat. The Journal shows the configured
destination before sending. Review drafts and save them explicitly.

## Allies and party members

Open **Allies**, choose an existing saved character or a Journal Friends/Person
entry, and choose **Ally** or **Party member**. The link points to the existing
entry. Related notes appear when they share the ally’s Person subject or link to
the original Journal entry. Use **Player name** on a linked entry to record who
plays that character. An explicit `Player:` label in a source note suggests a
name for review. Mark **NPC** separately when a character is controlled by the
GM. Use **Add note about…** to preset the subject and,
for a journal-backed ally, link the original note.

Movement is on **Play → Edit travel**. **Companions** has its own tab for
familiars, summons, and mounts.

## Container

Build with `docker build -t herohold .` or use the GHCR image tagged
`sha-<full commit>` from a verified main build. The image includes the SRD starter catalog and excludes local rules bundles and saves.

Mount your own rules tree at `/content/data` and the fillable sheet at
`/app/pdf-worker/CharacterSheet.pdf`, both read-only. Mount a writable directory
at `/state` for SQLite and custom options. Give the image's non-root user write
access and run only one instance per database. The worker uses the mounted
sheet when present and falls back to its embedded template in local builds.

The default listener is loopback. For a private container network, set
`ASPNETCORE_URLS` to an HTTP URL with the container's explicit private IPv4 address
and set `Herohold__AllowLan=true`. Restrict access to trusted clients. Set
`AllowedHosts` and `Herohold__TrustedOrigins` to the exact hosts and origins
of any trusted reverse proxy. The proxy must support WebSockets.


## License

Herohold application code is available under the MIT license. Third-party
dependencies and assets retain their respective licenses. User-provided rules
and character sheet files have their own terms and are excluded from releases.
The starter catalog uses SRD 5.2.1 under CC BY 4.0. See starter/ATTRIBUTION.txt for source and modification details. See the [official SRD](https://www.dndbeyond.com/srd).
