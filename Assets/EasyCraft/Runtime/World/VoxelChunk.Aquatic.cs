using UnityEngine;
using UnityEngine.Rendering;

namespace EasyCraft
{
    public sealed partial class VoxelChunk
    {
        internal readonly System.Collections.Generic.HashSet<Vector3Int> AquaticCells =
            new System.Collections.Generic.HashSet<Vector3Int>();
        Mesh aquaticMesh;
        GameObject aquaticObject;
        public int AquaticPlantCount { get; private set; }

        void RebuildAquatic()
        {
            Release(aquaticMesh);
            aquaticMesh = AquaticMeshBuilder.Build(world, this, out int count);
            AquaticPlantCount = count;
            if (!aquaticMesh)
            {
                if (aquaticObject)
                    aquaticObject.SetActive(false);
                return;
            }
            if (!aquaticObject)
            {
                aquaticObject = new GameObject(
                    "Chunk Aquatic Plants",
                    typeof(MeshFilter),
                    typeof(MeshRenderer)
                );
                aquaticObject.transform.SetParent(transform, false);
                var renderer = aquaticObject.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = world.AquaticMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            aquaticObject.SetActive(true);
            aquaticObject.GetComponent<MeshFilter>().sharedMesh = aquaticMesh;
        }
    }
}
