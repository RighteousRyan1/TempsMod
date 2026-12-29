using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI.Chat;

namespace TempsMod; 
public class ClimateSystem : ModSystem {
    public static readonly List<Climate> Climates = [];

    // garbage collection hell? probably
    public static List<Climate> ActiveClimates() {
        List<Climate> activeClimates = [];

        for (int i = 0; i < Climates.Count; i++) {
            if (Climates[i].ConditionSatisfied) {
                activeClimates.Add(Climates[i]);
            }
        }
        return activeClimates;
    }

    public static Climate Forest = new(() => {
        return Main.LocalPlayer.ZonePurity;
    });
    public static Climate Desert = new(() => {
        return Main.LocalPlayer.ZoneDesert && !Main.LocalPlayer.ZoneBeach;
    });
    public static Climate Tundra = new(() => {
        return Main.LocalPlayer.ZoneSnow;
    });
    public static Climate Hell = new(() => {
        return Main.LocalPlayer.ZoneUnderworldHeight;
    });
    public static Climate Beach = new(() => {
        return Main.LocalPlayer.ZoneBeach;
    });
    public static Climate Jungle = new(() => {
        return Main.LocalPlayer.ZoneJungle;
    });
    public static Climate Evils = new(() => {
        return Main.LocalPlayer.ZoneCrimson || Main.LocalPlayer.ZoneCorrupt;
    }); 
    public static Climate Hallow = new(() => {
        return Main.LocalPlayer.ZoneHallow;
    });

    public static Color ColdColor = new(176, 172, 207);

    public static Season CurrentSeason => Seasons[SeasonId];

    public static Season[] Seasons = [
        // winter, spring, summer, autumn
        new() {
            Name = "Winter",
            TemperatureMultiplierMin = 0.3f,
            TemperatureMultiplierMax = 0.75f
        },
        new() {
            Name = "Spring",
            TemperatureMultiplierMin = 0.9f,
            TemperatureMultiplierMax = 1.25f
        },
        new() {
            Name = "Summer",
            TemperatureMultiplierMin = 1.1f,
            TemperatureMultiplierMax = 1.6f
        },
        new() {
            Name = "Autumn",
            TemperatureMultiplierMin = 0.9f,
            TemperatureMultiplierMax = 1.1f
        }
    ];

    public override void OnModLoad() {
        foreach (var type in typeof(ClimateSystem).GetFields()) {
            if (type.FieldType == typeof(Climate)) {
                Climates.Add((Climate)type.GetValue(null));
            }
        }
    }

    // 1f = max humidity
    public static float Humidity;

    public static bool DisplayFahrenheit;

    public const float COMFORTABLE_TEMP = 16f;
    public const float COMFORTABLE_TEMP_MIN = 8f;
    public const float COMFORTABLE_TEMP_MAX = 25f;
    public static float DefaultDailyTemperatureIncrease = 0.25f;
    public static float DefaultDailyTemperatureDecrease = -0.25f;

    public static float CurrentDailyTemperatureMultiplier;

    public static float CollectiveTempDelta;
    public static float GlobalAdjustment {
        get {
            var timeBase = 1f + (Main.dayTime ? (float)Gradient.CreateDouble(Main.time, 0, Main.dayLength) * DefaultDailyTemperatureIncrease :
                (float)Gradient.CreateDouble(Main.time, 0, Main.nightLength) * DefaultDailyTemperatureDecrease);

            timeBase *= CurrentDailyTemperatureMultiplier;

            // var worldSurfacePos = (float)Main.worldSurface * 16;
            var rockLayerPos = (float)Main.rockLayer * 16;
            var hellStart = (Main.maxTilesY - 300) * 16;
            var hellLevel = (Main.maxTilesY - 200) * 16;
            var heavenPos = (float)Main.worldSurface * 16 * 0.35f;

            var depthBase = 1f;

            var lp = Main.LocalPlayer;

            if (lp.position.Y < rockLayerPos && lp.position.Y > heavenPos)
                depthBase += Gradient.CreateFloat(lp.position.Y, heavenPos, rockLayerPos) * -0.25f;
            else {
                if (lp.position.Y < hellStart && lp.position.Y > heavenPos) {
                    depthBase += Gradient.CreateFloat(lp.position.Y, rockLayerPos, hellStart) * 0.35f;
                }
                else if (lp.position.Y < heavenPos) {
                    // it should make the player freeze.....
                    var grad = Gradient.GradientCapped(lp.position.Y, 800f, heavenPos);
                    // broken rn
                    // depthBase += grad;
                    CollectiveTempDelta += -30f * (1f - grad); // depthBase;
                    // Main.NewText(depthBase + ", " + CollectiveTempDelta);
                }
                else {
                    depthBase += Gradient.GradientCapped(lp.position.Y, hellStart, hellLevel);
                }
            }

            var rainBase = 1f - Main.cloudAlpha * .4f;
            var sznBase = 1f;

            // + 25% temperature under humid conditions
            float hmdBase = 1f + Humidity * 0.25f;

            var final = timeBase * rainBase * sznBase * depthBase * hmdBase;
            // Main.NewText($"tb: {timeBase:0.00} | rb: {rainBase:0.00} | sb: {sznBase:0.00} | db: {depthBase:0.00} | hb: {hmdBase:0.00} | f: {final:0.00}");
            return final;
        }
    }

    // keep it reasonable since people don't play this long at once
    public const int DAYS_PER_SEASON = 14;

    public static int SeasonDay = 1;
    // 0 = winter, 1 = spring, 2 = summer, 3 = autumn
    public static int SeasonId = 1;

    // null until the first update in a world, so that loading in during the day doesn't count as a new day
    bool? _prevDay;
    public override void PostUpdateEverything() {
        CollectiveTempDelta = 0f;

        if (!float.IsFinite(Humidity))
            Humidity = 0f;
        // 16 degrees C is the earth average
        // during the day, temps peak at noon at 18C during a normal spring day, and at night temps will bottom out at 11C
        var adjust = GlobalAdjustment;

        if (daySeasonDispTime > 0)
            daySeasonDispTime--;

        static float AdjustTemp(float baseTemp, float adjust) {
            // shrink the magnitude, then reapply sign
            var sign = Math.Sign(baseTemp);
            var abs = Math.Abs(baseTemp);

            // inversely multiply the value to get more negative 
            // instead of x0.75, it does x1.25
            var adjustedAgain = sign == 1 ? adjust : 1f + (1f - adjust);
            return sign * (abs * adjustedAgain);
        }

        Forest.AcclimatedTemperature = AdjustTemp(18, adjust) + CollectiveTempDelta;
        Tundra.AcclimatedTemperature = AdjustTemp(-18, adjust) + CollectiveTempDelta;
        Desert.AcclimatedTemperature = AdjustTemp(40, adjust) + CollectiveTempDelta;
        Hell.AcclimatedTemperature = AdjustTemp(35, adjust) + CollectiveTempDelta;
        Beach.AcclimatedTemperature = AdjustTemp(10, adjust) + CollectiveTempDelta;
        Jungle.AcclimatedTemperature = AdjustTemp(35, adjust) + CollectiveTempDelta;
        Evils.AcclimatedTemperature = AdjustTemp(16, adjust) + CollectiveTempDelta;
        Hallow.AcclimatedTemperature = AdjustTemp(8, adjust) + CollectiveTempDelta;

        //var tempsPlayer = Main.LocalPlayer.GetModPlayer<TempsPlayer>();

        //tempsPlayer.Display.Update(tempsPlayer.Temperature, tempsPlayer.GoalTemp);

        // for humidity tracking
        if (Main.cloudAlpha > 0)
            Humidity += 0.00002f;
        else
            Humidity -= 0.00001f;

        Humidity = MathF.Max(0, Humidity);
        // humidity will fade back to 0 in a bit
        if (Main.LocalPlayer.ZoneSnow || Main.LocalPlayer.position.Y > Main.rockLayer * 16)
            Humidity = 0f;

        // set new daily values

        if (!Main.dedServ && Main.gameMenu) return;

        if (Main.dayTime && _prevDay == false) {
            if (Main.netMode == NetmodeID.SinglePlayer || Main.dedServ) {
                SeasonDay++;
                // daySeasonDispTime = 360;

                if (SeasonDay > DAYS_PER_SEASON) {
                    // reset day count
                    SeasonDay = 1;
                    SeasonId++;

                    // loop back to winter
                    if (SeasonId > 3)
                        SeasonId = 0;
                }

                // decide new daily temps
                CurrentDailyTemperatureMultiplier = Main.rand.NextFloat(CurrentSeason.TemperatureMultiplierMin, CurrentSeason.TemperatureMultiplierMax);

                // see NetSend
                if (Main.dedServ)
                    NetMessage.SendData(MessageID.WorldData);
            }
        }

        _prevDay = Main.dayTime;
    }
    // otherwise worlds without any saved data keep the values of whichever world was open before
    public override void ClearWorld() {
        SeasonId = 1;
        SeasonDay = 1;
        Humidity = 0;
        CurrentDailyTemperatureMultiplier = 1f;
        _prevDay = null;
    }
    // sent along with vanilla's world data, so this also reaches players as they join
    public override void NetSend(BinaryWriter writer) {
        writer.Write(CurrentDailyTemperatureMultiplier);
        writer.Write(SeasonDay);
        writer.Write(SeasonId);
        writer.Write(Humidity);
    }
    public override void NetReceive(BinaryReader reader) {
        var prevSeasonDay = SeasonDay;
        var prevSeasonId = SeasonId;

        CurrentDailyTemperatureMultiplier = reader.ReadSingle();
        SeasonDay = reader.ReadInt32();
        SeasonId = reader.ReadInt32();
        Humidity = reader.ReadSingle();

        if (SeasonDay != prevSeasonDay || SeasonId != prevSeasonId)
            daySeasonDispTime = 360;
    }
    public override void SaveWorldData(TagCompound tag) {
        tag["season"] = SeasonId;
        tag["seasonDay"] = SeasonDay;
        tag["currentTempMult"] = CurrentDailyTemperatureMultiplier;
        tag["humidity"] = Humidity;
    }
    public override void LoadWorldData(TagCompound tag) {
        try {
            SeasonId = tag.GetInt("season");
            SeasonDay = tag.GetInt("seasonDay");
            CurrentDailyTemperatureMultiplier = tag.GetFloat("currentTempMult");
            Humidity = tag.GetFloat("humidity");
        }
        catch {
            SeasonId = 1;
            SeasonDay = 1;
            Humidity = 0;
            CurrentDailyTemperatureMultiplier = 1f;
        }
    }

    public static int daySeasonDispTime;
    float _dispAlpha;
    public override void PostDrawInterface(SpriteBatch spriteBatch) {
        var tempsPlayer = Main.LocalPlayer.GetModPlayer<TempsPlayer>();
        var color = GetColorForTemp(tempsPlayer.Temperature);

        /*Main.spriteBatch.DrawString(FontAssets.DeathText.Value, $"avg: {tempsPlayer.ClimateTemperatureAverage:0.00} ({Climate.CelciusToFahrenheit(tempsPlayer.ClimateTemperatureAverage):0.00})" +
            $"\napproaches {tempsPlayer.GoalTemp:0.00} ({Climate.CelciusToFahrenheit(tempsPlayer.GoalTemp):0.00})" +
            $"\nHumidity: {Humidity:0.00}" +
            $"\nDTM: {CurrentDailyTemperatureMultiplier}", new Vector2(10, 225),
            Color.White, 0f, Vector2.Zero, 0.5f, default, 0f);*/

        if (daySeasonDispTime > 0) {
            _dispAlpha += 0.005f * TempsMod.PseudoDeltaTime;
            if (_dispAlpha > 1f) _dispAlpha = 1f;
        }

        var drawPos = new Vector2(Main.screenWidth / 2, Main.screenHeight - 30);
        tempsPlayer.Display?.Draw(drawPos, scale: 4f);

        if (tempsPlayer.Display?.IsHovered == true) {
            if (Main.mouseRight && Main.mouseRightRelease) {
                DisplayFahrenheit = !DisplayFahrenheit;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }

            var temp = DisplayFahrenheit ? Climate.CelciusToFahrenheit(tempsPlayer.Temperature) : tempsPlayer.Temperature;
            var feelsLike = DisplayFahrenheit ? Climate.CelciusToFahrenheit(tempsPlayer.GoalTemp) : tempsPlayer.GoalTemp;
            var degreeType = DisplayFahrenheit ? "F" : "C";

            float avg = (CurrentSeason.TemperatureMultiplierMin + CurrentSeason.TemperatureMultiplierMax) / 2;
            float difference = CurrentSeason.TemperatureMultiplierMax - CurrentSeason.TemperatureMultiplierMin;

            string status;

            float eighth = difference / 8;
            float quarter = difference / 4;

            if (CurrentDailyTemperatureMultiplier >= avg - eighth && CurrentDailyTemperatureMultiplier <= avg + eighth)
                status = "typical";
            else if (CurrentDailyTemperatureMultiplier >= avg - quarter && CurrentDailyTemperatureMultiplier < avg - eighth)
                status = "cooler";
            else if (CurrentDailyTemperatureMultiplier < avg - quarter)
                status = "cool";
            else if (CurrentDailyTemperatureMultiplier <= avg + quarter && CurrentDailyTemperatureMultiplier > avg + eighth)
                status = "warmer";
            else
                status = "warm";

            string[] displays = [
                $"Player Temperature: {temp:0.0}° {degreeType}",
                $"Humidity: {MathHelper.Clamp(Humidity, 0, 1) * 100:0.0}%",
                $"Feels like {feelsLike:0.0}° {degreeType}",
                $"Today is going to be a {status} {CurrentSeason.Name.ToLower()} day"
            ];

            for (int i = 0; i < displays.Length; i++) {
                var display = displays[i];
                var measure = FontAssets.DeathText.Value.MeasureString(display);

                ChatManager.DrawColorCodedStringWithShadow(spriteBatch, FontAssets.DeathText.Value,
                    display, drawPos - new Vector2(0, 20 * (i + 1)), color, 0f, new Vector2(measure.X / 2, measure.Y), Vector2.One * 0.4f);
            }
        }

        foreach (var p in Main.ActivePlayers) {
            var mp = p.GetModPlayer<TempsPlayer>();

            //if (mp.ShowThisPlayersTempUI && Main.myPlayer != p.whoAmI)
            mp.Display?.Draw(p.Bottom - Main.screenPosition + new Vector2(0, 12), Main.GameViewMatrix.TransformationMatrix, scale: 1.5f);

            var dbPos = Vector2.Transform(p.Bottom + new Vector2(0, 10) - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            Main.spriteBatch.DrawString(FontAssets.MouseText.Value, 
                $"tmp: {mp.Temperature}\n" +
                $"at:  {mp.ApproachTemp}\n" +
                $"gt:  {mp.GoalTemp}\n" +
                $"cta: {mp.ClimateTemperatureAverage}", 
                dbPos / Main.GameZoomTarget, Color.White, 0f, Vector2.Zero, 1f, default, 1);
        }


        if (daySeasonDispTime <= 0) {
            _dispAlpha -= 0.005f * TempsMod.PseudoDeltaTime;
            if (_dispAlpha < 0f) _dispAlpha = 0f;
        }

        var sznText = CurrentSeason.Name;
        var sznColor = SeasonId switch {
            0 => Color.Cyan,
            1 => Color.LimeGreen,
            2 => Color.OrangeRed,
            3 => Color.Goldenrod,
            _ => Color.White
        };

        var dayText = $"- Day {SeasonDay} -";
        var sznMeasure = FontAssets.DeathText.Value.MeasureString(sznText);
        var dayMeasure = FontAssets.DeathText.Value.MeasureString(dayText);

        ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch,
            FontAssets.DeathText.Value,
            sznText, new Vector2(Main.screenWidth / 2, Main.screenHeight / 2 + 10),
            sznColor * _dispAlpha, 0f, new Vector2(sznMeasure.X / 2, sznMeasure.Y), Vector2.One, -1f, 1f);

        ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch,
            FontAssets.DeathText.Value,
            dayText, new Vector2(Main.screenWidth / 2, Main.screenHeight / 2),
            Color.White * _dispAlpha, 0f, new Vector2(dayMeasure.X / 2, 0), Vector2.One * 0.5f, -1f, 1f);

        // draw at top
        ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch,
            FontAssets.DeathText.Value,
            sznText, new Vector2(Main.screenWidth / 2, 5),
            sznColor * (1f - _dispAlpha), 0f, new Vector2(sznMeasure.X / 2, 0), Vector2.One * 0.5f, -1f, 1f);

        ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch,
            FontAssets.DeathText.Value,
            dayText, new Vector2(Main.screenWidth / 2, 30),
            Color.White * (1f - _dispAlpha), 0f, new Vector2(dayMeasure.X / 2, 0), Vector2.One * 0.25f, -1f, 1f);
    }
    public const float GRAPHICS_THRESH = 35f;
    public static Color GetColorForTemp(float tempCelcius, float? maxOverride = null, float? minOverride = null) {
        Color color = Color.White;

        var max = maxOverride is null ? COMFORTABLE_TEMP_MAX : maxOverride.Value;
        var min = minOverride is null ? COMFORTABLE_TEMP_MIN : minOverride.Value;

        if (tempCelcius > max)
            color = Color.Lerp(Color.White, Color.Red, (tempCelcius - max) / GRAPHICS_THRESH);
        else if (tempCelcius < min)
            color = Color.Lerp(Color.White, ColdColor, (min - tempCelcius) / GRAPHICS_THRESH);

        return color;
    }

    public static float GetTemperatureLerp(float tempCelcius, float? maxOverride = null, float? minOverride = null) {
        float ret = 0f;

        var max = maxOverride is null ? COMFORTABLE_TEMP_MAX : maxOverride.Value;
        var min = minOverride is null ? COMFORTABLE_TEMP_MIN : minOverride.Value;

        if (tempCelcius > COMFORTABLE_TEMP_MAX)
            ret = (tempCelcius - max) / GRAPHICS_THRESH;
        else if (tempCelcius < COMFORTABLE_TEMP_MIN)
            ret = (min - tempCelcius) / GRAPHICS_THRESH;

        return ret;
    }
}
