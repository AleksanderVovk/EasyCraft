namespace EasyCraft
{
    /// <summary>The pelt is cut into rigid tufts that move with the underlying joints.</summary>
    internal static class BearArmorShape
    {
        internal delegate void AddBox(
            int bone,
            int tile,
            float left,
            float bottom,
            float rear,
            float right,
            float top,
            float front
        );

        internal static void Build(int slot, ItemDefinition item, bool girl, AddBox box)
        {
            int fur = item.armorTile,
                soft = item.armorTrimTile,
                dark = item.armorDetailTile;
            bool orc = item.armorStyle == "orc_leather";
            switch (slot)
            {
                case 0:
                    if (item.armorStyle == "mammoth_hide")
                    {
                        AdventureArmorShape.MammothHead(item, box);
                        break;
                    }
                    if (orc)
                        OrcHead(box, fur, soft, dark, girl);
                    else if (item.armorStyle == "wolf_hide")
                        WolfHead(box, fur, soft, dark, girl);
                    else
                        Head(box, fur, soft, dark, girl);
                    break;
                case 1:
                    Torso(box, fur, soft, dark, orc);
                    break;
                case 2:
                    Legs(box, fur, soft, dark);
                    break;
                case 3:
                    Boots(box, fur, soft, dark);
                    break;
            }
        }

        static void Head(AddBox box, int fur, int soft, int dark, bool girl)
        {
            const int head = 0;
            float offset = girl ? .016f : 0;
            // The bear's face sits above the brow, leaving the explorer's face and long hair visible.
            box(head, fur, -.280f, 1.924f, -.204f, .280f, 2.035f, .213f);
            box(head, fur, -.236f, 1.943f, .147f, .236f, 2.070f, .325f + offset);
            box(head, fur, -.203f, 1.909f, .234f, .203f, 2.009f, .340f + offset);
            box(head, soft, -.106f, 1.900f, .308f + offset, .106f, 1.987f, .402f + offset);
            box(head, soft, -.078f, 1.883f, .326f + offset, .078f, 1.930f, .390f + offset);
            box(head, dark, -.048f, 1.939f, .384f + offset, .048f, 1.984f, .428f + offset);
            box(head, dark, -.028f, 1.907f, .384f + offset, .028f, 1.922f, .404f + offset);

            for (int side = -1; side <= 1; side += 2)
            {
                float ear = side * .204f,
                    eye = side * .123f,
                    cheek = side * .247f;
                box(head, fur, ear - .059f, 2.022f, .119f, ear + .059f, 2.130f, .225f);
                box(head, fur, ear - .039f, 2.112f, .132f, ear + .041f, 2.151f, .211f);
                box(head, soft, ear - .034f, 2.063f, .220f, ear + .034f, 2.117f, .238f);
                box(
                    head,
                    dark,
                    eye - .023f,
                    1.999f,
                    .319f + offset,
                    eye + .023f,
                    2.039f,
                    .350f + offset
                );
                box(
                    head,
                    fur,
                    eye - .037f,
                    2.031f,
                    .321f + offset,
                    eye + .039f,
                    2.056f,
                    .354f + offset
                );
                box(
                    head,
                    fur,
                    cheek - .049f,
                    1.835f,
                    -.128f,
                    cheek + .049f,
                    1.971f,
                    .242f + offset
                );
                box(
                    head,
                    fur,
                    cheek - .042f,
                    side < 0 ? 1.788f : 1.815f,
                    -.113f,
                    cheek + .042f,
                    1.874f,
                    .016f
                );
                box(
                    head,
                    fur,
                    cheek - .037f,
                    side < 0 ? 1.827f : 1.795f,
                    .048f,
                    cheek + .046f,
                    1.882f,
                    .167f
                );
            }
        }

        static void WolfHead(AddBox box, int fur, int soft, int dark, bool girl)
        {
            const int head = 0;
            float front = girl ? .016f : 0;
            box(head, fur, -.282f, 1.922f, -.216f, .282f, 2.049f, .230f);
            box(head, fur, -.212f, 1.938f, .178f, .212f, 2.091f, .325f + front);
            box(head, fur, -.119f, 1.971f, .300f + front, .119f, 2.050f, .406f + front);
            box(head, soft, -.102f, 1.931f, .312f + front, .102f, 1.991f, .430f + front);
            box(head, dark, -.075f, 1.971f, .416f + front, .075f, 2.029f, .466f + front);
            for (int side = -1; side <= 1; side += 2)
            {
                float ear = side * .167f,
                    eye = side * .144f,
                    cheek = side * .237f;
                box(head, fur, ear - .060f, 2.058f, .103f, ear + .060f, 2.160f, .205f);
                box(head, fur, ear - .035f, 2.144f, .107f, ear + .035f, 2.211f, .179f);
                box(head, fur, ear - .018f, 2.194f, .110f, ear + .018f, 2.244f, .154f);
                box(head, soft, ear - .027f, 2.112f, .197f, ear + .027f, 2.174f, .220f);
                box(
                    head,
                    dark,
                    eye - .035f,
                    2.007f,
                    .317f + front,
                    eye + .035f,
                    2.040f,
                    .346f + front
                );
                box(
                    head,
                    soft,
                    cheek - .051f,
                    1.858f,
                    -.118f,
                    cheek + .051f,
                    1.965f,
                    .272f + front
                );
                box(head, fur, cheek - .038f, 1.804f, .007f, cheek + .040f, 1.898f, .162f);
                box(head, fur, cheek - .029f, 1.826f, -.149f, cheek + .033f, 1.889f, -.028f);
            }
        }

        static void OrcHead(AddBox box, int leather, int bone, int binding, bool girl)
        {
            const int head = 0;
            float front = girl ? .280f : .253f;
            box(head, leather, -.283f, 1.928f, -.213f, .283f, 2.057f, front);
            box(head, binding, -.296f, 1.900f, front - .040f, .296f, 1.962f, front + .027f);
            box(head, bone, -.049f, 1.912f, front + .019f, .049f, 1.981f, front + .041f);
            for (int side = -1; side <= 1; side += 2)
            {
                void SideBox(
                    int tile,
                    float inner,
                    float outer,
                    float bottom,
                    float top,
                    float rear,
                    float nose
                ) =>
                    box(
                        head,
                        tile,
                        side < 0 ? -outer : inner,
                        bottom,
                        rear,
                        side < 0 ? -inner : outer,
                        top,
                        nose
                    );
                SideBox(leather, .238f, .302f, 1.796f, 1.930f, -.078f, front + .008f);
                SideBox(binding, .236f, .326f, 1.972f, 2.061f, .029f, .172f);
                SideBox(bone, .290f, .386f, 2.002f, 2.079f, .050f, .155f);
                SideBox(bone, .350f, .424f, 2.049f, 2.139f, .034f, .122f);
                SideBox(bone, .389f, .443f, 2.116f, 2.202f, .017f, .087f);
                SideBox(bone, .413f, .450f, 2.185f, 2.244f, .005f, .059f);
            }
        }

        static void Torso(AddBox box, int fur, int soft, int dark, bool orc)
        {
            const int chest = 1;
            box(chest, fur, -.209f, 1.015f, .170f, .209f, 1.329f, .259f);
            box(chest, soft, -.157f, 1.241f, .231f, .157f, 1.348f, .285f);
            box(chest, soft, -.104f, 1.185f, .239f, .113f, 1.258f, .277f);
            box(chest, fur, -.183f, .949f, .179f, .183f, 1.037f, .251f);
            box(chest, dark, -.184f, .979f, .249f, .186f, 1.010f, .273f);
            box(chest, soft, .050f, .974f, .263f, .105f, 1.019f, .287f);
            for (int tuft = 0; tuft < 4; tuft++)
            {
                float x = -.176f + .090f * tuft;
                float tip = tuft % 2 == 0 ? .910f : .939f;
                box(chest, fur, x, tip, .170f, x + .059f, .974f, .242f);
            }

            for (int side = 0; side < 2; side++)
            {
                int arm = 2 + side;
                float x = side == 0 ? -.307f : .307f;
                box(arm, fur, x - .100f, 1.232f, -.140f, x + .100f, 1.412f, .160f);
                box(arm, soft, x - .077f, 1.269f, .147f, x + .077f, 1.375f, .186f);
                if (orc)
                    box(arm, soft, x - .033f, 1.402f, -.063f, x + .035f, 1.470f, .019f);
                for (int tuft = 0; tuft < 3; tuft++)
                {
                    float z = -.118f + tuft * .088f;
                    float tip = 1.177f + (tuft + side) % 3 * .019f;
                    float edge = side == 0 ? x - .111f : x + .058f;
                    box(arm, fur, edge, tip, z, edge + .053f, 1.275f, z + .070f);
                }
            }
        }

        static void Legs(AddBox box, int fur, int soft, int dark)
        {
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -.119f : .119f;
                int thigh = 4 + side,
                    shin = 6 + side;
                box(thigh, fur, x - .097f, .610f, .075f, x + .097f, .825f, .164f);
                box(thigh, dark, x - .096f, .780f, .146f, x + .096f, .813f, .179f);
                box(
                    thigh,
                    fur,
                    x - .094f,
                    side == 0 ? .556f : .578f,
                    .106f,
                    x - .027f,
                    .635f,
                    .165f
                );
                box(
                    thigh,
                    fur,
                    x + .010f,
                    side == 0 ? .577f : .548f,
                    .104f,
                    x + .087f,
                    .635f,
                    .164f
                );
                box(shin, fur, x - .084f, .281f, .093f, x + .084f, .499f, .153f);
                box(shin, soft, x - .073f, .443f, .145f, x + .073f, .522f, .180f);
                box(shin, fur, x - .070f, .253f, .105f, x - .019f, .312f, .155f);
                box(shin, fur, x + .028f, .261f, .105f, x + .075f, .307f, .150f);
            }
        }

        static void Boots(AddBox box, int fur, int soft, int dark)
        {
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -.119f : .119f;
                int shin = 6 + side,
                    foot = 8 + side;
                box(foot, dark, x - .111f, 0, -.132f, x + .111f, .045f, .200f);
                box(foot, fur, x - .105f, .035f, .036f, x + .105f, .119f, .203f);
                box(foot, fur, x - .112f, .038f, -.134f, x + .112f, .153f, .053f);
                box(shin, soft, x - .109f, .155f, -.129f, x + .109f, .227f, .139f);
                box(shin, fur, x - .096f, .137f, .092f, x - .040f, .199f, .151f);
                box(shin, fur, x + .024f, .130f, .096f, x + .077f, .194f, .151f);
                for (int claw = -1; claw <= 1; claw++)
                {
                    float toe = x + claw * .055f;
                    box(foot, soft, toe - .013f, .047f, .193f, toe + .013f, .072f, .214f);
                }
            }
        }
    }
}
