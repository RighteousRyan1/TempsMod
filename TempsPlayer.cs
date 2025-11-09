using Microsoft.Xna.Framework;
using TempsMod.Content.Debuffs;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TempsMod; 

// shitty code only because i wanted to just complete this and be done
public class TempsPlayer : ModPlayer {
    public float Temperature { get; set; } = 16f;
    float _cta;
    public float ClimateTemperatureAverage {
        get => _cta;
    }
    public float ApproachTemp { get; set; } = 16f;
    public float GoalTemp => ApproachTemp + ClimateTemperatureAverage;
    bool _breathing;

    public float EffectsIntensity;

    public float ChillX, ChillY;
    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo) {
        if (Main.gameMenu) return; 
        var temp = Main.LocalPlayer.GetModPlayer<TempsPlayer>().Temperature;

        var colorAtPlayer = Lighting.GetSubLight(Main.LocalPlayer.Center).X;

        var color = ClimateSystem.GetColorForTemp(temp) * colorAtPlayer;
        var flt = ClimateSystem.GetTemperatureLerp(temp);

        drawInfo.colorBodySkin = Color.Lerp(drawInfo.colorBodySkin, color, flt);
        drawInfo.colorHead = Color.Lerp(drawInfo.colorHead, color, flt);

        // cold!!! shiver
        if (_breathing) {
            if (Temperature < 0f) {
                ChillX = Main.rand.NextFloat(-EffectsIntensity, EffectsIntensity) * 1.5f;
                ChillY = Main.rand.NextFloat(-EffectsIntensity, EffectsIntensity) * 0.4f;
                var pos = new Vector2(ChillX, ChillY);
                drawInfo.Position += pos;
            }
        }
    }
    public override void PostUpdateRunSpeeds() {
        if (Player.HasBuff<Freezing>() || Player.HasBuff<Scalding>()) {
            Player.accRunSpeed = 0f;
            Player.maxRunSpeed *= 0.5f;
        }
        else if (Player.HasBuff<Chilly>() || Player.HasBuff<Hot>()) {
            Player.accRunSpeed = 0.5f;
            Player.maxRunSpeed *= 0.8f;
        }
        else if (Player.HasBuff<Hot>()) {
            Player.eyeHelper.CurrentEyeFrame = Terraria.GameContent.PlayerEyeHelper.EyeFrame.EyeHalfClosed;
        }
        else if (Player.HasBuff<Scalding>()) {
            Player.eyeHelper.CurrentEyeFrame = Terraria.GameContent.PlayerEyeHelper.EyeFrame.EyeClosed;
        }
    }
    public override void OnEnterWorld() {
        Display ??= new(Player);
    }
    public override void SaveData(TagCompound tag) {
        tag["temp"] = Temperature;
    }
    public override void LoadData(TagCompound tag) {
        Temperature = tag.GetFloat("temp");
    }
    public float TempsApproach = 0.0015f;

    public const float SCALD_TEMP = 48f;
    public const float HOT_TEMP = 35f;
    public const float WARM_TEMP = 22f;
    public const float COOL_TEMP = 9f;
    public const float CHILLY_TEMP = -15f;

    public bool IsScalding => Temperature >= SCALD_TEMP;
    public bool IsHot => Temperature >= HOT_TEMP && Temperature < SCALD_TEMP;
    public bool IsWarm => Temperature >= WARM_TEMP && Temperature < HOT_TEMP;
    public bool IsCool => Temperature >= COOL_TEMP && Temperature < WARM_TEMP;
    public bool IsChilly => Temperature > CHILLY_TEMP && Temperature < COOL_TEMP;
    public bool IsFreezing => Temperature <= CHILLY_TEMP;

    public int TempStateIndex;

    public TemperatureDisplay Display;
    public override void PostUpdateMiscEffects() {
        if (Main.dedServ) return;
        if (Main.gameMenu) return;
        if (Player.whoAmI != Main.myPlayer) return;

        if (!float.IsFinite(Temperature))
            Temperature = ClimateSystem.COMFORTABLE_TEMP;

        EffectsIntensity = ClimateSystem.GetTemperatureLerp(Temperature);

        _cta = CalculateCTA();

        Temperature = MathUtils.SoftStep(Temperature, ClimateTemperatureAverage + ApproachTemp, TempsApproach);

        if (GoalTemp < 0f) {
            if (Main.GameUpdateCount % 180 == 0) {
                _breathing = !_breathing;
            }

            if (Main.GameUpdateCount % 4 == 0) {
                if (_breathing) {
                    var d = Dust.NewDustPerfect(Player.Center + new Vector2(6.5f * Player.direction, -5), DustID.Snow, new Vector2(Main.windSpeedCurrent, -1.5f));
                    d.scale = 0.75f;
                    d.alpha = 25;
                    d.noGravity = true;
                }
            }
        }

        if (IsScalding) {
            Player.AddBuff(ModContent.BuffType<Scalding>(), 1);
            TempStateIndex = 0;
        }
        else if (IsHot) {
            Player.AddBuff(ModContent.BuffType<Hot>(), 1);
            TempStateIndex = 1;
        }
        else if (IsWarm) {
            Player.AddBuff(ModContent.BuffType<Warm>(), 1);
            TempStateIndex = 2;
        }
        else if (IsCool) {
            Player.AddBuff(ModContent.BuffType<Cool>(), 1);
            TempStateIndex = 3;
        }
        else if (IsChilly) {
            Player.AddBuff(ModContent.BuffType<Chilly>(), 1);
            TempStateIndex = 4;
        }
        else if (IsFreezing) {
            Player.AddBuff(ModContent.BuffType<Freezing>(), 1);
            TempStateIndex = 5;
        }

        if (Main.GameUpdateCount % 3 == 0) {
            if (Temperature > ClimateSystem.COMFORTABLE_TEMP_MAX) {
                if (Main.rand.NextFloat(1f) <= EffectsIntensity) {
                    // sweating
                    var d = Dust.NewDustPerfect(Player.position + new Vector2(Main.rand.Next(Player.width), Main.rand.Next(20)), DustID.Water);
                    d.velocity = Vector2.Zero;
                }
            }
        }
    }
    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource) {
        if (Player.HasBuff<Freezing>() || Player.HasBuff<Chilly>()) // TODO: fix?
            //damageSource.CustomReason = Language.GetText("Mods.TempsMod.DeathReasons.Hypothermia").ToNetworkText();
            damageSource.SourceCustomReason = $"{Player.name} let their limbs freeze off.";
        else if (Player.HasBuff<Scalding>() || Player.HasBuff<Hot>())
            damageSource.SourceCustomReason = $"{Player.name} was the frog in the pot.";
            //damageSource.CustomReason = Language.GetText("Mods.TempsMod.DeathReasons.HeatStroke").ToNetworkText();
        return base.PreKill(damage, hitDirection, pvp, ref playSound, ref genDust, ref damageSource);
    }
    public override void OnRespawn() {
        Temperature = ClimateSystem.COMFORTABLE_TEMP;
    }
    static float CalculateCTA() {
        var climates = ClimateSystem.ActiveClimates();
        var numClimates = climates.Count;

        if (numClimates == 0)
            return 0f;

        var sum = 0f;
        foreach (var climate in climates) {
            sum += climate.AcclimatedTemperature;
        }

        return sum / numClimates;
    }
}
