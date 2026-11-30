namespace EasyCraft
{
    internal static class DragonArmorShape
    {
        internal static void Build(int slot, ItemDefinition item, BearArmorShape.AddBox box)
        {
            int scale = item.armorTile,
                trim = item.armorTrimTile,
                dark = item.armorDetailTile;
            if (slot == 0)
            {
                box(0, scale, -.21f, 1.965f, .12f, .21f, 2.075f, .29f);
                box(0, dark, -.17f, 1.935f, .24f, .17f, 1.982f, .31f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .28f;
                    box(0, trim, x - .047f, 1.98f, -.10f, x + .047f, 2.16f, -.005f);
                    box(
                        0,
                        trim,
                        x + side * .03f - .031f,
                        2.12f,
                        -.14f,
                        x + side * .03f + .031f,
                        2.25f,
                        -.07f
                    );
                    box(0, scale, x - .048f, 1.79f, -.12f, x + .048f, 1.98f, .12f);
                }
            }
            if (slot == 1)
            {
                for (int side = 0; side < 2; side++)
                {
                    int bone = 2 + side;
                    float x = side == 0 ? -.32f : .32f;
                    box(bone, scale, x - .12f, 1.32f, -.15f, x + .12f, 1.43f, .17f);
                    box(bone, trim, x - .035f, 1.40f, -.08f, x + .035f, 1.55f, -.01f);
                }
                for (int row = 0; row < 3; row++)
                {
                    float y = 1.02f + row * .09f;
                    box(1, scale, -.19f, y, .247f, .19f, y + .065f, .279f);
                    box(1, trim, -.035f, y, .274f, .035f, y + .06f, .294f);
                }
            }
            if (slot == 2)
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -.119f : .119f;
                    for (int row = 0; row < 3; row++)
                        box(
                            4 + side,
                            scale,
                            x - .09f,
                            .61f + row * .065f,
                            .156f,
                            x + .09f,
                            .655f + row * .065f,
                            .181f
                        );
                    box(6 + side, trim, x - .055f, .45f, .151f, x + .055f, .53f, .19f);
                }
            if (slot == 3)
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -.119f : .119f;
                    for (int claw = -1; claw <= 1; claw++)
                        box(
                            8 + side,
                            trim,
                            x + claw * .064f - .018f,
                            .035f,
                            .18f,
                            x + claw * .064f + .018f,
                            .085f,
                            .25f
                        );
                }
        }
    }
}
