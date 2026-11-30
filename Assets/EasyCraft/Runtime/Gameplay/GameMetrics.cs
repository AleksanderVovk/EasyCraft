using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace EasyCraft
{
    /// <summary>Optional first-party telemetry. Game startup and input never wait for a request.</summary>
    public sealed class GameMetrics : MonoBehaviour
    {
        const int BatchSize = 16,
            QueueSize = 64;
        const float FlushInterval = 8,
            HeartbeatInterval = 30;
        static readonly Regex ValidVersion = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9.+_-]{0,31}$");

        [Serializable]
        sealed class Profile
        {
            public bool enabled,
                requirePermission = true;
            public string endpoint;
        }

        [Serializable]
        sealed class Configuration
        {
            public string webPlatform;
            public Profile googlePlay,
                crazyGames,
                yandexGames,
                development;
        }

        [Serializable]
        sealed class Metric
        {
            public int seq;
            public string name,
                mode;
            public int activeSeconds,
                durationMs;
        }

        [Serializable]
        sealed class Batch
        {
            public int schema = 1;
            public string platform,
                version,
                session;
            public Metric[] events;
        }

        internal static GameMetrics Current { get; private set; }
        static bool? collectionPermission;
        readonly List<Metric> queue = new List<Metric>(QueueSize);
        string channel,
            endpoint,
            buildVersion,
            session;
        string mode = "none";
        int sequence;
        float nextFlush,
            activeSeconds;
        float retryDelay = FlushInterval;
        bool requiresPermission,
            paused;
        UnityWebRequest inFlight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Current = null;
            collectionPermission = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Configure()
        {
            var asset = Resources.Load<TextAsset>("EasyCraftTelemetry");
            if (!asset)
                return;
            Configuration config;
            try
            {
                config = JsonUtility.FromJson<Configuration>(asset.text);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("EasyCraft: invalid telemetry configuration.");
                return;
            }
            if (config == null)
                return;

            Profile profile = null;
            string platform = null;
#if UNITY_EDITOR
            profile = config.development;
            platform = "development";
#elif UNITY_ANDROID
            profile = config.googlePlay;
            platform = "google_play";
#elif UNITY_WEBGL
            if (config.webPlatform == "crazygames")
            {
                profile = config.crazyGames;
                platform = "crazygames";
            }
            else if (config.webPlatform == "yandex_games")
            {
                profile = config.yandexGames;
                platform = "yandex_games";
            }
#endif
            if (profile == null || !profile.enabled)
                return;
            if (
                !Uri.TryCreate(profile.endpoint, UriKind.Absolute, out var uri)
                || (
                    uri.Scheme != Uri.UriSchemeHttps
                    && !(
                        platform == "development"
                        && uri.IsLoopback
                        && uri.Scheme == Uri.UriSchemeHttp
                    )
                )
                || uri.AbsolutePath != "/api/v1/events"
                || !string.IsNullOrEmpty(uri.UserInfo + uri.Query + uri.Fragment)
            )
            {
                Debug.LogWarning(
                    "EasyCraft: telemetry endpoint must be HTTPS and end in /api/v1/events."
                );
                return;
            }

            var owner = new GameObject("EasyCraft Metrics");
            DontDestroyOnLoad(owner);
            var metrics = owner.AddComponent<GameMetrics>();
            Current = metrics;
            metrics.endpoint = uri.AbsoluteUri;
            metrics.channel = platform;
            metrics.buildVersion = ValidVersion.IsMatch(Application.version)
                ? Application.version
                : "unknown";
            metrics.requiresPermission = profile.requirePermission;
            if (collectionPermission ?? !metrics.requiresPermission)
                metrics.OpenSession();
        }

        // Call from the platform consent integration if requirePermission is enabled.
        public static void SetCollectionAllowed(bool allowed)
        {
            collectionPermission = allowed;
            if (!Current)
                return;
            if (allowed)
                Current.OpenSession();
            else
                Current.CloseSession();
        }

        void OpenSession()
        {
            if (session != null)
                return;
            session = Guid.NewGuid().ToString("N");
            sequence = 0;
            retryDelay = FlushInterval;
            nextFlush = Time.realtimeSinceStartup + 1;
            Record("game_open", "none");
            if (mode != "none")
                Record("gameplay_start", mode);
        }

        void CloseSession()
        {
            session = null;
            activeSeconds = 0;
            queue.Clear();
            inFlight?.Abort();
        }

        internal void WorldLoading(bool online) => Record("world_loading", Mode(online));

        internal void WorldReady(bool online, float seconds) =>
            Record(
                "world_ready",
                Mode(online),
                durationMs: Mathf.Clamp(Mathf.RoundToInt(seconds * 1000), 0, 120000)
            );

        internal void WorldError(bool online) => Record("world_error", Mode(online));

        internal void ConnectionError() => Record("connection_error", "online");

        internal void StartGameplay(bool online)
        {
            if (mode != "none")
                return;
            mode = Mode(online);
            Record("gameplay_start", mode);
        }

        internal void StopGameplay()
        {
            if (mode == "none")
                return;
            Record("gameplay_stop", mode, Mathf.FloorToInt(activeSeconds));
            activeSeconds = 0;
            mode = "none";
        }

        static string Mode(bool online) => online ? "online" : "solo";

        void Record(string name, string eventMode, int seconds = 0, int durationMs = 0)
        {
            if (session == null || sequence >= 100000)
                return;
            if (queue.Count == QueueSize)
                queue.RemoveAt(0);
            queue.Add(
                new Metric
                {
                    seq = ++sequence,
                    name = name,
                    mode = eventMode,
                    activeSeconds = seconds,
                    durationMs = durationMs,
                }
            );
        }

        void Update()
        {
            if (session == null || paused)
                return;
            if (mode != "none" && Application.isFocused)
            {
                activeSeconds += Mathf.Min(Time.unscaledDeltaTime, 1);
                if (activeSeconds >= HeartbeatInterval)
                {
                    Record("heartbeat", mode, (int)HeartbeatInterval);
                    activeSeconds -= HeartbeatInterval;
                }
            }
            if (inFlight == null && queue.Count > 0 && Time.realtimeSinceStartup >= nextFlush)
                StartCoroutine(Send());
        }

        void OnApplicationPause(bool value) => paused = value;

        void OnDestroy()
        {
            if (Current == this)
                Current = null;
            inFlight?.Abort();
        }

        IEnumerator Send()
        {
            var batch = new Batch
            {
                platform = channel,
                version = buildVersion,
                session = session,
                events = queue.GetRange(0, Math.Min(queue.Count, BatchSize)).ToArray(),
            };
            queue.RemoveRange(0, batch.events.Length);
            var body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
            using var request = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST);
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 8;
            request.redirectLimit = 0;
            UnityWebRequestAsyncOperation operation = null;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (InvalidOperationException)
            {
                Debug.LogWarning(
                    "EasyCraft: telemetry request blocked by Unity networking settings."
                );
            }
            if (operation == null)
            {
                nextFlush = Time.realtimeSinceStartup + 60;
                yield break;
            }
            inFlight = request;
            yield return operation;
            inFlight = null;

            if (session != batch.session)
                yield break;
            var code = request.responseCode;
            bool retry =
                request.result == UnityWebRequest.Result.ConnectionError
                || code == 408
                || code == 429
                || code >= 500;
            if (retry)
            {
                queue.InsertRange(0, batch.events);
                if (queue.Count > QueueSize)
                    queue.RemoveRange(QueueSize, queue.Count - QueueSize);
                retryDelay = code == 429 ? 60 : Mathf.Min(retryDelay * 2, 60);
            }
            else
            {
                retryDelay = FlushInterval;
            }
            nextFlush = Time.realtimeSinceStartup + retryDelay;
        }
    }
}
