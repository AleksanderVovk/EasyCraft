using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EasyCraft.Editor
{
    public static class UpgradeChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception("Upgrade check: " + message);
        }

        [MenuItem("EasyCraft/Check Models and Animations")]
        public static void Models()
        {
            var c = ContentRegistry.Load();
            var atlas = AtlasBuilder.Build(c.Atlas);
            int models = 0;
            try
            {
                foreach (var item in c.Items.Values)
                {
                    if (!string.IsNullOrEmpty(item.placeBlock))
                        continue;
                    var mesh = ItemMeshBuilder.Extrude(
                        atlas,
                        c.Atlas,
                        item,
                        c.Animations.pixelDepth
                    );
                    Check(
                        mesh.vertexCount > 0 && mesh.bounds.size.z > .01f,
                        "item has real depth: " + item.id
                    );
                    CheckClosed(mesh);
                    CheckPose(mesh, item, c.Animations);
                    models++;
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                foreach (var motion in new[] { c.Animations.swing, c.Animations.place })
                {
                    HeldItemView.Evaluate(motion, 0, out var p0, out var r0);
                    HeldItemView.Evaluate(motion, 1, out var p1, out var r1);
                    Check(
                        p0.sqrMagnitude < .0001f
                            && r0.sqrMagnitude < .0001f
                            && p1.sqrMagnitude < .0001f
                            && r1.sqrMagnitude < .0001f,
                        "motion returns to rest"
                    );
                    HeldItemView.Evaluate(motion, .45f, out var pm, out _);
                    Check(pm.magnitude > .05f, "motion has displacement");
                }
                foreach (var cue in c.Sounds.cues)
                foreach (var path in cue.clips)
                {
                    var clip = Resources.Load<AudioClip>("Audio/" + path);
                    Check(clip && clip.length > 0, "sound exists: " + path);
                }
                var generator = new TerrainGenerator(c, c.Settings.seed);
                int hollow = 0,
                    solid = 0,
                    mouths = 0;
                for (int x = -64; x < 64; x += 2)
                for (int z = -64; z < 64; z += 2)
                {
                    int h = generator.Height(x, z);
                    if (h > c.Settings.seaLevel + 3 && generator.Sample(x, h, z) == 0)
                        mouths++;
                    for (int y = 5; y < h - 5; y += 3)
                    {
                        if (generator.Sample(x, y, z) == 0)
                            hollow++;
                        else
                            solid++;
                    }
                }
                float ratio = (float)hollow / (hollow + solid);
                Check(
                    ratio > .015f && ratio < .5f && mouths > 0,
                    "connected caves and surface entrances"
                );
                Debug.Log(
                    $"Upgrade models checks PASSED: {models} closed extruded models; animation endpoints/frustum; all sound files; cave density {ratio:P1}, entrance columns {mouths}."
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(atlas);
            }
        }

        static void CheckPose(Mesh mesh, ItemDefinition item, AnimationSettings settings)
        {
            foreach (var motion in new[] { settings.swing, settings.place })
                for (int step = 0; step <= 20; step++)
                {
                    HeldItemView.Evaluate(motion, step / 20f, out var p, out var r);
                    foreach (var v in mesh.vertices)
                    {
                        Vector3 cameraPoint =
                            settings.item.position
                            + p
                            + Quaternion.Euler(r)
                                * Quaternion.Euler(settings.item.rotation)
                                * Quaternion.Euler(item.heldRotation)
                                * (v * settings.item.scale * item.heldScale);
                        Check(
                            cameraPoint.z > .03f,
                            "animation must stay in front of camera: " + item.id
                        );
                        if (step == 0)
                        {
                            float yLimit = cameraPoint.z * Mathf.Tan(65 * Mathf.Deg2Rad * .5f);
                            Check(
                                Mathf.Abs(cameraPoint.x) < yLimit * 16 / 9
                                    && Mathf.Abs(cameraPoint.y) < yLimit,
                                "rest model fits the view: " + item.id
                            );
                        }
                    }
                }
        }

        static void CheckClosed(Mesh mesh)
        {
            var positions = mesh.vertices;
            var triangles = mesh.triangles;
            var edges = new Dictionary<string, int>();
            string Point(int i)
            {
                var p = positions[i];
                return Mathf.RoundToInt(p.x * 10000)
                    + ","
                    + Mathf.RoundToInt(p.y * 10000)
                    + ","
                    + Mathf.RoundToInt(p.z * 10000);
            }
            void Edge(int a, int b)
            {
                string p = Point(a),
                    q = Point(b);
                string key = string.CompareOrdinal(p, q) < 0 ? p + "/" + q : q + "/" + p;
                if (!edges.TryGetValue(key, out int count))
                    count = 0;
                edges[key] = count + 1;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Edge(triangles[i], triangles[i + 1]);
                Edge(triangles[i + 1], triangles[i + 2]);
                Edge(triangles[i + 2], triangles[i]);
            }
            Check(
                edges.Values.All(count => count == 2),
                "model has no open or duplicate edges: " + mesh.name
            );
        }

        public static string PlayerClearance()
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(game && game.Player, "game running");
            var player = game.Player;
            player.SetMenu(true);
            var controller = player.GetComponent<CharacterController>();
            Vector3 original = player.transform.position,
                origin = new Vector3(
                    original.x,
                    game.World.Content.Settings.worldHeight + 8,
                    original.z
                );
            var test = new GameObject("Temporary clearance checks");
            void Box(string name, Vector3 center, Vector3 size)
            {
                var box = new GameObject(name).AddComponent<BoxCollider>();
                box.transform.SetParent(test.transform);
                box.transform.position = origin + center;
                box.size = size;
            }
            try
            {
                Box("floor", new Vector3(2, -.5f, 0), new Vector3(14, 1, 4));
                Box("two-block ceiling", new Vector3(2, 2.5f, 0), new Vector3(14, 1, 4));
                Box("one-block opening", new Vector3(5, 1.5f, 0), new Vector3(3, 1, 4));
                Physics.SyncTransforms();
                controller.enabled = false;
                player.transform.position = origin + Vector3.up * .025f;
                controller.enabled = true;
                for (int i = 0; i < 55; i++)
                    controller.Move(new Vector3(.05f, -.03f, 0));
                float passed = player.transform.position.x - origin.x;
                Check(passed > 2.5f, "walk beneath a two-block ceiling");
                for (int i = 0; i < 60; i++)
                    controller.Move(new Vector3(.05f, -.03f, 0));
                float blocked = player.transform.position.x - origin.x;
                Check(blocked < 3.5f, "cannot walk through a one-block opening");
                Check(
                    game.Hand.HandCamera.GetUniversalAdditionalCameraData().clearDepth,
                    "weapon overlay clears depth"
                );
                return $"PASS: 2-block tunnel ({passed:F2}m), 1-block tunnel blocked ({blocked:F2}m), hand overlay depth.";
            }
            finally
            {
                controller.enabled = false;
                player.transform.position = original;
                controller.enabled = true;
                UnityEngine.Object.Destroy(test);
                Physics.SyncTransforms();
            }
        }
    }
}
