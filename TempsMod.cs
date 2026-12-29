using System;
using System.IO;
using Terraria;
using Terraria.ModLoader;

namespace TempsMod;

// temperature mod packet id
public class TMPID {
    public const byte SEND_TEMP_INFO = 0;
}
public class TempsMod : Mod {
    public static float PseudoDeltaTime => MathF.Round(60f * (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds * 1000) / 1000;

    public override void HandlePacket(BinaryReader reader, int whoAmI) {
        var msgType = reader.ReadByte();

        switch (msgType) {
            case TMPID.SEND_TEMP_INFO:
                int playerIndex = reader.ReadByte();

                // clients only get to speak for themselves
                if (Main.dedServ)
                    playerIndex = whoAmI;

                var tp = Main.player[playerIndex].GetModPlayer<TempsPlayer>();
                tp.ReceiveTempInfo(reader);

                // relay to everyone else
                if (Main.dedServ)
                    tp.SendTempInfo(ignoreClient: whoAmI);
                break;
        }
    }
}
