using Microsoft.Xna.Framework;
using ReLogic.Graphics;
using System;
using System.IO;
using TempsMod.Content.Debuffs;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TempsMod; 

// shitty code only because i wanted to just complete this and be done
public class TempsPlayer : ModPlayer {
    public float Temperature { get; set; } = 16f;
    public float ClimateTemperatureAverage { get; set; }
    public float ApproachTemp { get; set; } = 16f;
    public float GoalTemp => ApproachTemp + ClimateTemperatureAverage;
    bool _breathing;

    public float EffectsIntensity;

    public float ChillX, ChillY;
    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo) {
        if (Main.gameMenu) return; 
        var colorAtPlayer = Lighting.GetSubLight(Player.Center).X;

        var color = ClimateSystem.GetColorForTemp(Temperature) * colorAtPlayer;
        var flt = ClimateSystem.GetTemperatureLerp(Temperature);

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
        if (!Main.dedServ) {
            Display ??= new(Player);

            ShowThisPlayersTempUI = false;
            if (Player.Hitbox.Contains(Main.MouseWorld.ToPoint()))
                ShowThisPlayersTempUI = true;
        }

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
    public override void SaveData(TagCompound tag) {
        tag["temp"] = Temperature;
    }
    public override void LoadData(TagCompound tag) {
        Temperature = tag.GetFloat("temp");
    }
    public const float TEMPS_APPROACH_DEFAULT = 0.0015f;
    public float TargetTempApproachSpeed = TEMPS_APPROACH_DEFAULT;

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

    public TemperatureDisplay Display { get; set; }

    public bool ShowThisPlayersTempUI;

    public override void PostUpdateMiscEffects() {
        if (Main.dedServ) return;
        if (Main.gameMenu) return;

        Display?.Update(Temperature, GoalTemp);

        // other player temps are handled via netcode, everything after this is just effects based on them
        if (Player.whoAmI == Main.myPlayer)
            UpdateTemperature();

        EffectsIntensity = ClimateSystem.GetTemperatureLerp(Temperature);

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

        // vanilla syncs buffs by itself, so each player only adds their own
        if (IsScalding) {
            AddTempBuff<Scalding>();
            TempStateIndex = 0;
        }
        else if (IsHot) {
            AddTempBuff<Hot>();
            TempStateIndex = 1;
        }
        else if (IsWarm) {
            AddTempBuff<Warm>();
            TempStateIndex = 2;
        }
        else if (IsCool) {
            AddTempBuff<Cool>();
            TempStateIndex = 3;
        }
        else if (IsChilly) {
            AddTempBuff<Chilly>();
            TempStateIndex = 4;
        }
        else if (IsFreezing) {
            AddTempBuff<Freezing>();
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
    void UpdateTemperature() {
        if (!float.IsFinite(Temperature))
            Temperature = ClimateSystem.COMFORTABLE_TEMP;

        ClimateTemperatureAverage = CalculateCTA();

        Temperature = MathUtils.SoftStep(Temperature, GoalTemp, TargetTempApproachSpeed);

        // WarmthSystem only updates every 10 ticks too, no point in sending more often
        if (Main.netMode == NetmodeID.MultiplayerClient && Main.GameUpdateCount % 10 == 0)
            SendTempInfo();
    }
    void AddTempBuff<T>() where T : ModBuff {
        if (Player.whoAmI == Main.myPlayer)
            Player.AddBuff(ModContent.BuffType<T>(), 1);
    }
    // makes sure that players who join know everyone's temps, and vice versa
    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer) => SendTempInfo(toWho, fromWho);
    public void SendTempInfo(int toClient = -1, int ignoreClient = -1) {
        var pack = Mod.GetPacket();
        pack.Write(TMPID.SEND_TEMP_INFO);

        pack.Write((byte)Player.whoAmI); // in order to identify which player
        pack.Write(Temperature);
        pack.Write(ApproachTemp);
        pack.Write(ClimateTemperatureAverage);

        pack.Send(toClient, ignoreClient);
    }
    public void ReceiveTempInfo(BinaryReader reader) {
        Temperature = reader.ReadSingle();
        ApproachTemp = reader.ReadSingle();
        ClimateTemperatureAverage = reader.ReadSingle();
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
    /// <summary>
    /// Climate Temperature Average
    /// </summary>
    /// <returns></returns>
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
