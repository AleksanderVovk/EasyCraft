using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class HandPoseChecks
    {
        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception("Hand pose check: " + message);
        }

        static void Apply(HeldItemView hand, Vector3 p, Vector3 r) =>
            typeof(HeldItemView)
                .GetMethod("ApplyPose", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(hand, new object[] { p, r, Vector3.zero, Vector2.zero });

        [MenuItem("EasyCraft/Check Tool Grips")]
        public static void Run()
        {
            var content = ContentRegistry.Load();
            foreach (var item in content.Items.Values)
            {
                if (string.IsNullOrEmpty(item.tool))
                    continue;
                var tile = Array.Find(content.Atlas.tiles, t => t.index == item.tile);
                int x = Mathf.FloorToInt(item.grip.x),
                    y = 7 - Mathf.FloorToInt(item.grip.y);
                Check(
                    x >= 0 && x < 8 && y >= 0 && y < 8 && tile.pixels[y][x] != '.',
                    "grip touches opaque handle: " + item.id
                );
                Vector3 shaft =
                    item.tool == "shovel" ? Vector3.down
                    : item.tool == "axe" ? Vector3.up
                    : item.tool == "pickaxe" ? new Vector3(1, 1, 0)
                    : new Vector3(3.5f, 5.5f, 0);
                shaft = Quaternion.Euler(item.heldRotation) * shaft.normalized;
                Check(
                    shaft.y > .97f && Mathf.Abs(shaft.x) < .08f,
                    "diagonal icon corrected to vertical handle: " + item.id
                );
                Vector3 workingDirection =
                    Quaternion.Euler(content.Animations.item.rotation)
                    * Quaternion.Euler(item.heldRotation)
                    * Vector3.right;
                Check(
                    workingDirection.z > .6f && Mathf.Abs(workingDirection.x) < .25f,
                    "working edge faces forward instead of sideways: " + item.id
                );
                // Track the upper blade/head landmark in camera space throughout the common swing.
                Vector3 landmark =
                    item.tool == "shovel" ? new Vector3(0, -4, 0) / 8
                    : item.tool == "axe" ? new Vector3(0, 4.25f, 0) / 8
                    : item.tool == "pickaxe" ? new Vector3(3, 3, 0) / 8
                    : new Vector3(3.5f, 5.5f, 0) / 8;
                Vector3 Point(float time)
                {
                    HeldItemView.Evaluate(content.Animations.swing, time, out var p, out var r);
                    return content.Animations.item.position
                        + p
                        + Quaternion.Euler(r)
                            * Quaternion.Euler(content.Animations.item.rotation)
                            * Quaternion.Euler(item.heldRotation)
                            * (landmark * content.Animations.item.scale * item.heldScale);
                }
                var rest = Point(0);
                var hit = Point(.48f);
                Check(hit.z > rest.z + .2f, "swing moves forward: " + item.id);
                Check(
                    Mathf.Abs(hit.x / hit.z) < .06f && Mathf.Abs(hit.y / hit.z) < .09f,
                    "strike landmark points near reticle: " + item.id
                );
                for (int n = 0; n <= 100; n++)
                    Check(
                        Point(n / 100f).x >= -.025f,
                        "swing does not cross left of reticle: " + item.id
                    );
            }
            Debug.Log(
                "PASS: all tool grips on opaque handle pixels, corrected shaft alignment, forward swing near reticle, no left sweep."
            );
        }

        public static void Preview(string id, float time)
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EasyCraftGame>();
            Check(game && game.Hand, "start Play first");
            var player = game.Player;
            var original = player.Inventory;
            var test = new Inventory(player.World.Content);
            test.Add(id, 1);
            test.Swap(0, player.SelectedSlot);
            game.Hand.enabled = false;
            player.SetMenu(false);
            try
            {
                typeof(PlayerController).GetProperty("Inventory").SetValue(player, test);
                typeof(HeldItemView)
                    .GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(game.Hand, null);
                HeldItemView.Evaluate(
                    player.World.Content.Animations.swing,
                    time,
                    out var p,
                    out var r
                );
                Apply(game.Hand, p, r);
                var hand = game.Hand.Grip.Find("Hand");
                Vector3 grip = hand.InverseTransformPoint(game.Hand.Model.position);
                Check(
                    Mathf.Abs(grip.x) < .501f
                        && Mathf.Abs(grip.y) < .501f
                        && Mathf.Abs(grip.z) < .501f,
                    "model grip lies inside palm at swing " + time
                );
            }
            finally
            {
                typeof(PlayerController).GetProperty("Inventory").SetValue(player, original);
            }
        }

        public static void EndPreview()
        {
            var hand = UnityEngine.Object.FindFirstObjectByType<HeldItemView>();
            if (hand)
            {
                hand.enabled = true;
                typeof(HeldItemView)
                    .GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(hand, null);
            }
        }
    }
}
