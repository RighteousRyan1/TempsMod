using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace TempsMod;
public class WarmthSystem : ModSystem {
    internal static int MaxRoomWidth = 25;
    internal static int MaxRoomHeight = 25;
    internal static int MaxRoomArea = 1500;

    public static bool IsTileSolid(Tile tile) {
        // note to self: Main.tileBlockLight to false!
        // tile is solid and unactuated
        if (tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !tile.IsActuated)
            return true;

        // closed doors are solid
        if (tile.HasTile && (tile.TileType == TileID.OpenDoor || tile.TileType == TileID.ClosedDoor) && tile.TileFrameY == 0)
            return true;

        // TODO: fix any problems by editing true or false cases

        return false;
    }
    public static List<Point> FloodFill(Vector2 position, out bool inRoom) {
        // room.NumWalls = room.NumSolidTiles = room.NumEmpty = 0;
        var room = new List<Point>();
        int originX = (int)(position.X / 16);
        int originY = (int)(position.Y / 16);
        inRoom = false;

        if (!WorldGen.InWorld(originX, originY))
            return room;

        // visited is a window around the player
        bool[,] visited = new bool[MaxRoomWidth * 2, MaxRoomHeight * 2];
        Queue<Point> queue = new();

        // seed
        queue.Enqueue(new Point(originX, originY));
        visited[MaxRoomWidth, MaxRoomHeight] = true;

        int minX = originX, maxX = originX;
        int minY = originY, maxY = originY;
        int areaCount = 0;
        bool foundMissingWall = false, reachedEdge = false;

        while (queue.Count > 0) {
            var dq = queue.Dequeue();
            int x = dq.X, y = dq.Y;
            areaCount++;

            // update bounds
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;

            if (!WorldGen.InWorld(x, y)) {
                reachedEdge = true;
                break;
            }

            // current tile & properties
            Tile cur = Main.tile[x, y];
            bool curSolid = IsTileSolid(cur);
            bool curHasWall = cur.WallType > 0;

            if (!curSolid && !curHasWall) {
                foundMissingWall = true;
                // break to save processing time if i want to lol
            }

            // bounds/area limits
            // only consider the edge being reached if there was a missing wall found
            if ((areaCount > MaxRoomArea ||
                maxX - minX > MaxRoomWidth ||
                maxY - minY > MaxRoomHeight) &&
                foundMissingWall) {
                reachedEdge = true;
                break;
            }

            // proximity to world edge
            if (x <= 5 || x >= Main.maxTilesX - 5 || y <= 5 || y >= Main.maxTilesY - 5) {
                reachedEdge = true;
                break;
            }

            // enqueue neighbors (we pass origin to compute visited indices correctly)
            CheckAndEnqueue(x + 1, y, originX, originY, queue, room, visited);
            CheckAndEnqueue(x - 1, y, originX, originY, queue, room, visited);
            CheckAndEnqueue(x, y + 1, originX, originY, queue, room, visited);
            CheckAndEnqueue(x, y - 1, originX, originY, queue, room, visited);
        }

        inRoom = !reachedEdge && !foundMissingWall;

        return room;
    }

    static void CheckAndEnqueue(int x, int y, int originX, int originY, Queue<Point> queue, List<Point> room, bool[,] visited) {
        if (!WorldGen.InWorld(x, y))
            return;

        Tile tile = Main.tile[x, y];

        var isSolid = IsTileSolid(tile);

        var pt = new Point(x, y);
        if (!room.Contains(pt)) {
            room.Add(pt);

            /*if (isSolid)
                room.NumSolidTiles++;
            else {
                if (tile.WallType > 0)
                    room.NumWalls++;
                else
                    room.NumEmpty++;
            }*/

        }

        // stop flood at solid tiles
        if (isSolid)
            return;

        int relX = x - originX + MaxRoomWidth;
        int relY = y - originY + MaxRoomHeight;

        if (relX < 0 || relX >= MaxRoomWidth * 2 || relY < 0 || relY >= MaxRoomHeight * 2)
            return;

        if (visited[relX, relY])
            return;

        visited[relX, relY] = true;
        queue.Enqueue(pt);
    }

    // bool _wasInRoom = false;

    public static List<Point> FloodFillQueue = [];
    public static bool IsInRoom;

    // in celcius
    public static float WarmthTileMaxGiven = 25;
    public static float WarmthGivenCurrent;

    // indexed by tile frame Y, returns multiplier
    // negative values indicate the player should get colder
    // anything not mentioned on this list will give standard warmth
    public static Dictionary<int, float> TorchEmitterMultipliers = new() {
        // ice
        [198] = -1f,
        // desert
        [352] = 1.5f,
        // cursed
        [176] = 1.1f,
        // ichor
        [242] = 1.1f,
        // ultrabright
        [264] = 2f,
        // coral
        [374] = 0.5f
    };

    // index with frame X
    public static Dictionary<int, float> CampfireEmitterMultipliers = new() {
        // frozen
        [162] = -1f,
        // desert
        [432] = 1.5f,
        // cursed
        [54] = 1.1f,
        // ichor
        [216] = 1.1f,
        // ultrabright
        [324] = 2f,
        // coral
        [486] = 0.5f
    };

    public static Dictionary<int, float> ItemEmitterMultipliers = new() {
        [ItemID.IceTorch] = -1f,
        [ItemID.DesertTorch] = 1.5f,
        [ItemID.CursedTorch] = 1.1f,
        [ItemID.IchorTorch] = 1.1f,
        [ItemID.UltrabrightTorch] = 2f,
        [ItemID.CoralTorch] = 0.5f
    };

    // maybe lamps at some point
    public override void PostUpdateEverything() {
        if (Main.GameUpdateCount % 10 != 0) return;
        var player = Main.LocalPlayer;
        var tempsPlayer = player.GetModPlayer<TempsPlayer>();

        tempsPlayer.ApproachTemp = 0f;
        tempsPlayer.TempsApproach = 0.0015f;
        WarmthGivenCurrent = 0f;

        if (_taPlayerRoomInfo is null) {
            FloodFillQueue = FloodFill(player.Center, out IsInRoom);
        }
        else {
            FloodFillQueue = (List<Point>)_taRoom.GetValue(_taPlayerRoomInfo.GetValue(null));
            IsInRoom = (bool)_inRoom.GetValue(null);
        }

        int count = 0;

        var t = Main.tile[(int)Main.MouseWorld.X / 16, (int)Main.MouseWorld.Y / 16];
        foreach (var p in SourcesOfWarmth(FloodFillQueue)) {
            count++;
            // + 8 to center of tile
            var pxCoord = new Vector2(p.X, p.Y) * 16 + new Vector2(8);
            var dist = Vector2.Distance(pxCoord, player.Center) / 100;
            var max = MathHelper.Clamp(dist, 0f, 1f);

            var tile = Framing.GetTileSafely(p);

            const float DEF_WARMTH_MULT = 8f;
            float distCalc = (1f - max) * (1f / count);

            var finalMult = 1f;

            var topLeft = TileObjectData.TopLeft(p.X, p.Y);

            var tlTile = Framing.GetTileSafely(topLeft.X, topLeft.Y);

            // Main.NewText("frame: " + tlTile.TileFrameX + ", " + tlTile.TileFrameY);

            if (tile.TileType == TileID.Torches) {
                if (TorchEmitterMultipliers.TryGetValue(tlTile.TileFrameY, out var mult)) {
                    finalMult = mult;
                }
            }
            else {
                if (tile.TileType == TileID.Campfire) {
                    if (CampfireEmitterMultipliers.TryGetValue(tlTile.TileFrameX, out var mult)) {
                        finalMult = mult;
                    }
                }
            }
            
            WarmthGivenCurrent += DEF_WARMTH_MULT * distCalc * finalMult;

            // if (max > WarmthGivenCurrent)

            // Dust.QuickBox(pxCoord - new Vector2(8), pxCoord + new Vector2(8), 1, Color.White, null);
            // Main.NewText($"Warmth source at {p.X},{p.Y}");
        }

        // no AC exists... should i add... lol?
        if (IsInRoom)
            tempsPlayer.ApproachTemp += 15f;

        var heldItem = player.HeldItem;
        if (WarmthHoldables.Contains(heldItem.type)) {
            if (ItemEmitterMultipliers.TryGetValue(heldItem.type, out var wMult)) {
                tempsPlayer.ApproachTemp += 6f * wMult;
            }
            else
                tempsPlayer.ApproachTemp += 6f;
        }
                

        var onFire = player.HasBuff(BuffID.OnFire) || player.HasBuff(BuffID.OnFire3)
            || player.HasBuff(BuffID.Burning);

        if (onFire) {
            tempsPlayer.ApproachTemp += 75f;
        }

        if (player.HasBuff(BuffID.Warmth)) {
            if (tempsPlayer.GoalTemp > ClimateSystem.COMFORTABLE_TEMP_MAX ||
                tempsPlayer.GoalTemp < ClimateSystem.COMFORTABLE_TEMP_MIN)
            tempsPlayer.TempsApproach = 0.000025f;
        }
        else if (player.HasBuff(BuffID.Chilled)) {
            tempsPlayer.ApproachTemp -= 20f;
        }

        if (player.wet) {
            if (onFire)
                tempsPlayer.ApproachTemp += 75f;
            if (player.ZoneSnow)
                tempsPlayer.ApproachTemp -= 20f;
            else if (player.ZoneDesert && !player.ZoneBeach)
                tempsPlayer.ApproachTemp -= 10f;
            else
                tempsPlayer.ApproachTemp -= 5f;
        }

        var accsAndArmor = player.armor[..9];

        foreach (var acc in accsAndArmor) {
            if (SomewhatWarmItems.Contains(acc.type))
                tempsPlayer.ApproachTemp += 1.5f;
            if (ReallyWarmItems.Contains(acc.type))
                tempsPlayer.ApproachTemp += 5f;
        }

        tempsPlayer.ApproachTemp -= MathF.Abs(Main.windSpeedCurrent) * 7.5f;

        tempsPlayer.ApproachTemp += WarmthGivenCurrent;
    }

    // maybe bring light pets into consideration
    readonly static string[] _somewhatWarmItems = {
        "hood",
        "vest",
        "cape",
        "cloak"
    };
    readonly static string[] _reallyWarmItems = {
        "warmer",
        "coat",
        "pants",
    };

    readonly static string[] _warmthSourceNames = {
        "campfire",
        "torch",
        "candle",
        "fireplace",
        "furnace",
        "chandelier",
        "lantern",
        "flame",
        "fire",
        "lamps" // to prevent lamp posts
    };
    public static readonly HashSet<int> SomewhatWarmItems = [];
    public static readonly HashSet<int> ReallyWarmItems = [];
    public static readonly HashSet<int> WarmthTileSources = [];
    public static readonly HashSet<int> WarmthHoldables = [];
    public static void PopulateWarmThings() {
        for (int i = 0; i < TileLoader.TileCount; i++) {
            string name = TileID.Search.GetName(i).ToLower();

            if (_warmthSourceNames.Any(name.Contains))
                WarmthTileSources.Add(i);
        }
        for (int i = 0; i < ItemLoader.ItemCount; i++) {
            string name = ItemID.Search.GetName(i).ToLower();

            // if (_warmthSourceNames.Any(name.Contains))
            if (name.Contains("torch"))
                WarmthHoldables.Add(i);

            if (_somewhatWarmItems.Any(name.Contains))
                SomewhatWarmItems.Add(i);

            if (_reallyWarmItems.Any(name.Contains))
                ReallyWarmItems.Add(i);
        }
    }

    public static IEnumerable<Point> SourcesOfWarmth(IList<Point> tiles) {
        foreach (var p in tiles) {
            Tile tile = Main.tile[p.X, p.Y];
            if (IsWarmthTile(tile)) {
                yield return p;
            }
        }
    }
    public static bool IsWarmthTile(Tile tile) {
        return tile.HasTile && WarmthTileSources.Contains(tile.TileType);
    }

    static FieldInfo _taPlayerRoomInfo;
    static FieldInfo _taRoom;
    static PropertyInfo _inRoom;
    public override void PostAddRecipes() {
        PopulateWarmThings();

        if (ModLoader.TryGetMod("TerrariaAmbience", out Mod ta)) {
            var taType = ta.GetType();
            var ffsTa = taType.Assembly.GetType("TerrariaAmbience.Common.Systems.FloodFillSystem");
            if (ffsTa != null) {
                _taPlayerRoomInfo = ffsTa.GetField("PlayerRoom", BindingFlags.Static | BindingFlags.Public);
                _taRoom = _taPlayerRoomInfo.FieldType.GetField("Tiles", BindingFlags.Public | BindingFlags.Instance);
                _inRoom = ffsTa.GetProperty("IsInRoom", BindingFlags.Static | BindingFlags.Public);
            }
        }
    }
}