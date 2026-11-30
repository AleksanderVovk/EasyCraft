namespace EasyCraft
{
    internal static class AdventureArmorShape
    {
        internal static void Eagle(ItemDefinition item, BearArmorShape.AddBox box)
        {
            for (int side = -1; side <= 1; side += 2)
            for (int feather = 0; feather < 5; feather++)
            {
                float x = side * (.30f + feather * .11f),
                    height = .52f - feather * .06f;
                box(
                    1,
                    item.armorTrimTile,
                    x - .065f,
                    1.25f - height,
                    -.35f - feather * .025f,
                    x + .065f,
                    1.29f,
                    -.28f - feather * .025f
                );
                box(
                    1,
                    item.armorTile,
                    x - .065f,
                    1.25f - height,
                    -.37f - feather * .025f,
                    x + .065f,
                    1.25f - height + .1f,
                    -.27f - feather * .025f
                );
            }
        }

        internal static void MammothHead(ItemDefinition item, BearArmorShape.AddBox box)
        {
            int fur = item.armorTile,
                ivory = item.armorDetailTile;
            box(0, fur, -.28f, 1.91f, -.21f, .28f, 2.08f, .23f);
            box(0, fur, -.20f, 1.94f, .19f, .20f, 2.12f, .35f);
            for (int i = 0; i < 3; i++)
                box(
                    0,
                    fur,
                    -.065f,
                    1.96f - i * .065f,
                    .32f + i * .012f,
                    .065f,
                    2.035f - i * .065f,
                    .42f + i * .012f
                );
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .20f;
                box(0, ivory, x - .028f, 1.90f, .29f, x + .028f, 1.97f, .43f);
                box(0, ivory, x - .025f, 1.92f, .40f, x + .025f, 2.035f, .46f);
            }
        }
    }
}
