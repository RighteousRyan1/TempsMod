using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TempsMod.Content; 
public class TempsGlobalItem : GlobalItem {
    public override void SetDefaults(Item entity) {
        if (entity.type == ItemID.WarmthPotion) {
            entity.buffTime = 60 * 60 * 5;
            entity.SetNameOverride("Temperature Regulation Potion");
        }
    }
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips) {
        if (item.type == ItemID.WarmthPotion) {
            tooltips.Insert(2,
                new TooltipLine(Mod, "TempsMod::RegTempsTip", "Increases your body's ability to regulate temperature"));
        }

        if (WarmthSystem.WarmthHoldables.Contains(item.type)) {
            if (WarmthSystem.ItemEmitterMultipliers.TryGetValue(item.type, out var mult)) {
                string multText;

                if (mult >= 2f)
                    multText = "Creates great warmth";
                else if (mult > 1f && mult < 2f)
                    multText = "Creates more warmth than normal";
                else if (mult < 1f && mult > 0f)
                    multText = "Creates less warmth than normal";
                else if (mult < 0f && mult > -1f)
                    multText = "Creates cool air";
                else if (mult <= 1f)
                    multText = "Creates cold air";
                else
                    multText = "Creates freezing air";

                tooltips.Add(new(Mod, "TempsMod::WarmthMult", multText));
            }
            else {
                tooltips.Add(new(Mod, "TempsMod::WarmHoldable", "Creates warmth when held"));
            }
        }
        else if (WarmthSystem.SomewhatWarmItems.Contains(item.type)) {
            if (item.accessory)
                tooltips.Add(new(Mod, "TempsMod::LowWarmItem", "Creates some warmth while equipped"));
            else
                tooltips.Add(new(Mod, "TempsMod::LowWarmItem", "Creates some warmth while equipped as armor or vanity"));
        }
        else if (WarmthSystem.ReallyWarmItems.Contains(item.type)) {
            if (item.accessory)
                tooltips.Add(new(Mod, "TempsMod::HighWarmItem", "Creates great warmth while equipped"));
            else
                tooltips.Add(new(Mod, "TempsMod::HighWarmItem", "Creates great warmth while equipped as armor or vanity"));
        }
    }
}
public class TempsGlobalBuff : GlobalBuff {
    public override void ModifyBuffText(int type, ref string buffName, ref string tip, ref int rare) {
        if (type == BuffID.Warmth) {
            buffName = "Regulated";
            tip = "Your body's temperature is now more regulated";
        }
    }
}
