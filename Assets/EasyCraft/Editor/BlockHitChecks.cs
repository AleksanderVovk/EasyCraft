using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class BlockHitChecks
    {
        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Block hit check: " + message);
        }

        [MenuItem("EasyCraft/Check Block Hit Reaction")]
        public static void Run()
        {
            var c = ContentRegistry.Load();
            foreach (
                var normal in new[]
                {
                    Vector3.right,
                    Vector3.left,
                    Vector3.up,
                    Vector3.down,
                    Vector3.forward,
                    Vector3.back,
                }
            )
                for (int i = 0; i <= 100; i++)
                {
                    BlockHitReaction.Evaluate(
                        c.Animations.hitReaction,
                        normal,
                        Vector3.right,
                        i / 100f,
                        out var scale,
                        out var rotation,
                        out var offset
                    );
                    Check(
                        scale.x > .8f
                            && scale.y > .8f
                            && scale.z > .8f
                            && scale.x < 1.2f
                            && scale.y < 1.2f
                            && scale.z < 1.2f,
                        "bounded squash"
                    );
                    Check(
                        offset.magnitude < .061f
                            && Quaternion.Angle(rotation, Quaternion.identity) < 12.01f,
                        "bounded impulse"
                    );
                    if (i == 0 || i == 100)
                        Check(
                            (scale - Vector3.one).sqrMagnitude < 1e-8f
                                && offset.sqrMagnitude < 1e-8f
                                && Quaternion.Angle(rotation, Quaternion.identity) < .001f,
                            "exact rest endpoints"
                        );
                }
            var shader = Resources.Load<Shader>("VoxelAtlas");
            Check(shader && !ShaderUtil.ShaderHasError(shader), "voxel shader compiles");
            Debug.Log(
                "PASS: block hit shader compiles; six directions, bounded impulse and rest endpoints."
            );
        }

        [MenuItem("EasyCraft/Check Block Hit In Play Mode")]
        public static void RunPlay()
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(game && game.Player, "start Play first");
            var player = game.Player;
            var world = game.World;
            var reaction = game.BlockReaction;
            bool menu = player.MenuOpen;
            player.SetMenu(false);
            Vector3Int cell = Vector3Int.FloorToInt(player.transform.position - Vector3.up * .2f);
            while (
                cell.y > 1
                && (
                    !world.Content.Block(world.Sample(cell)).solid
                    || world.Content.Block(world.Sample(cell)).hardness < 0
                )
            )
                cell.y--;
            Check(world.TryGetChunk(world.ChunkAt(cell), out var chunk), "test cell loaded");
            var render = chunk.GetComponent<MeshFilter>().sharedMesh;
            var collision = chunk.GetComponent<MeshCollider>().sharedMesh;
            int objects = UnityEngine
                .Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Length;
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            try
            {
                var centers = new List<Vector4>();
                render.GetUVs(1, centers);
                Check(
                    centers.Count == render.vertexCount && centers.Count > 0,
                    "all terrain vertices have block anchors"
                );
                var vertices = render.vertices;
                for (int i = 0; i < centers.Count; i++)
                {
                    Vector3 center = centers[i];
                    Vector3 v = chunk.transform.TransformPoint(vertices[i]);
                    Check(
                        centers[i].w == 1
                            && Mathf.Abs(v.x - center.x) < .501f
                            && Mathf.Abs(v.y - center.y) < .501f
                            && Mathf.Abs(v.z - center.z) < .501f,
                        "world anchors match their own voxel, including chunk offset"
                    );
                }
                for (int i = 0; i < 1000; i++)
                    reaction.Hit(cell);
                Check(reaction.Active && reaction.Cell == cell, "hit activates exactly one cell");
                typeof(BlockHitReaction)
                    .GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(reaction, new object[] { .2f });
                Check((reaction.Scale - Vector3.one).sqrMagnitude > .0001f, "hit actually deforms");
                var overlay = new GameObject("Hit overlay check").transform;
                try
                {
                    reaction.ApplyOverlay(overlay, cell, 1.006f);
                    Check(
                        (
                            overlay.position - ((Vector3)cell + Vector3.one * .5f + reaction.Offset)
                        ).sqrMagnitude < 1e-8f
                            && Quaternion.Angle(overlay.rotation, reaction.Rotation) < .001f,
                        "cracks follow animated block"
                    );
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(overlay.gameObject);
                }
                Check(
                    render == chunk.GetComponent<MeshFilter>().sharedMesh
                        && collision == chunk.GetComponent<MeshCollider>().sharedMesh,
                    "1000 hits do not rebuild geometry or collision"
                );
                Check(
                    meshes == Resources.FindObjectsOfTypeAll<Mesh>().Length
                        && objects
                            == UnityEngine
                                .Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                                .Length,
                    "1000 hits do not allocate scene objects or meshes"
                );
                player.SetMenu(true);
                Check(
                    !reaction.Active && Shader.GetGlobalVector("_EasyCraftBlockHit").w == 0,
                    "menu clears shader target"
                );
                player.SetMenu(false);
                reaction.Hit(cell);
                // Invoke the exact subscribed invalidation path without editing the player's world.
                typeof(BlockHitReaction)
                    .GetMethod("OnBlockChanged", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(reaction, new object[] { cell, "air" });
                Check(!reaction.Active, "destroy/change invalidates reaction");
                reaction.Hit(cell);
                reaction.enabled = false;
                Check(!reaction.Active, "disable clears global state");
                reaction.enabled = true;
                Debug.Log(
                    "PASS: world-space voxel anchors; 1000 hits, zero new meshes/objects or collider rebuilds; crack alignment; menu/change/disable cleanup."
                );
            }
            finally
            {
                reaction.ResetReaction();
                reaction.enabled = true;
                player.SetMenu(menu);
            }
        }
    }
}
