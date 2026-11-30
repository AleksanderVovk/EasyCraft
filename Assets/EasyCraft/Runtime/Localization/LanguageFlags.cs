using UnityEngine;

namespace EasyCraft
{
    internal static class LanguageFlags
    {
        internal static Texture2D Build(string code)
        {
            const int width = 30,
                height = 20;
            var pixels = new Color32[width * height];
            Color32 white = new Color32(250, 249, 240, 255),
                red = new Color32(207, 41, 53, 255),
                blue = new Color32(38, 67, 139, 255);
            var star = new Vector2[10];
            for (int i = 0; i < star.Length; i++)
            {
                float angle = i * Mathf.PI / 5;
                float r = i % 2 == 0 ? 3.25f : 1.35f;
                star[i] = new Vector2(20.5f + Mathf.Cos(angle) * r, 10 + Mathf.Sin(angle) * r);
            }
            bool InStar(Vector2 p)
            {
                bool inside = false;
                for (int i = 0, j = star.Length - 1; i < star.Length; j = i++)
                    if (
                        (star[i].y > p.y) != (star[j].y > p.y)
                        && p.x
                            < (star[j].x - star[i].x) * (p.y - star[i].y) / (star[j].y - star[i].y)
                                + star[i].x
                    )
                        inside = !inside;
                return inside;
            }
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color32 c = white;
                if (code == "ru")
                    c =
                        y >= 14 ? white
                        : y >= 7 ? blue
                        : red;
                else if (code == "en")
                {
                    c = blue;
                    float dx = x - 14.5f,
                        dy = y - 9.5f;
                    float diagonal = Mathf.Min(
                        Mathf.Abs(dy - dx * 2f / 3),
                        Mathf.Abs(dy + dx * 2f / 3)
                    );
                    if (diagonal < 2.1f)
                        c = white;
                    if (diagonal < .8f)
                        c = red;
                    if (Mathf.Abs(dx) < 4f || Mathf.Abs(dy) < 3.4f)
                        c = white;
                    if (Mathf.Abs(dx) < 2f || Mathf.Abs(dy) < 1.8f)
                        c = red;
                }
                else
                {
                    c = red;
                    var p = new Vector2(x + .5f, y + .5f);
                    if ((p - new Vector2(12.5f, 10)).sqrMagnitude < 5.8f * 5.8f)
                        c = white;
                    if ((p - new Vector2(14.5f, 10)).sqrMagnitude < 4.65f * 4.65f)
                        c = red;
                    if (InStar(p))
                        c = white;
                }
                pixels[x + y * width] = c;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Language flag " + code,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
