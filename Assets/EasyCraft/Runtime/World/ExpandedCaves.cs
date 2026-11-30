using System;
using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Seeded underground routes. Intersections are projected once per column into bit masks.</summary>
    internal sealed class ExpandedCaves
    {
        const int Levels = 3;
        readonly TerrainGenerator terrain;
        readonly int size,
            sea;
        readonly bool entrances;
        readonly CaveVarietySettings variety;
        bool Modern => terrain.Version >= TerrainGenerator.CaveVersion;
        readonly Dictionary<Vector2Int, Feature[]> regions =
            new Dictionary<Vector2Int, Feature[]>();

        internal struct Column
        {
            Rows air,
                water,
                lava;

            internal bool Contains(int y) => air.Contains(y);

            internal bool IsWet(int y) => water.Contains(y);

            internal bool IsLava(int y) => lava.Contains(y);

            internal void Add(int bottom, int top, int waterline, int lavaLine)
            {
                air.Add(bottom, top);
                if (waterline >= bottom)
                    water.Add(bottom, Math.Min(top, waterline));
                if (lavaLine >= bottom)
                    lava.Add(bottom, Math.Min(top, lavaLine));
            }
        }

        struct Rows
        {
            ulong lower,
                middle,
                upper;

            internal bool Contains(int y)
            {
                if ((uint)y >= 192)
                    return false;
                ulong word =
                    y < 64 ? lower
                    : y < 128 ? middle
                    : upper;
                return (word & (1UL << (y & 63))) != 0;
            }

            internal void Add(int bottom, int top)
            {
                if (bottom < 64)
                    lower |= Range(bottom, Math.Min(top, 63));
                if (top >= 64 && bottom < 128)
                    middle |= Range(Math.Max(0, bottom - 64), Math.Min(63, top - 64));
                if (top >= 128)
                    upper |= Range(Math.Max(0, bottom - 128), top - 128);
            }

            static ulong Range(int start, int end) =>
                (ulong.MaxValue << start) & (ulong.MaxValue >> (63 - end));
        }

        struct Feature
        {
            internal Vector3 From,
                To;
            internal float Width,
                Height,
                LengthSquared,
                MinX,
                MaxX,
                MinZ,
                MaxZ;
            internal float RoomDepth;
            internal int Waterline,
                LavaLine;
            internal Vector2 Pillar;
            internal bool OpensSurface;
            internal bool Canyon;

            internal bool Project(int x, int z, float roughness, out float bottom, out float top)
            {
                bottom = top = 0;
                if (x < MinX || x > MaxX || z < MinZ || z > MaxZ)
                    return false;
                float dx = x - From.x,
                    dz = z - From.z;
                float radius = Width * roughness;
                if (RoomDepth > 0)
                {
                    if (
                        Pillar.x != 0
                        && (new Vector2(dx, dz) - Pillar).sqrMagnitude < 2.25f * roughness
                    )
                        return false;
                    float nz = dz / (RoomDepth * roughness);
                    float crossSection = 1 - (dx * dx) / (radius * radius) - nz * nz;
                    if (crossSection <= 0)
                        return false;
                    float ceiling = Height * Mathf.Sqrt(crossSection);
                    bottom = From.y - ceiling;
                    top = From.y + ceiling;
                    return true;
                }

                float vx = To.x - From.x,
                    vz = To.z - From.z;
                float t =
                    LengthSquared > 0 ? Mathf.Clamp01((dx * vx + dz * vz) / LengthSquared) : 0;
                dx -= vx * t;
                dz -= vz * t;
                float section = 1 - (dx * dx + dz * dz) / (radius * radius);
                if (section <= 0)
                    return false;
                if (Canyon)
                {
                    // A narrow opening and steep walls widen into an irregular floor.
                    bottom = Mathf.Lerp(From.y, To.y, t) + (1 - Mathf.Pow(section, .28f)) * Height;
                    top = 192;
                    return true;
                }
                float edge = Mathf.Sqrt(section);
                float along = LengthSquared > 0 ? radius * edge / Mathf.Sqrt(LengthSquared) : 1;
                float a = Mathf.Lerp(From.y, To.y, Mathf.Max(0, t - along));
                float b = Mathf.Lerp(From.y, To.y, Mathf.Min(1, t + along));
                bottom = Mathf.Min(a, b) - edge * Height;
                top = Mathf.Max(a, b) + edge * Height;
                return true;
            }
        }

        internal ExpandedCaves(
            TerrainGenerator terrain,
            int size,
            int sea,
            bool entrances,
            CaveVarietySettings variety
        )
        {
            this.terrain = terrain;
            this.size = size;
            this.sea = sea;
            this.entrances = entrances;
            this.variety = variety ?? new CaveVarietySettings();
        }

        internal Column Project(int x, int z, int surface)
        {
            var column = new Column();
            var region = new Vector2Int(
                Mathf.FloorToInt(x / (float)size),
                Mathf.FloorToInt(z / (float)size)
            );
            float roughness = .86f + terrain.Noise(x, z, .116f, 1867) * .28f;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                foreach (var feature in Region(region + new Vector2Int(dx, dz)))
                {
                    if (feature.Canyon && surface <= sea + 4)
                        continue;
                    if (!feature.Project(x, z, roughness, out var low, out var high))
                        continue;
                    int bottom = Math.Max(4, Mathf.CeilToInt(low));
                    int cap = feature.OpensSurface && surface > sea + 2 ? surface : surface - 5;
                    int top = Math.Min(cap, Mathf.FloorToInt(high));
                    if (bottom <= top)
                        column.Add(bottom, top, feature.Waterline, feature.LavaLine);
                }
            }
            return column;
        }

        Feature[] Region(Vector2Int cell)
        {
            if (regions.TryGetValue(cell, out var known))
                return known;
            var features = new List<Feature>(29);
            for (int level = 0; level < Levels; level++)
            {
                Vector3 room = Node(cell, level);
                uint shape = Roll(cell, level * 33 + 371);
                bool gallery = shape % 7 == 0;
                bool pool = (shape >> 8) % 5 == 0;
                float width = gallery ? 12 + (shape >> 12) % 4 : 6 + (shape >> 12) % 5;
                float depth = gallery ? 10 + (shape >> 16) % 4 : 5 + (shape >> 16) % 6;
                float height = gallery ? 8 + (shape >> 20) % 3 : 3.8f + (shape >> 20) % 4;
                if (Modern)
                {
                    // Flat galleries, tall halls and broad vaults alternate between levels.
                    int type = (int)((shape >> 4) % 4);
                    width =
                        type == 0 ? 15 + (shape >> 12) % 5
                        : type == 1 ? 5 + (shape >> 12) % 4
                        : width;
                    depth =
                        type == 0 ? 12 + (shape >> 16) % 5
                        : type == 1 ? 13 + (shape >> 16) % 5
                        : depth;
                    height =
                        type == 0 ? 10 + (shape >> 20) % 4
                        : type == 1 ? 3.3f
                        : type == 2 ? 11
                        : height;
                }
                var chamber = Room(
                    room,
                    width,
                    depth,
                    height,
                    pool ? Mathf.FloorToInt(room.y - height * .45f) : -1
                );
                if (level == Levels - 1 && !pool && (shape >> 24) % 5 == 0)
                    chamber.LavaLine = Mathf.FloorToInt(room.y - height * .30f);
                if (gallery)
                    chamber.Pillar = new Vector2((shape & 1) == 0 ? 4 : -4, 2.5f);
                features.Add(chamber);

                // Adjacent regions compute the same endpoint without depending on chunk order.
                if ((shape >> 5) % 5 != 0)
                    Passage(features, room, Node(cell + Vector2Int.right, level), shape, false);
                if ((shape >> 10) % 5 != 0)
                    Passage(
                        features,
                        room,
                        Node(cell + Vector2Int.up, level),
                        shape ^ 0xa135753u,
                        false
                    );
                if (level + 1 < Levels && (shape >> 19) % 3 != 0)
                    Passage(features, room, Node(cell, level + 1), shape ^ 0xc63a2d1u, false);
                if (level == 0 && entrances && (shape >> 22) % 3 == 0)
                {
                    Vector2 direction = (shape & 3) switch
                    {
                        0 => Vector2.right,
                        1 => Vector2.left,
                        2 => Vector2.up,
                        _ => Vector2.down,
                    };
                    int x = Mathf.RoundToInt(room.x + direction.x * (14 + (shape >> 25) % 6));
                    int z = Mathf.RoundToInt(room.z + direction.y * (14 + (shape >> 25) % 6));
                    int floor = terrain.Height(x, z);
                    if (floor > sea + 3)
                    {
                        var opening = new Vector3(x, floor - 1.1f, z);
                        Passage(features, room, opening, shape ^ 0x1237f91u, true);
                    }
                }
                if (gallery && (shape >> 23) % 3 == 0)
                {
                    // Narrow, tall galleries lead off the rounded rooms.
                    var cleft = Room(room + new Vector3(6, 1, -4), 2.5f, 12, 11, -1);
                    features.Add(cleft);
                }
            }
            if (Modern)
                AddVariety(features, cell);
            known = features.ToArray();
            regions.Add(cell, known);
            return known;
        }

        uint Roll(Vector2Int cell, int salt) =>
            terrain.Hash(unchecked(cell.x * 71 + salt * 131), unchecked(cell.y * 53 - salt * 79));

        Vector3 Node(Vector2Int cell, int level)
        {
            uint roll = Roll(cell, level * 51 + 157);
            int roomRange = size - 20;
            int x = cell.x * size + 10 + (int)(roll % (uint)roomRange);
            int z = cell.y * size + 10 + (int)((roll >> 8) % (uint)roomRange);
            int jitter = (int)((roll >> 16) % 11) - 5;
            int y =
                level == 0
                    ? Mathf.Clamp(terrain.Height(x, z) - 17 + jitter, sea - 20, sea + 13)
                    : sea - (level == 1 ? 34 : 53) + jitter;
            return new Vector3(x, y, z);
        }

        static Feature Room(Vector3 center, float width, float depth, float height, int waterline)
        {
            return new Feature
            {
                From = center,
                To = center,
                Width = width,
                Height = height,
                RoomDepth = depth,
                Waterline = waterline,
                LavaLine = -1,
                MinX = center.x - width * 1.15f,
                MaxX = center.x + width * 1.15f,
                MinZ = center.z - depth * 1.15f,
                MaxZ = center.z + depth * 1.15f,
            };
        }

        void Passage(List<Feature> features, Vector3 from, Vector3 to, uint roll, bool opensSurface)
        {
            if (Modern)
            {
                WindingPassage(features, from, to, roll, opensSurface);
                return;
            }
            Vector2 delta = new Vector2(to.x - from.x, to.z - from.z);
            Vector2 turn = new Vector2(-delta.y, delta.x).normalized;
            float bend = ((int)(roll % 13) - 6) * Mathf.Min(1, delta.magnitude / 16);
            var offset = new Vector3(turn.x * bend, (int)((roll >> 11) % 5) - 2, turn.y * bend);
            var first = Vector3.Lerp(from, to, .32f) + offset;
            var second = Vector3.Lerp(from, to, .69f) - offset * .73f;
            float width = opensSurface ? 2.7f : 1.8f + (roll >> 20) % 8 * .17f;
            float height = opensSurface ? 3.15f : 2.05f + (roll >> 25) % 7 * .13f;
            features.Add(Tunnel(from, first, width, height, false));
            features.Add(Tunnel(first, second, width, height, false));
            features.Add(Tunnel(second, to, width, height, opensSurface));
        }

        void WindingPassage(
            List<Feature> features,
            Vector3 from,
            Vector3 to,
            uint roll,
            bool opensSurface
        )
        {
            var delta = to - from;
            var side = new Vector3(-delta.z, 0, delta.x).normalized;
            float bend = 3 + (roll % 7),
                phase = ((roll >> 8) % 31) * .2f;
            float width = 1.55f + ((roll >> 16) % 12) * .21f;
            var previous = from;
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                float envelope = Mathf.Sin(t * Mathf.PI);
                var next =
                    Vector3.Lerp(from, to, t)
                    + side * (Mathf.Sin(t * Mathf.PI * 2 + phase) * bend * envelope)
                    + Vector3.up * (Mathf.Sin(t * Mathf.PI * 3 + phase) * 2.6f * envelope);
                float radius = Mathf.Max(1.4f, width * (.78f + .22f * Mathf.Sin(t * 7 + phase)));
                float height = opensSurface
                    ? 3
                    : ((roll >> 24) % 3 == 0 ? radius * 1.65f : Mathf.Max(2, radius * .8f));
                features.Add(Tunnel(previous, next, radius, height, opensSurface && i >= 4));
                previous = next;
            }
        }

        void AddVariety(List<Feature> features, Vector2Int cell)
        {
            uint hash = Roll(cell, 8173);
            var upper = Node(cell, 0);
            var lower = Node(cell, 2);
            // Short side routes end in small chambers instead of every passage joining a grid.
            for (int branch = 0; branch < 2; branch++)
            {
                var root = Node(cell, branch);
                float angle = ((hash >> (branch * 8)) % 360) * Mathf.Deg2Rad;
                var end =
                    root
                    + new Vector3(Mathf.Cos(angle) * 13, -4 - branch * 3, Mathf.Sin(angle) * 13);
                WindingPassage(features, root, end, hash ^ (uint)(branch * 17331), false);
                features.Add(Room(end, 4 + branch * 2, 5 + branch, 3 + branch, -1));
            }
            if ((hash >> 5) % 3 == 0)
            {
                var foot = new Vector3(upper.x, lower.y, upper.z);
                features.Add(Tunnel(upper, foot, 2.1f + (hash % 3) * .4f, 2.5f, false));
                WindingPassage(features, foot, lower, hash ^ 0x731ff2u, false);
            }
            if (!entrances || !variety.canyons || hash % 10000 >= variety.canyonChance * 10000)
                return;
            float yaw = ((hash >> 14) % 180) * Mathf.Deg2Rad;
            var along = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            var side = new Vector3(-along.z, 0, along.x);
            var center = new Vector3(cell.x * size + size * .5f, 0, cell.y * size + size * .5f);
            int surface = terrain.Height((int)center.x, (int)center.z);
            if (surface <= sea + 8)
                return;
            int depth =
                variety.canyonMinDepth
                + (int)((hash >> 7) % (uint)(variety.canyonMaxDepth - variety.canyonMinDepth + 1));
            center.y = Mathf.Max(7, surface - depth);
            float length = Mathf.Min(76, size * 1.45f);
            Vector3 Point(float t) =>
                center + along * ((t - .5f) * length) + side * (Mathf.Sin(t * Mathf.PI * 2) * 5);
            var previous = Point(0);
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f;
                var next = Point(t);
                float width = Mathf.Lerp(
                    variety.canyonMinWidth,
                    variety.canyonMaxWidth,
                    .5f + .5f * Mathf.Sin(t * 4.5f + (hash % 7))
                );
                width *= Mathf.Lerp(.48f, 1, Mathf.Sin(t * Mathf.PI));
                var canyon = Tunnel(previous, next, width, depth, true);
                canyon.Canyon = true;
                features.Add(canyon);
                previous = next;
            }
            WindingPassage(features, center, lower, hash ^ 0x82931u, false);
        }

        static Feature Tunnel(
            Vector3 from,
            Vector3 to,
            float width,
            float height,
            bool opensSurface
        )
        {
            float border = width * 1.15f;
            float x = to.x - from.x,
                z = to.z - from.z;
            return new Feature
            {
                From = from,
                To = to,
                Width = width,
                Height = height,
                Waterline = -1,
                LavaLine = -1,
                OpensSurface = opensSurface,
                LengthSquared = x * x + z * z,
                MinX = Mathf.Min(from.x, to.x) - border,
                MaxX = Mathf.Max(from.x, to.x) + border,
                MinZ = Mathf.Min(from.z, to.z) - border,
                MaxZ = Mathf.Max(from.z, to.z) + border,
            };
        }
    }
}
