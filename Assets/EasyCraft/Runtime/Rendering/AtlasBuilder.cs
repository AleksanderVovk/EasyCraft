using UnityEngine;

namespace EasyCraft
{
    /// <summary>Deterministic, editable pixel art. Indices start at the bottom left.</summary>
    public static class AtlasBuilder
    {
        public static Texture2D Build(AtlasDefinition definition)
        {
            int size = definition.tileSize;
            var texture = new Texture2D(
                definition.columns * size,
                definition.rows * size,
                TextureFormat.RGBA32,
                false
            );
            texture.name = "EasyCraft 8x8 Atlas";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[texture.width * texture.height];
            foreach (var tile in definition.tiles)
            {
                ColorUtility.TryParseHtmlString(tile.color, out Color baseColor);
                ColorUtility.TryParseHtmlString(tile.accent, out Color accent);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    uint hash = unchecked(
                        (uint)(x * 374761393 + y * 668265263 + tile.index * 1274126177)
                    );
                    hash = (hash ^ (hash >> 13)) * 1274126177u;
                    float noise = (hash & 255) / 255f;
                    Color c = Color.Lerp(baseColor, accent, noise > .8f ? .8f : noise * .28f);
                    switch (tile.pattern)
                    {
                        case "grass":
                            c = y > 5 || (y == 5 && x % 3 != 0) ? accent : c;
                            break;
                        case "bark":
                            c = x % 3 == 0 ? accent : c;
                            break;
                        case "rings":
                            c =
                                Mathf.Max(Mathf.Abs(x - 3.5f), Mathf.Abs(y - 3.5f)) % 2 < 1
                                    ? accent
                                    : c;
                            break;
                        case "planks":
                            c = y % 4 == 0 || (x + (y / 4) * 3) % 8 == 0 ? accent : c;
                            break;
                        case "brick":
                            c = y % 4 == 0 || (x + (y / 4) * 4) % 8 == 0 ? accent : c;
                            break;
                        case "ore":
                            c =
                                (x == 2 && y == 5)
                                || (x == 5 && y == 2)
                                || (x == 6 && y == 6)
                                || (x == 3 && y == 4)
                                    ? accent
                                    : c;
                            break;
                        case "leaves":
                            if (noise < .12f)
                                c.a = 0;
                            break;
                        case "glass":
                            c = x == 0 || y == 0 || x == 7 || y == 7 || x == y ? accent : baseColor;
                            break;
                        case "water":
                            c = y % 3 == 0 && (x + y) % 4 < 2 ? accent : c;
                            break;
                        case "pickaxe":
                            c =
                                y >= 5 && x >= 1 && x <= 6 ? accent
                                : x == y && y < 6 ? baseColor
                                : Color.clear;
                            break;
                        case "sword":
                            c =
                                x == y && y >= 3 ? accent
                                : x == y && y < 3 || (x + y == 6 && x >= 2 && x <= 4) ? baseColor
                                : Color.clear;
                            break;
                        case "stick":
                            c = x == y && x > 0 && x < 7 ? baseColor : Color.clear;
                            break;
                        case "apple":
                            c =
                                y == 7 && x == 4 ? accent
                                : (
                                    x >= 1
                                    && x <= 6
                                    && y >= 1
                                    && y <= 5
                                    && !(y == 1 && (x == 1 || x == 6))
                                )
                                    ? c
                                : Color.clear;
                            break;
                        case "gem":
                            c = Mathf.Abs(x - 3.5f) + Mathf.Abs(y - 3.5f) < 4 ? c : Color.clear;
                            break;
                        case "ingot":
                            c =
                                x > 0 && x < 7 && y >= 2 && y < 6
                                    ? (y == 5 ? accent : c)
                                    : Color.clear;
                            break;
                        case "face":
                            c =
                                y == 5 && (x == 2 || x == 5) || y == 2 && x >= 2 && x <= 5
                                    ? accent
                                    : c;
                            break;
                    }
                    if (tile.pixels != null && tile.pixels.Length == 8)
                    {
                        char code = tile.pixels[7 - y][x];
                        if (code == '.')
                            c = Color.clear;
                        else
                            ColorUtility.TryParseHtmlString(
                                tile.palette["0123456789ABCDEF".IndexOf(code)],
                                out c
                            );
                    }
                    int px = tile.index % definition.columns * size + x,
                        py = tile.index / definition.columns * size + y;
                    pixels[py * texture.width + px] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static Rect UV(AtlasDefinition atlas, int tile)
        {
            return new Rect(
                (float)(tile % atlas.columns) / atlas.columns,
                (float)(tile / atlas.columns) / atlas.rows,
                1f / atlas.columns,
                1f / atlas.rows
            );
        }
    }
}
