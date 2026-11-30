namespace EasyCraft
{
    internal static class CrabArmorShape
    {
        internal static void Build(int slot, ItemDefinition item, BearArmorShape.AddBox box)
        {
            int shell = item.armorTile,
                cream = item.armorTrimTile,
                dark = item.armorDetailTile;
            if (slot == 0)
            {
                box(0, shell, -.26f, 1.96f, -.18f, .26f, 2.07f, .21f);
                box(0, shell, -.19f, 2.05f, -.12f, .19f, 2.12f, .16f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .18f;
                    box(0, cream, x - .03f, 2.07f, .12f, x + .03f, 2.23f, .18f);
                    box(0, dark, x - .055f, 2.19f, .12f, x + .055f, 2.26f, .22f);
                    box(0, cream, x - .019f, 2.21f, .218f, x + .019f, 2.245f, .229f);
                }
            }
            if (slot == 1)
            {
                box(1, shell, -.21f, 1.03f, .25f, .21f, 1.32f, .30f);
                box(1, shell, -.15f, 1.09f, .29f, .15f, 1.27f, .33f);
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -.34f : .34f;
                    int bone = 2 + side;
                    box(bone, shell, x - .13f, 1.30f, -.13f, x + .13f, 1.43f, .14f);
                    box(bone, cream, x - .12f, 1.42f, -.04f, x - .045f, 1.54f, .12f);
                    box(bone, shell, x + .045f, 1.42f, -.04f, x + .12f, 1.54f, .12f);
                }
            }
            if (slot == 2)
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -.119f : .119f;
                    for (int row = 0; row < 3; row++)
                        box(
                            4 + side,
                            shell,
                            x - .096f,
                            .61f + row * .065f,
                            .15f,
                            x + .096f,
                            .655f + row * .065f,
                            .19f
                        );
                    box(6 + side, cream, x - .065f, .44f, .15f, x + .065f, .53f, .185f);
                }
            if (slot == 3)
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -.119f : .119f;
                    box(8 + side, shell, x - .12f, .04f, .10f, x + .12f, .15f, .23f);
                    box(8 + side, cream, x - .11f, .02f, .17f, x - .025f, .085f, .27f);
                    box(8 + side, cream, x + .025f, .02f, .17f, x + .11f, .085f, .27f);
                }
        }
    }
}
