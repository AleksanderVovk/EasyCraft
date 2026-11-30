using System;
using UnityEngine;

namespace EasyCraft.Editor
{
    public static class PlayerSizeChecks
    {
        public static void RunSpeed()
        {
            var root = new GameObject("Temporary passage speed check");
            root.transform.position = new Vector3(200, 1000, 200);
            try
            {
                for (int z = -4; z < 10; z++)
                    Box(root, "Floor block", new Vector3(0, -.5f, z + .5f), new Vector3(3, 1, 1));
                var roof = new GameObject("Ceiling blocks");
                roof.transform.SetParent(root.transform, false);
                for (int z = 0; z < 4; z++)
                    Box(roof, "Ceiling block", new Vector3(0, 2.5f, z + .5f), new Vector3(3, 1, 1));
                Box(root, "Wall L", new Vector3(-1, 1, 2), new Vector3(1, 2, 10));
                Box(root, "Wall R", new Vector3(1, 1, 2), new Vector3(1, 2, 10));
                var actor = new GameObject("Capsule");
                actor.transform.SetParent(root.transform, false);
                var cc = actor.AddComponent<CharacterController>();
                PlayerController.ConfigureCollider(cc);
                foreach (float step in new[] { .08f, .13f })
                {
                    int count = step < .1f ? 100 : 65;
                    var baseline = new float[count];
                    float worst = 1;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        roof.SetActive(pass == 1);
                        Reset(actor, cc, new Vector3(0, .03f, -2));
                        for (int i = 0; i < count; i++)
                        {
                            float before = actor.transform.localPosition.z;
                            cc.Move(new Vector3(0, -.04f, step));
                            float moved = actor.transform.localPosition.z - before;
                            if (pass == 0)
                                baseline[i] = moved;
                            else if (baseline[i] > .001f)
                            {
                                worst = Mathf.Min(worst, moved / baseline[i]);
                                if (moved < baseline[i] * .98f - .0002f)
                                    throw new Exception(
                                        "Tunnel slows player at z="
                                            + before
                                            + " moved="
                                            + moved
                                            + " open="
                                            + baseline[i]
                                            + " step="
                                            + step
                                    );
                            }
                        }
                    }
                    Debug.Log("PASSAGE_SPEED_PASS step=" + step + " minimum speed ratio=" + worst);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        public static void Run()
        {
            var root = new GameObject("Temporary passage check");
            root.transform.position = new Vector3(10000, 1000, 10000);
            try
            {
                Box(root, "Floor", new Vector3(0, -.5f, 2), new Vector3(4, 1, 14));
                var roof = Box(root, "Roof", new Vector3(0, 2.5f, 2), new Vector3(3, 1, 4));
                Box(root, "Left wall", new Vector3(-1, 1, 2), new Vector3(1, 2, 8));
                Box(root, "Right wall", new Vector3(1, 1, 2), new Vector3(1, 2, 8));
                var actor = new GameObject("Capsule");
                actor.transform.SetParent(root.transform, false);
                actor.transform.localPosition = new Vector3(0, .03f, -2);
                var cc = actor.AddComponent<CharacterController>();
                PlayerController.ConfigureCollider(cc);
                Physics.SyncTransforms();
                for (int i = 0; i < 240; i++)
                    cc.Move(new Vector3(0, -.04f, .05f));
                if (actor.transform.localPosition.z < 5)
                    throw new Exception(
                        "Two-block walking passage failed: " + actor.transform.localPosition
                    );
                Reset(actor, cc, new Vector3(0, .03f, -2));
                for (int i = 0; i < 70; i++)
                    cc.Move(new Vector3(0, -.04f, .18f));
                if (actor.transform.localPosition.z < 5)
                    throw new Exception("Two-block running passage failed");
                Reset(actor, cc, new Vector3(0, .02f, 2));
                cc.Move(Vector3.up * .5f);
                if (actor.transform.localPosition.y + PlayerController.CollisionHeight > 2.025f)
                    throw new Exception("Ceiling penetration");
                roof.transform.localPosition = new Vector3(0, 1.5f, 2);
                Reset(actor, cc, new Vector3(0, .03f, -2));
                Physics.SyncTransforms();
                for (int i = 0; i < 240; i++)
                    cc.Move(new Vector3(0, -.04f, .05f));
                if (actor.transform.localPosition.z > 0)
                    throw new Exception("One-block passage should block player");
                Debug.Log(
                    "PLAYER_SIZE_PASS walk/run through 1x2 tunnel; one-block tunnel blocked; ceiling stops jump"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void Reset(GameObject actor, CharacterController cc, Vector3 p)
        {
            cc.enabled = false;
            actor.transform.localPosition = p;
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        static GameObject Box(GameObject root, string name, Vector3 p, Vector3 size)
        {
            var o = new GameObject(name);
            o.transform.SetParent(root.transform, false);
            o.transform.localPosition = p;
            o.AddComponent<BoxCollider>().size = size;
            return o;
        }
    }
}
