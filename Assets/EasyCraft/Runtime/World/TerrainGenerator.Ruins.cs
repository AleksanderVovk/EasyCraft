using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class TerrainGenerator
    {
        internal const string RuinChest = "ruin_chest",
            OrcCampChest = "orc_camp_chest";

        internal static bool IsLootChest(string id) => id == RuinChest || id == OrcCampChest;

        const int RuinRegionSize = 112;
        const int RuinMargin = 12;
        const int RuinClearance = 18;
        readonly Dictionary<Vector2Int, RuinSite> ruinRegions =
            new Dictionary<Vector2Int, RuinSite>();

        sealed class RuinLayout
        {
            public readonly int EntranceX;
            public readonly bool Camp;
            public readonly string[][] Layers;
            public int Width => Layers[0][0].Length;
            public int Depth => Layers[0].Length;

            public RuinLayout(int entranceX, params string[][] layers)
                : this(entranceX, false, layers) { }

            public RuinLayout(int entranceX, bool camp, params string[][] layers)
            {
                EntranceX = entranceX;
                Camp = camp;
                Layers = layers;
            }
        }

        // Layers run from the floor up. Rows run from the front door to the back.
        // S stone, B brick, P oak, H pine, I birch, L log, W front window, V side window,
        // C chest, A chair, R rug, . open space.
        static readonly RuinLayout[] RuinLayouts =
        {
            // Oak cabin with a partial gable roof, a chair and a fallen beam.
            new RuinLayout(
                3,
                new[] { "SSSSSSS", "SPPPPPS", "SPPPPPS", "SPPPSSS", "SPPPSSS", "SSSSSSS" },
                new[] { "LPP.PPL", "P.....P", "P.R...P", "P.A.C.L", "P....SL", "LPP..PL" },
                new[] { "LW...WL", "V.....P", "P.....V", "P......", "P.....L", "LPP..PL" },
                new[] { "LPPPPPL", "P.....P", "P.....P", "P......", ".......", "LPP...L" },
                new[] { "H.....H", "H.....H", "H.....H", "H......", "H......", "H......" },
                new[] { ".H...H.", ".H...H.", ".H.....", ".H.....", ".......", "......." },
                new[] { "..HHH..", "..HH...", ".......", ".......", ".......", "......." }
            ),
            // Stone shelter with a broken chimney and a breached side wall.
            new RuinLayout(
                2,
                new[] { "SSSSSS", "SSSSSS", "SSSSSS", "SSSSSS", "SSSSSS", "SSSSSS", "SSSSSS" },
                new[] { "SS.SSS", "S....S", "S..R.S", "..S..S", "..S..S", "S.C.BS", "SSSSBS" },
                new[] { "SW.SWS", "S....V", "S....S", ".....S", ".....S", "S...BS", "SS..BS" },
                new[] { "SSSSSS", "S....S", ".....S", ".....S", ".....S", "S...BS", "S...BS" },
                new[] { "HHHHHH", "HHHHHH", "...HHH", ".....H", ".....H", "....BH", "....BH" },
                new[] { "......", "......", "......", "......", "......", "....B.", "....B." },
                new[] { "......", "......", "......", "......", "......", "....B.", "......" }
            ),
            // Wide birch lodge with the remains of a loft, a torn rug and timber debris.
            new RuinLayout(
                4,
                new[]
                {
                    "SSSSSSSSS",
                    "SIIIIIIIS",
                    "SIIIIIIIS",
                    "SIIIIISSS",
                    "SIIIIISSS",
                    "SIIIIIIIS",
                    "SSSSSSSSS",
                },
                new[]
                {
                    "LII...IIL",
                    "I.......I",
                    "I.RR.A..I",
                    "I.R....SL",
                    "I...L...L",
                    "I.C...S.I",
                    "LIIL..IIL",
                },
                new[]
                {
                    "LWI...IWL",
                    "I.......V",
                    "V.......I",
                    "I.......L",
                    "I........",
                    "I.......I",
                    "LWWL..IIL",
                },
                new[]
                {
                    "LIIHHHIIL",
                    "IHHH....I",
                    "IHH.....I",
                    "LHH.....L",
                    "IHH......",
                    "IH.......",
                    "LIIL...IL",
                },
                new[]
                {
                    "H.......H",
                    "H.......H",
                    "H.......H",
                    "H........",
                    "H........",
                    "H........",
                    "H........",
                },
                new[]
                {
                    ".H.....H.",
                    ".HH....H.",
                    ".HH......",
                    ".H.......",
                    ".H.......",
                    ".........",
                    ".........",
                },
                new[]
                {
                    "...HHH...",
                    "...HH....",
                    ".........",
                    ".........",
                    ".........",
                    ".........",
                    ".........",
                }
            ),
        };

        sealed class RuinSite
        {
            public readonly Vector2Int Origin,
                Right,
                Back;
            public readonly RuinLayout Layout;
            public readonly int Facing,
                FloorY;
            public readonly Vector3Int[] OrcMarkers;

            public RuinSite(
                Vector2Int origin,
                int facing,
                RuinLayout layout,
                int floorY,
                Vector3Int[] orcMarkers = null
            )
            {
                var direction = FurnitureRules.Directions[facing];
                Back = new Vector2Int(direction.x, direction.z);
                Right = new Vector2Int(direction.z, -direction.x);
                Origin = origin;
                Layout = layout;
                Facing = facing;
                FloorY = floorY;
                OrcMarkers = orcMarkers;
            }

            public Vector2Int At(int x, int z) => Origin + Right * x + Back * z;

            public int ColumnAt(int x, int z)
            {
                int dx = x - Origin.x,
                    dz = z - Origin.y;
                int localX = dx * Right.x + dz * Right.y;
                int localZ = dx * Back.x + dz * Back.y;
                if (localZ == -1 && localX == Layout.EntranceX)
                    return Layout.Width * Layout.Depth;
                return (uint)localX < (uint)Layout.Width && (uint)localZ < (uint)Layout.Depth
                    ? localZ * Layout.Width + localX
                    : -1;
            }
        }

        RuinSite RuinInRegion(Vector2Int region)
        {
            if (ruinRegions.TryGetValue(region, out var site))
                return site;
            uint chance = StructureRoll(region);
            if (chance < 22 || Version >= ExpandedVersion && chance < 38)
            {
                int startX = WorldBounds.Min + region.x * RuinRegionSize;
                int startZ = WorldBounds.Min + region.y * RuinRegionSize;
                bool camp = chance >= 22;
                int margin = camp ? 14 : RuinMargin;
                int spanX = Mathf.Min(RuinRegionSize, WorldBounds.Max - startX) - 2 * margin;
                int spanZ = Mathf.Min(RuinRegionSize, WorldBounds.Max - startZ) - 2 * margin;
                for (int attempt = 0; attempt < (camp ? 8 : 4) && spanX > 0 && spanZ > 0; attempt++)
                {
                    uint roll = Hash(region.x * 17 + 47363 + attempt, region.y * 19 - 6637);
                    var origin = new Vector2Int(
                        startX + margin + (int)(roll % (uint)spanX),
                        startZ + margin + (int)((roll >> 8) % (uint)spanZ)
                    );
                    if (origin.sqrMagnitude < 48 * 48)
                        continue;
                    var options = camp ? OrcCampLayouts : RuinLayouts;
                    var layout = options[(roll >> 24) % (uint)options.Length];
                    int facing = (int)(roll >> 30);
                    if (camp)
                    {
                        // Camp candidates are centers so every rotation stays within the region.
                        var axis = FurnitureRules.Directions[facing];
                        origin -=
                            new Vector2Int(axis.z, -axis.x) * (layout.Width / 2)
                            + new Vector2Int(axis.x, axis.z) * (layout.Depth / 2);
                        site = TryCampSite(origin, facing, layout);
                    }
                    else
                        site = TryRuinSite(origin, facing, layout);
                    if (site != null)
                        break;
                }
            }
            ruinRegions.Add(region, site);
            return site;
        }

        internal bool TryNearestStructure(
            Vector3 position,
            bool camp,
            out Vector2Int entrance,
            out Vector2Int forward
        )
        {
            entrance = forward = default;
            if (camp && Version < ExpandedVersion)
                return false;

            var origin = new Vector2(position.x, position.z);
            int size = (WorldBounds.Size + RuinRegionSize - 1) / RuinRegionSize;
            var regions = new List<(Vector2Int Key, float Distance)>(size * size);
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var min = new Vector2(
                    WorldBounds.Min + x * RuinRegionSize,
                    WorldBounds.Min + z * RuinRegionSize
                );
                var nearest = new Vector2(
                    Mathf.Clamp(origin.x, min.x, min.x + RuinRegionSize),
                    Mathf.Clamp(origin.y, min.y, min.y + RuinRegionSize)
                );
                regions.Add((new Vector2Int(x, z), (nearest - origin).sqrMagnitude));
            }
            regions.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            float best = float.PositiveInfinity;
            foreach (var region in regions)
            {
                if (region.Distance >= best)
                    break;
                uint chance = StructureRoll(region.Key);
                if (camp ? (chance < 22 || chance >= 38) : chance >= 22)
                    continue;
                var site = RuinInRegion(region.Key);
                if (site == null)
                    continue;
                var gate = site.At(site.Layout.EntranceX, -1);
                float distance = ((Vector2)gate - origin).sqrMagnitude;
                if (distance >= best)
                    continue;
                best = distance;
                entrance = gate;
                forward = site.Back;
            }
            return !float.IsPositiveInfinity(best);
        }

        uint StructureRoll(Vector2Int region) => Hash(region.x + 31039, region.y - 70241) % 100;

        RuinSite TryRuinSite(Vector2Int origin, int facing, RuinLayout layout)
        {
            var site = new RuinSite(origin, facing, layout, 0);
            var entrance = site.At(layout.EntranceX, -1);
            int high = Height(entrance.x, entrance.y);
            if (
                high <= settings.seaLevel + 1
                || high + layout.Layers.Length >= settings.worldHeight
                || IsCave(entrance.x, high, entrance.y, high)
            )
                return null;

            // Anchor the floor to the approach. Foundations fill small hollows inside the footprint.
            for (int z = 0; z < layout.Depth; z++)
            for (int x = 0; x < layout.Width; x++)
            {
                var cell = site.At(x, z);
                int y = Height(cell.x, cell.y);
                if (
                    y > high
                    || y < high - 2
                    || y <= settings.seaLevel + 1
                    || IsCave(cell.x, y, cell.y, y)
                )
                    return null;
            }
            return new RuinSite(origin, facing, layout, high + 1);
        }

        RuinSite RuinAt(Column column, int x, int z)
        {
            if (column.RuinChecked)
                return column.Ruin;
            if (column.Height > settings.seaLevel + 1 && WorldBounds.Contains(x, z))
            {
                var region = new Vector2Int(
                    (x - WorldBounds.Min) / RuinRegionSize,
                    (z - WorldBounds.Min) / RuinRegionSize
                );
                var site = RuinInRegion(region);
                if (site != null)
                {
                    int index = site.ColumnAt(x, z);
                    if (index >= 0)
                    {
                        column.Ruin = site;
                        column.RuinIndex = index;
                    }
                }
            }
            column.RuinChecked = true;
            return column.Ruin;
        }

        bool TrySampleRuin(Column column, int x, int y, int z, out ushort block)
        {
            block = 0;
            var site = RuinAt(column, x, z);
            if (site == null)
                return false;
            if (column.RuinIndex == site.Layout.Width * site.Layout.Depth)
                return y > column.Height && y <= column.Height + 3;
            int level = y - (site.Layout.Camp ? column.Height : site.FloorY);
            if (site.Layout.Camp)
            {
                int width = site.Layout.Width;
                int row = column.RuinIndex / width,
                    cell = column.RuinIndex % width;
                char ground = site.Layout.Layers[0][row][cell];
                if (level == 0)
                {
                    if (ground == '.')
                        return false;
                    block = ruinTiles[site.Facing][ground];
                    return true;
                }
                if (level < site.Layout.Layers.Length)
                    block = ruinTiles[site.Facing][site.Layout.Layers[level][row][cell]];
                if (level == 1 && ground == '.' && block == 0)
                    block = GrassBlock(x, z, column, allowWildCrop: false);
                return true;
            }
            if (y == column.Height)
                return false;
            if (level < 0)
                block = ruinFoundation;
            else if (level < site.Layout.Layers.Length)
            {
                int width = site.Layout.Width;
                char tile = site.Layout.Layers[level][column.RuinIndex / width][
                    column.RuinIndex % width
                ];
                block = ruinTiles[site.Facing][tile];
            }
            // Keep the interior and roof free of natural trunks, canopies and grass.
            return true;
        }

        ushort ruinFoundation;
        ushort[][] ruinTiles;

        void LoadRuinTiles()
        {
            ruinFoundation = content.BlockId("cobblestone");
            ruinTiles = new ushort[4][];
            for (int facing = 0; facing < 4; facing++)
            {
                var tiles = new ushort['Z' + 1];
                tiles['S'] = ruinFoundation;
                tiles['B'] = content.BlockId("brick");
                tiles['P'] = content.BlockId("oak_planks");
                tiles['H'] = content.BlockId("pine_planks");
                tiles['I'] = content.BlockId("birch_planks");
                tiles['L'] = content.BlockId("oak_log");
                tiles['C'] = content.BlockId(RuinChest);
                tiles['A'] = content.BlockId(DecorRules.Id("wooden_chair", (facing + 2) & 3, 0));
                tiles['W'] = content.BlockId(DecorRules.Id("wooden_window", facing, 0));
                tiles['V'] = content.BlockId(DecorRules.Id("wooden_window", (facing + 1) & 3, 0));
                tiles['D'] = content.BlockId("dirt");
                tiles['G'] = content.BlockId(OrcGuardGround);
                tiles['K'] = content.BlockId(OrcChiefGround);
                tiles['J'] = content.BlockId(OrcArcherGround);
                tiles['F'] = content.BlockId(DecorRules.Id("campfire", facing, 0));
                tiles['T'] = content.BlockId("orc_hide");
                tiles['U'] = content.BlockId("orc_patch");
                tiles['X'] = content.BlockId("stake_fence");
                tiles['Y'] = content.BlockId("wooden_crate");
                tiles['R'] = content.BlockId(DecorRules.Id("rug_1_wave", facing, 0));
                tiles['M'] = content.BlockId(OrcCampChest);
                ruinTiles[facing] = tiles;
            }
        }
    }
}
