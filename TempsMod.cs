using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ModLoader;

namespace TempsMod;

public class TempsMod : Mod {
    public static float PseudoDeltaTime => MathF.Round(60f * (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds * 1000) / 1000;
}
