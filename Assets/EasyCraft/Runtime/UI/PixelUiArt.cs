using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    /// <summary>Code-native pixel sprites and screen effects.</summary>
    public sealed class PixelUiArt
    {
        readonly List<Sprite> sprites = new List<Sprite>();
        readonly List<Texture2D> textures = new List<Texture2D>();
        public Sprite Panel { get; }
        public Sprite Slot { get; }
        public Sprite Button { get; }
        public Sprite DarkPanel { get; }
        public Sprite Heart { get; }
        public Sprite HalfHeart { get; }
        public Sprite EmptyHeart { get; }
        public Sprite AirBubble { get; }
        public Sprite EmptyAirBubble { get; }
        public Sprite Flame { get; }
        public Sprite Gear { get; }
        public Sprite HorseHead { get; }
        public Sprite DirectionArrow { get; }
        public Sprite HorseSmile { get; }
        public Sprite HealthVignette { get; }

        public PixelUiArt()
        {
            Panel = Frame(
                new Color32(190, 181, 156, 255),
                new Color32(242, 226, 185, 255),
                new Color32(101, 91, 74, 255)
            );
            Slot = Frame(
                new Color32(104, 107, 94, 255),
                new Color32(65, 72, 65, 255),
                new Color32(222, 210, 174, 255)
            );
            Button = Frame(
                new Color32(87, 116, 99, 255),
                new Color32(162, 183, 130, 255),
                new Color32(47, 65, 57, 255)
            );
            DarkPanel = Frame(
                new Color32(35, 40, 44, 250),
                new Color32(105, 112, 100, 255),
                new Color32(19, 22, 27, 255)
            );
            Heart = MakeHeart(2);
            HalfHeart = MakeHeart(1);
            EmptyHeart = MakeHeart(0);
            AirBubble = MakeAirBubble(true);
            EmptyAirBubble = MakeAirBubble(false);
            string[] flame =
            {
                "...1....",
                "...11...",
                "..121...",
                ".11211..",
                ".122211.",
                "1223321.",
                "0122210.",
                ".01110..",
            };
            var pixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                char p = flame[7 - y][x];
                pixels[x + y * 8] =
                    p == '.' ? Color.clear
                    : p == '0' ? (Color)new Color32(65, 37, 29, 255)
                    : p == '1' ? (Color)new Color32(222, 87, 32, 255)
                    : p == '2' ? (Color)new Color32(255, 169, 53, 255)
                    : new Color32(255, 233, 146, 255);
            }
            Flame = MakeSprite(pixels, false);
            string[] gear =
            {
                "...22...",
                "2.1221.2",
                "22222222",
                ".22..22.",
                ".22..22.",
                "22222222",
                "2.1221.2",
                "...22...",
            };
            var gearPixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                char pixel = gear[7 - y][x];
                gearPixels[x + y * 8] =
                    pixel == '2' ? new Color32(248, 227, 170, 255)
                    : pixel == '1' ? new Color32(169, 151, 109, 255)
                    : Color.clear;
            }
            Gear = MakeSprite(gearPixels, false);
            HorseHead = MakeSymbol(
                new[]
                {
                    "..0..0..",
                    "..00000.",
                    ".022220.",
                    "0231200.",
                    "0233220.",
                    "022220..",
                    ".0220...",
                    ".00000..",
                }
            );
            DirectionArrow = MakeSymbol(
                new[]
                {
                    "...00...",
                    "..0220..",
                    ".022220.",
                    "02222220",
                    "00022000",
                    "..0220..",
                    "..0220..",
                    "..0000..",
                }
            );
            HorseSmile = MakeSymbol(
                new[]
                {
                    "..0000..",
                    ".022220.",
                    "02222220",
                    "02022020",
                    "02222220",
                    "02022020",
                    ".020020.",
                    "..0000..",
                }
            );
            HealthVignette = MakeHealthVignette();
        }

        Sprite MakeSymbol(string[] rows)
        {
            Color32 outline = new Color32(32, 26, 29, 255),
                highlight = new Color32(245, 222, 165, 255);
            Color32 accent = new Color32(255, 244, 202, 255),
                shadow = new Color32(189, 147, 89, 255);
            var pixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                pixels[x + y * 8] = rows[7 - y][x] switch
                {
                    '0' => outline,
                    '1' => shadow,
                    '2' => highlight,
                    '3' => accent,
                    _ => Color.clear,
                };
            return MakeSprite(pixels, false);
        }

        Sprite MakeHealthVignette()
        {
            const int size = 48;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size * 2 - 1,
                    v = (y + .5f) / size * 2 - 1;
                float edge = Mathf.SmoothStep(
                    0,
                    1,
                    Mathf.InverseLerp(.22f, 1.08f, Mathf.Sqrt(u * u + v * v))
                );
                pixels[x + y * size] = new Color32(
                    255,
                    255,
                    255,
                    (byte)Mathf.RoundToInt(255 * (.035f + .965f * edge))
                );
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Health flash vignette",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            textures.Add(texture);
            var sprite = Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                Vector2.one * .5f,
                100,
                0,
                SpriteMeshType.FullRect
            );
            sprites.Add(sprite);
            return sprite;
        }

        Sprite Frame(Color fill, Color highlight, Color shadow)
        {
            var pixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                Color color = fill;
                if (x == 0 || x == 7 || y == 0 || y == 7)
                    color = new Color32(24, 27, 30, 255);
                else if (x == 1 || y == 6)
                    color = highlight;
                else if (x == 6 || y == 1)
                    color = shadow;
                else if ((x + y) % 5 == 0)
                    color = Color.Lerp(fill, highlight, .08f);
                pixels[x + y * 8] = color;
            }
            return MakeSprite(pixels, true);
        }

        Sprite MakeAirBubble(bool full)
        {
            string[] rows =
            {
                "..0000..",
                ".012220.",
                "01333220",
                "02333320",
                "02333320",
                "02233220",
                ".022220.",
                "..0000..",
            };
            var colors = new Color32[]
            {
                new Color32(24, 45, 64, 255),
                new Color32(238, 254, 255, 255),
                new Color32(75, 174, 216, 255),
                new Color32(130, 222, 245, 255),
            };
            var pixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                char p = rows[7 - y][x];
                if (p == '.')
                    continue;
                pixels[x + y * 8] =
                    full || p == '0' ? colors[p - '0'] : new Color32(38, 68, 87, 160);
            }
            return MakeSprite(pixels, false);
        }

        Sprite MakeHeart(int fill)
        {
            string[] rows =
            {
                ".00.00..",
                "0120120.",
                "1222220.",
                "0222220.",
                ".02220..",
                "..020...",
                "...0....",
                "........",
            };
            var pixels = new Color[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                char p = rows[7 - y][x];
                Color c = Color.clear;
                if (p == '0')
                    c = new Color32(24, 27, 30, 255);
                else if (p != '.')
                    c =
                        fill == 2 || fill == 1 && x < 3
                            ? p == '1'
                                ? new Color32(255, 188, 125, 255)
                                : new Color32(193, 66, 57, 255)
                            : new Color32(76, 65, 61, 255);
                pixels[x + y * 8] = c;
            }
            return MakeSprite(pixels, false);
        }

        Sprite MakeSprite(Color[] pixels, bool sliced)
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "EasyCraft UI pixels",
            };
            texture.SetPixels(pixels);
            texture.Apply();
            textures.Add(texture);
            var sprite = Sprite.Create(
                texture,
                new Rect(0, 0, 8, 8),
                Vector2.one * .5f,
                100,
                0,
                SpriteMeshType.FullRect,
                sliced ? Vector4.one * 2 : Vector4.zero
            );
            sprites.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            foreach (var sprite in sprites)
                Object.Destroy(sprite);
            foreach (var texture in textures)
                Object.Destroy(texture);
        }
    }
}
