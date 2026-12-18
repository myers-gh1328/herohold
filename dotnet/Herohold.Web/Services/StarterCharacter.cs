using System.Text.Json.Nodes;
using Herohold.Core;
using Herohold.Rules;

namespace Herohold.Web.Services;

internal static class StarterCharacter
{
    public const string Id = "starter-fighter";

    public static WorkspaceSnapshot Create(ICharacterRules rules)
    {
        var source = CanonicalCharacterRules.Create();
        source["name"] = "Starter Fighter";
        source["class"] = "Fighter";
        source["species"] = "Human";
        source["background"] = "Criminal";
        source["origin_languages"] = new JsonArray("Elvish", "Dwarvish");
        source["class_options"] = new JsonObject
        {
            ["class_skills"] = new JsonArray("Perception", "Survival"),
            ["fighting_style"] = "Defense"
        };
        source["background_options"] = new JsonObject
        {
            ["primary_ability"] = "Dexterity", ["secondary_ability"] = "Constitution"
        };
        source["species_options"] = new JsonObject
        {
            ["skill_proficiencies"] = new JsonArray("Athletics"),
            ["origin_feats"] = new JsonArray("Savage Attacker")
        };
        source["weapon_masteries"] = new JsonArray("Longsword", "Shortbow", "Spear");
        var draft = rules.ImportJson(source);
        if (!draft.Validation.Complete)
            throw new InvalidOperationException("The bundled starter character is incomplete.");
        var character = rules.Adopt(draft.Draft);
        return new WorkspaceSnapshot { Character = character with { Id = Id, CurrentHp = character.MaximumHp } };
    }
}
