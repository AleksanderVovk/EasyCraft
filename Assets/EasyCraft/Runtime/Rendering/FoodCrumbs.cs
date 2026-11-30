using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    internal sealed class FoodCrumbs : MonoBehaviour
    {
        readonly Dictionary<string, Color32[]> palettes = new Dictionary<string, Color32[]>();
        PlayerController player;
        HeldItemView hand;
        ParticleSystem overlay,
            world;
        Material material;

        internal void Initialize(PlayerController owner, HeldItemView held)
        {
            player = owner;
            hand = held;
            player.ActionPerformed += OnAction;
        }

        void OnAction(PlayerAction action)
        {
            if (
                (action.Type != PlayerActionType.FoodBite && action.Type != PlayerActionType.Eat)
                || string.IsNullOrEmpty(action.Item)
                || !player.World.Content.Items.TryGetValue(action.Item, out var item)
            )
                return;
            var colors = Palette(item);
            if (colors.Length == 0)
                return;
            bool firstPerson = hand.HandCamera.isActiveAndEnabled;
            ParticleSystem system;
            if (firstPerson)
            {
                if (!overlay)
                    overlay = Create(true);
                system = overlay;
            }
            else
            {
                if (!world)
                    world = Create(false);
                system = world;
            }
            if (!system.isPlaying)
                system.Play(false);
            var camera = player.View.transform;
            Vector3 position = firstPerson
                ? camera.InverseTransformPoint(hand.Model.position)
                    + new Vector3(-.018f, .065f, .01f)
                : player.transform.position + Vector3.up * 1.44f + player.transform.forward * .26f;
            if (firstPerson)
            {
                position.x = Mathf.Clamp(position.x, .035f, .31f);
                position.y = Mathf.Clamp(position.y, -.24f, .02f);
                position.z = Mathf.Clamp(position.z, .42f, .9f);
            }
            for (int i = 0; i < 7; i++)
            {
                Vector3 velocity = new Vector3(
                    Random.Range(-.8f, .8f),
                    Random.Range(.35f, 1.10f),
                    Random.Range(.22f, .67f)
                );
                var particle = new ParticleSystem.EmitParams
                {
                    position = position + Random.insideUnitSphere * .025f,
                    velocity = firstPerson
                        ? velocity
                        : player.transform.TransformDirection(velocity),
                    startColor = colors[Random.Range(0, colors.Length)],
                    startLifetime = Random.Range(.19f, .33f),
                    startSize = Random.Range(.025f, .048f) * (firstPerson ? 1 : 1.25f),
                    rotation = Random.Range(-180f, 180f),
                };
                system.Emit(particle, 1);
            }
        }

        ParticleSystem Create(bool firstPerson)
        {
            if (!material)
                material = new Material(Resources.Load<Shader>("HeldItem"));
            var child = new GameObject(firstPerson ? "Hand food crumbs" : "World food crumbs");
            child.SetActive(false);
            child.transform.SetParent(
                firstPerson
                    ? player.View.transform
                    : player.GetComponentInParent<EasyCraftGame>().transform,
                false
            );
            child.layer = firstPerson ? HeldItemView.ViewLayer : 0;
            var system = child.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.maxParticles = 32;
            main.gravityModifier = .57f;
            main.simulationSpace = firstPerson
                ? ParticleSystemSimulationSpace.Local
                : ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            child.SetActive(true);
            return system;
        }

        Color32[] Palette(ItemDefinition item)
        {
            if (palettes.TryGetValue(item.id, out var existing))
                return existing;
            var map = player.World.AtlasTexture;
            int columns = player.World.Content.Atlas.columns;
            var pixels = map.GetPixels(item.tile % columns * 8, item.tile / columns * 8, 8, 8);
            var colors = new List<Color32>();
            foreach (var pixel in pixels)
                if (pixel.a > .5f && Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) > .27f)
                    colors.Add(pixel);
            var palette = colors.ToArray();
            palettes.Add(item.id, palette);
            return palette;
        }

        void OnDestroy()
        {
            if (player)
                player.ActionPerformed -= OnAction;
            if (overlay)
                Destroy(overlay.gameObject);
            if (world)
                Destroy(world.gameObject);
            if (material)
                Destroy(material);
        }
    }
}
