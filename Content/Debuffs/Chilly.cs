using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace TempsMod.Content.Debuffs; 
public class Chilly : ModBuff {
    public override void SetStaticDefaults() {
        Main.debuff[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
    public override void Update(Player player, ref int buffIndex) {
        player.lifeRegenTime = 0f;

        var temps = player.GetModPlayer<TempsPlayer>();
        const float AVG = (TempsPlayer.COOL_TEMP + TempsPlayer.CHILLY_TEMP - 15) / 2;
        if (temps.Temperature > AVG)
            return;
        var lerp = ClimateSystem.GetTemperatureLerp(temps.Temperature, TempsPlayer.CHILLY_TEMP - 15, AVG);
        player.lifeRegen = (int)(-40f * lerp);
    }
    public override bool PreDraw(SpriteBatch spriteBatch, int buffIndex, ref BuffDrawParams drawParams) {
        var tp = Main.LocalPlayer.GetModPlayer<TempsPlayer>();
        drawParams.Position += new Vector2(tp.ChillX, tp.ChillY);
        return base.PreDraw(spriteBatch, buffIndex, ref drawParams);
    }
}
