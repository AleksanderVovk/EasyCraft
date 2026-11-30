using System.Collections.Generic;
using UnityEngine;

namespace EasyCraft
{
    public sealed class SoundService : MonoBehaviour
    {
        public int LoadedClips => clips.Count;
        SoundSettings settings;
        PlayerController player;
        readonly Dictionary<string, SoundCue> cues = new Dictionary<string, SoundCue>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        AudioSource music;
        int nextVoice;

        public void Initialize(PlayerController player)
        {
            this.player = player;
            settings = player.World.Content.Sounds;
            foreach (var cue in settings.cues)
            {
                cues.Add(cue.id, cue);
                foreach (string path in cue.clips)
                {
                    if (clips.ContainsKey(path))
                        continue;
                    var clip = Resources.Load<AudioClip>("Audio/" + path);
                    if (!clip)
                        Debug.LogWarning("EasyCraft missing sound: " + path);
                    else
                        clips.Add(path, clip);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                var obj = new GameObject("Sound Voice " + i);
                obj.transform.SetParent(transform);
                var source = obj.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2;
                source.maxDistance = 24;
                voices.Add(source);
            }
            var track = Resources.Load<AudioClip>("Audio/Generated/exploration_loop");
            if (track)
            {
                var obj = new GameObject("Exploration Music");
                obj.transform.SetParent(transform, false);
                music = obj.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.loop = true;
                music.spatialBlend = 0;
                music.clip = track;
            }
            ApplyVolumes();
            if (music)
                music.Play();
            player.ActionPerformed += OnAction;
            player.HealthChanged += OnHealthChanged;
        }

        float nextFireCheck;

        void Update()
        {
            if (!player || Time.unscaledTime < nextFireCheck)
                return;
            nextFireCheck = Time.unscaledTime + 2f;
            var world = player.World;
            var origin = Vector3Int.FloorToInt(player.transform.position);
            float closest = 25;
            Vector3? position = null;
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
            for (int y = -2; y <= 2; y++)
            {
                var cell = origin + new Vector3Int(x, y, z);
                var center = (Vector3)cell + Vector3.one * .5f;
                float distance = (player.transform.position - center).sqrMagnitude;
                if (
                    distance >= closest
                    || !world.IsLoaded(cell)
                    || world.Content.Block(world.Sample(cell)).decor != "campfire"
                )
                    continue;
                closest = distance;
                position = center;
            }
            if (position.HasValue)
            {
                Play("campfire_crackle", position);
                nextFireCheck = Time.unscaledTime + 3.8f;
            }
        }

        public void ApplyVolumes()
        {
            float volume = settings.masterVolume * player.Preferences.EffectsVolume;
            foreach (var voice in voices)
                voice.volume = volume;
            if (music)
                music.volume = player.Preferences.MusicVolume;
        }

        void OnHealthChanged(float before, float after)
        {
            if (after > before)
                Play("heal");
        }

        void OnAction(PlayerAction action)
        {
            string surface = "stone";
            if (
                !string.IsNullOrEmpty(action.Block)
                && player.World.Content.Blocks.TryGetValue(action.Block, out var block)
            )
                surface = block.sound;
            switch (action.Type)
            {
                case PlayerActionType.Swing:
                    Play("swing");
                    break;
                case PlayerActionType.DigHit:
                    Play("hit_" + surface, action.Position);
                    break;
                case PlayerActionType.Break:
                    Play("break_" + surface, action.Position);
                    break;
                case PlayerActionType.Place:
                    Play("place_" + surface, action.Position);
                    break;
                case PlayerActionType.Step:
                    Play("step_" + surface);
                    break;
                case PlayerActionType.FoodBite:
                case PlayerActionType.Eat:
                    Play("eat");
                    break;
                case PlayerActionType.Hurt:
                    Play("hurt");
                    break;
                case PlayerActionType.Jump:
                    Play("jump");
                    break;
                case PlayerActionType.Equip:
                    Play("select");
                    break;
                case PlayerActionType.MenuOpen:
                    if (player.GetComponentInParent<EasyCraftGame>().Storage?.OpenInventory == null)
                        Play("open");
                    break;
                case PlayerActionType.MenuClose:
                    if (player.GetComponentInParent<EasyCraftGame>().Storage?.OpenInventory == null)
                        Play("close");
                    break;
            }
        }

        public void Play(string id, Vector3? position = null)
        {
            if (!cues.TryGetValue(id, out var cue))
                return;
            string path = cue.clips[Random.Range(0, cue.clips.Length)];
            if (!clips.TryGetValue(path, out var clip))
                return;
            var source = voices[nextVoice++ % voices.Count];
            source.Stop();
            source.transform.position = position ?? player.transform.position;
            source.spatialBlend = position.HasValue ? .6f : 0;
            source.pitch = Random.Range(cue.pitchMin, cue.pitchMax);
            source.PlayOneShot(clip, cue.volume);
        }

        void OnDestroy()
        {
            if (!player)
                return;
            player.ActionPerformed -= OnAction;
            player.HealthChanged -= OnHealthChanged;
        }
    }
}
