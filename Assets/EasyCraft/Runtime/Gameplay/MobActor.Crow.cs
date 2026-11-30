using UnityEngine;

namespace EasyCraft
{
    public sealed partial class MobActor
    {
        static readonly int[] CrowFlightRadii = { 7, 10, 14 };
        internal Vector3 CrowTerritory => birdHasPerch ? birdCenter : transform.position;

        internal void SetCrowPerch(Vector3 perch, float start)
        {
            birdHasPerch = true;
            birdCenter = birdPerch = perch;
            birdNextAction = start;
        }

        bool TryBirdPerch(int x, int z, out Vector3 perch) =>
            Definition.IsCrow
                ? MobSpawner.TryCrowPerch(world, x, z, out perch)
                : MobSpawner.TryShorePerch(world, x, z, out perch);

        bool ValidBirdSupport(BlockDefinition block) =>
            Definition.IsCrow ? block.solid && block.decayingLeaves : block.id == "sand";

        bool ChooseCrowDestination()
        {
            Vector3 origin = transform.position;
            float startAngle = Random.value * 2 * Mathf.PI;
            foreach (int radius in CrowFlightRadii)
                for (int i = 0; i < 10; i++)
                {
                    float angle = startAngle + i * (Mathf.PI / 5);
                    int x = Mathf.FloorToInt(origin.x + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(origin.z + Mathf.Sin(angle) * radius);
                    if (
                        Flat(new Vector3(x + .5f, 0, z + .5f) - birdCenter).sqrMagnitude > 18 * 18
                        || !MobSpawner.TryCrowPerch(world, x, z, out var perch)
                    )
                        continue;
                    birdPerch = perch;
                    birdCruise = CrowCruise(origin, perch);
                    return true;
                }
            return false;
        }

        float CrowCruise(Vector3 from, Vector3 to)
        {
            float height = Mathf.Max(from.y, to.y + 2.5f);
            int samples = Mathf.Max(1, Mathf.CeilToInt(Flat(to - from).magnitude / 2f));
            for (int i = 0; i <= samples; i++)
            {
                var column = Vector3.Lerp(from, to, i / (float)samples);
                height = Mathf.Max(
                    height,
                    world.Generator.Height(Mathf.FloorToInt(column.x), Mathf.FloorToInt(column.z))
                        + 11f
                );
            }
            return Mathf.Min(height, world.Content.Settings.worldHeight);
        }
    }
}
