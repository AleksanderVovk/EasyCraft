using UnityEngine;

namespace EasyCraft
{
    public sealed partial class ExplorerAvatar
    {
        readonly string[] beltItems = new string[ArmorEquipment.TalismanCount];
        readonly MeshFilter[] beltMounts = new MeshFilter[ArmorEquipment.TalismanCount];

        internal bool SetTalismans(string[] ids)
        {
            if (!model || merchant)
                return false;
            bool changed = false;
            for (int i = 0; i < beltItems.Length; i++)
            {
                string id = ids != null && i < ids.Length ? ids[i] : null;
                ItemDefinition item = null;
                if (
                    !string.IsNullOrEmpty(id)
                    && content.Items.TryGetValue(id, out var found)
                    && !string.IsNullOrEmpty(found.talisman)
                )
                    item = found;
                if (item == null)
                {
                    if (beltMounts[i] && beltMounts[i].gameObject.activeSelf)
                    {
                        beltMounts[i].gameObject.SetActive(false);
                        changed = true;
                    }
                    beltItems[i] = null;
                    continue;
                }
                if (beltMounts[i] && beltItems[i] == id)
                    continue;
                beltItems[i] = id;
                changed = true;
                if (!beltMounts[i])
                {
                    var mount = new GameObject(
                        "Belt talisman " + (i + 1),
                        typeof(MeshFilter),
                        typeof(MeshRenderer)
                    );
                    mount.layer = gameObject.layer;
                    mount.transform.SetParent(model.transform, false);
                    var renderer = mount.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = itemMaterial;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (skinProperties != null)
                        renderer.SetPropertyBlock(skinProperties);
                    beltMounts[i] = mount.GetComponent<MeshFilter>();
                }
                var filter = beltMounts[i];
                var mesh = HeldMesh(item, 0);
                filter.sharedMesh = mesh;
                var slot = filter.transform;
                slot.localScale =
                    Vector3.one
                    * (.24f / (modelScale * Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y)));
                slot.localRotation = Quaternion.Euler(0, 0, (i - 1) * 9);
                var location = new Vector3((i - 1) * .245f, 1.01f, .31f);
                var local =
                    Quaternion.Inverse(modelRestRotation) * (location - standingModelPosition);
                var modelSize = model.transform.localScale;
                slot.localPosition =
                    new Vector3(local.x / modelSize.x, local.y / modelSize.y, local.z / modelSize.z)
                    - slot.localRotation * Vector3.Scale(mesh.bounds.center, slot.localScale);
                filter.gameObject.SetActive(true);
            }
            return changed;
        }
    }
}
