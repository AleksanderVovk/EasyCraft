using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    internal static class DecorShape
    {
        internal readonly struct Part
        {
            internal readonly Bounds Bounds;
            internal readonly int Tile;

            internal Part(Bounds bounds, int tile)
            {
                Bounds = bounds;
                Tile = tile;
            }
        }

        internal static Part[] Parts(BlockDefinition b) => b.DecorParts ??= Build(b);

        static Part[] Build(BlockDefinition b)
        {
            var parts = new List<Part>();
            var yaw = Quaternion.Euler(0, b.facing * 90, 0);
            var center = new Vector3(.5f, 0, .5f);
            void Box(float x, float y, float z, float right, float top, float back, int tile)
            {
                if (b.decor == "curtain")
                {
                    z -= .45f;
                    back -= .45f;
                }
                var a = center + yaw * (new Vector3(x, y, z) - center);
                var c = center + yaw * (new Vector3(right, top, back) - center);
                var bounds = new Bounds();
                bounds.SetMinMax(Vector3.Min(a, c), Vector3.Max(a, c));
                parts.Add(new Part(bounds, tile));
            }

            int frame = b.sideTile,
                cushion = b.decorTile < 0 ? frame : b.decorTile;
            switch (b.decor)
            {
                case "campfire":
                    for (int x = 0; x < 2; x++)
                    for (int z = 0; z < 2; z++)
                        Box(
                            .09f + x * .62f,
                            0,
                            .09f + z * .62f,
                            .29f + x * .62f,
                            .16f,
                            .29f + z * .62f,
                            15
                        );
                    Box(.18f, .015f, .32f, .82f, .135f, .48f, frame);
                    Box(.38f, .10f, .19f, .53f, .22f, .81f, frame);
                    break;
                case "egg":
                    Box(.394f, 0, .394f, .606f, .052f, .606f, frame);
                    Box(.350f, .052f, .350f, .650f, .184f, .650f, frame);
                    Box(.366f, .184f, .366f, .634f, .271f, .634f, frame);
                    Box(.399f, .271f, .399f, .601f, .344f, .601f, frame);
                    Box(.441f, .344f, .441f, .559f, .398f, .559f, frame);
                    break;
                case "ladder":
                    Box(.10f, 0, .015f, .20f, 1, .105f, frame);
                    Box(.80f, 0, .015f, .90f, 1, .105f, frame);
                    for (int rung = 0; rung < 4; rung++)
                    {
                        float y = .11f + rung * .25f;
                        Box(.20f, y, .04f, .80f, y + .075f, .13f, frame);
                    }
                    break;
                case "rug":
                    Box(0, 0, 0, 1, .012f, 1, frame);
                    break;
                case "chair":
                    Box(.17f, .39f, .20f, .83f, .53f, .83f, frame);
                    Box(.19f, .53f, .17f, .29f, .99f, .28f, frame);
                    Box(.71f, .53f, .17f, .81f, .99f, .28f, frame);
                    Box(.29f, .69f, .18f, .71f, .84f, .27f, frame);
                    Box(.29f, .89f, .18f, .71f, .99f, .27f, frame);
                    for (int x = 0; x < 2; x++)
                    for (int z = 0; z < 2; z++)
                        Box(
                            .2f + x * .48f,
                            0,
                            .23f + z * .47f,
                            .32f + x * .48f,
                            .4f,
                            .35f + z * .47f,
                            frame
                        );
                    break;
                case "sofa":
                    Box(0, .10f, .14f, 1, .44f, .87f, frame);
                    Box(0, .42f, .10f, 1, .94f, .29f, cushion);
                    Box(.025f, .44f, .27f, .975f, .57f, .85f, cushion);
                    if (b.part == 0)
                        Box(.025f, .42f, .17f, .17f, .72f, .87f, frame);
                    if (b.part == 2)
                        Box(.83f, .42f, .17f, .975f, .72f, .87f, frame);
                    Box(.12f, 0, .22f, .24f, .11f, .34f, frame);
                    Box(.76f, 0, .67f, .88f, .11f, .79f, frame);
                    break;
                case "throne":
                    Box(.09f, 0, .12f, .91f, .15f, .91f, frame);
                    Box(.16f, .15f, .19f, .84f, .45f, .84f, frame);
                    Box(.21f, .45f, .27f, .79f, .56f, .80f, cushion);
                    Box(.13f, .44f, .14f, .87f, .98f, .27f, frame);
                    Box(.26f, .55f, .26f, .74f, .93f, .32f, cushion);
                    Box(.09f, .42f, .23f, .23f, .70f, .76f, frame);
                    Box(.77f, .42f, .23f, .91f, .70f, .76f, frame);
                    break;
                case "window":
                    Box(0, 0, .43f, 1, .105f, .57f, frame);
                    Box(0, .895f, .43f, 1, 1, .57f, frame);
                    Box(0, .105f, .43f, .105f, .895f, .57f, frame);
                    Box(.895f, .105f, .43f, 1, .895f, .57f, frame);
                    Box(.46f, .105f, .46f, .54f, .895f, .54f, frame);
                    Box(.105f, .46f, .46f, .46f, .54f, .54f, frame);
                    Box(.54f, .46f, .46f, .895f, .54f, .54f, frame);
                    break;
                case "curtain":
                    Box(.01f, .91f, .46f, .99f, .98f, .54f, frame);
                    Box(.05f, .11f, .47f, .28f, .93f, .55f, cushion);
                    Box(.72f, .11f, .47f, .95f, .93f, .55f, cushion);
                    Box(.28f, .18f, .49f, .36f, .92f, .55f, cushion);
                    Box(.64f, .18f, .49f, .72f, .92f, .55f, cushion);
                    break;
            }
            return parts.ToArray();
        }

        internal static Rect Uv(
            BlockDefinition b,
            int tile,
            AtlasDefinition atlas,
            int width,
            int height
        )
        {
            var r = AtlasBuilder.UV(atlas, tile);
            float x = .5f / width,
                y = .5f / height;
            r = new Rect(r.x + x, r.y + y, r.width - 2 * x, r.height - 2 * y);
            if (b.decor != "rug")
                return r;
            float w = r.width / b.decorSize,
                h = r.height / b.decorSize;
            return new Rect(
                r.x + b.part % b.decorSize * w,
                r.y + (b.decorSize - 1 - b.part / b.decorSize) * h,
                w,
                h
            );
        }
    }
}
