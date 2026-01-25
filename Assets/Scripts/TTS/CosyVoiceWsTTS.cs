using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace TTS
{
    /// <summary>
    /// CosyVoice WebSocket duplex TTS (Unity non-WebGL)
    /// - Singleton Instance
    /// - Dual AudioSource for crossfade (A/B)
    /// - Follows NPC Transform in LateUpdate
    /// - Streams PCM16LE -> float ring buffer -> AudioClip.Create(stream:true)
    /// - Default policy: Interrupt (new speech cancels old)
    ///
    /// Public API:
    ///   await CosyVoiceWsTTS.Instance.SpeakAsync(text, instruction, voiceId, npcTransform);
    /// </summary>
    public class CosyVoiceWsTTS : MonoBehaviour
    {
        // =========================================================
        // DEFAULT CONFIG (edit at top)
        // =========================================================
        [Header("Auth / Endpoint")]
        [Tooltip("DashScope API Key (bearer). For now as variable; you can later load from file.")]
        public string apiKey = "";

        [Tooltip("CosyVoice WebSocket inference endpoint (Beijing).")]
        public string wsUrl = "wss://dashscope.aliyuncs.com/api-ws/v1/inference";

        [Header("Model Defaults (Flash only)")]
        public string model = "cosyvoice-v3-flash";

        public string textType = "PlainText";
        public string audioFormat = "pcm"; // streaming friendly
        public int sampleRate = 24000;
        public int channels = 1;
        [Range(0, 100)] public int volume = 50;
        public float speechRate = 1.0f;
        public float pitchRate = 1.0f;

        [Header("Playback / Spatial")]
        [Tooltip("If empty, script will create two AudioSources on this GameObject.")]
        public AudioSource sourceA;

        public AudioSource sourceB;

        [Tooltip("3D spatial blend (1 = fully 3D, 0 = 2D).")] [Range(0f, 1f)]
        public float spatialBlend = 1f;

        [Tooltip("Ring buffer seconds per channel. Larger = more jitter tolerance, more latency.")] [Range(0.2f, 17f)]
        public float bufferSeconds = 3.0f;

        [Header("Crossfade")]
        [Tooltip("Seconds to fade out old speaker and fade in new speaker.")] [Range(0.05f, 2f)]
        public float crossfadeSeconds = 0.25f;

        [Tooltip("When true, stops inactive channel when faded out.")]
        public bool stopFadedOutChannel = true;

        [Tooltip("When true, after task-finished, allow buffer to drain then stop current channel.")]
        public bool autoStopAfterFinish = true;

        [Tooltip("How much audio must be buffered before starting playback (seconds).")] [Range(0f, 0.5f)]
        public float minBufferedSecondsToStart = 0.15f;

        public bool isPreviousFinished = true;

        // =========================================================
        // Singleton
        // =========================================================
        public static CosyVoiceWsTTS Instance { get; private set; }

        // =========================================================
        // Internals: channel state
        // =========================================================
        private const int SampleWidthBytes = 2; // PCM16LE

        private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();

        private Transform _followTarget;
        private bool _hasFollowTarget;

        private Channel _chA;
        private Channel _chB;

        private Channel _active; // currently audible target
        private Channel _inactive; // fading out / idle

        // Global session controls (Interrupt policy)
        private CancellationTokenSource _globalSpeakCts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            EnsureAudioSources();

            LoadApiKey();

            // Initialize channels on main thread
            _chA = new Channel("A", sourceA, sampleRate, channels, bufferSeconds);
            _chB = new Channel("B", sourceB, sampleRate, channels, bufferSeconds);

            _active = _chA;
            _inactive = _chB;

            // Start silent
            _chA.SetVolumeImmediate(0f);
            _chB.SetVolumeImmediate(0f);
        }

        private void LoadApiKey()
        {
            if (!string.IsNullOrEmpty(apiKey))
                return;

            try
            {
                // string path = Path.Combine(Application.streamingAssetsPath, "openai_key.txt");
                // read the API key from the root folder
                string path = Path.Combine(Application.dataPath, "../qwen_key.txt");
                apiKey = File.ReadAllText(path).Trim();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CosyVoice] Failed to load API key: {e.Message}");
            }
        }

        private void EnsureAudioSources()
        {
            if (sourceA == null)
            {
                sourceA = gameObject.AddComponent<AudioSource>();
                sourceA.playOnAwake = false;
            }

            if (sourceB == null)
            {
                sourceB = gameObject.AddComponent<AudioSource>();
                sourceB.playOnAwake = false;
            }

            ConfigureSource(sourceA);
            ConfigureSource(sourceB);
        }

        private void ConfigureSource(AudioSource s)
        {
            s.spatialBlend = spatialBlend;
            s.loop = true; // streaming clip loops; we stop manually when appropriate
            s.playOnAwake = false;
        }

        private void Update()
        {
            // Main thread queue
            while (_mainThread.TryDequeue(out var act))
            {
                try
                {
                    act?.Invoke();
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                }
            }

            // Crossfade volume update
            _chA.UpdateFade(Time.unscaledDeltaTime);
            _chB.UpdateFade(Time.unscaledDeltaTime);

            // Optional: stop channel when fully faded out
            if (stopFadedOutChannel)
            {
                _chA.StopIfSilent();
                _chB.StopIfSilent();
            }

            // Optional: auto stop after finish+drain
            if (autoStopAfterFinish)
            {
                _chA.AutoStopWhenFinishedAndDrained(sampleRate, minBufferedSecondsToStart);
                _chB.AutoStopWhenFinishedAndDrained(sampleRate, minBufferedSecondsToStart);
            }
        }

        private void LateUpdate()
        {
            if (_hasFollowTarget && _followTarget != null)
            {
                transform.position = _followTarget.position;
            }
        }

        private void OnDestroy()
        {
            try
            {
                _globalSpeakCts?.Cancel();
            }
            catch
            {
            }

            _chA?.Dispose();
            _chB?.Dispose();
        }

        public void Speak(string text, string instruction, string voiceId, Transform npcTransform)
        {
            _ = SpeakAsync(text, instruction, voiceId, npcTransform)
                .ContinueWith(t =>
                {
                    if (t.Exception != null)
                        Debug.LogError(t.Exception);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>
        /// Speak with Interrupt policy (new call cancels old).
        /// Inputs limited as requested: text, instruction, voiceId + npcTransform for following.
        /// </summary>
        public async Task SpeakAsync(string text, string instruction, string voiceId, Transform npcTransform)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("apiKey is empty.");

            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("text is empty.");

            if (string.IsNullOrWhiteSpace(voiceId))
                throw new ArgumentException("voiceId is empty.");

            // Interrupt: cancel previous global session
            _globalSpeakCts?.Cancel();
            _globalSpeakCts = new CancellationTokenSource();
            var globalCt = _globalSpeakCts.Token;

            // Choose new active channel: swap A/B
            var newActive = (_active == _chA) ? _chB : _chA;
            var oldActive = _active;

            _active = newActive;
            _inactive = oldActive;

            // Follow target
            _followTarget = npcTransform;
            _hasFollowTarget = npcTransform != null;

            // Prepare new channel (clear buffer, reset flags, create fresh streaming clip)
            EnqueueMainThread(() =>
            {
                newActive.ResetForNewSpeech();
                newActive.Source.spatialBlend = spatialBlend;
                // start at 0 volume, fade in after playback starts
                newActive.SetVolumeImmediate(0f);

                // old channel fade out immediately
                oldActive.FadeTo(0f, crossfadeSeconds);
            });

            // Start WS receive for newActive channel
            await RunWebSocketDuplexAsync(
                channel: newActive,
                text: text,
                instruction: instruction,
                voiceId: voiceId,
                globalCt: globalCt
            );
        }

        /// <summary>
        /// Immediately stop all playback and cancel active session.
        /// </summary>
        public void StopAll()
        {
            _globalSpeakCts?.Cancel();
            EnqueueMainThread(() =>
            {
                _chA.HardStop();
                _chB.HardStop();
            });
        }

        // =========================================================
        // WebSocket Duplex Protocol
        // =========================================================
        private async Task RunWebSocketDuplexAsync(Channel channel, string text, string instruction, string voiceId, CancellationToken globalCt)
        {
            using var ws = new ClientWebSocket();
            ws.Options.SetRequestHeader("Authorization", "bearer " + apiKey);

            // Per-call CTS so we can ensure cleanup
            using var localCts = CancellationTokenSource.CreateLinkedTokenSource(globalCt);
            var ct = localCts.Token;

            string taskId = Guid.NewGuid().ToString("D");

            // State
            bool sentContinueAndFinish = false;

            // Connect
            await ws.ConnectAsync(new Uri(wsUrl), ct);

            // 1) run-task
            string runJson = BuildRunTaskJson(taskId, voiceId, instruction);
            await SendTextAsync(ws, runJson, ct);

            var recvBuffer = new byte[64 * 1024];

            try
            {
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    WebSocketMessageType msgType;
                    int total = 0;

                    WebSocketReceiveResult res;
                    do
                    {
                        res = await ws.ReceiveAsync(new ArraySegment<byte>(recvBuffer, total, recvBuffer.Length - total), ct);
                        msgType = res.MessageType;
                        total += res.Count;

                        if (total >= recvBuffer.Length - 1 && !res.EndOfMessage)
                            throw new InvalidOperationException("Incoming WS message too large for buffer.");
                    } while (!res.EndOfMessage);

                    if (msgType == WebSocketMessageType.Close)
                        break;

                    if (msgType == WebSocketMessageType.Binary)
                    {
                        if (total > 0)
                        {
                            channel.HadAnyAudio = true;
                            PushPcm16LeToRing(channel, recvBuffer, total);

                            // Start playback when we have enough buffered audio
                            if (!channel.PlayRequested)
                            {
                                int needSamples = Mathf.CeilToInt(sampleRate * Mathf.Max(0f, minBufferedSecondsToStart)) * channels;
                                if (channel.Ring.ApproxAvailableSamples >= needSamples)
                                {
                                    channel.PlayRequested = true;
                                    EnqueueMainThread(() =>
                                    {
                                        channel.EnsurePlaying();
                                        // Fade in the new channel
                                        channel.FadeTo(1f, crossfadeSeconds);
                                    });
                                }
                            }
                        }

                        continue;
                    }

                    // Text/JSON event
                    string json = Encoding.UTF8.GetString(recvBuffer, 0, total);
                    string evt = ExtractEventType(json);

                    if (evt == "task-started" && !sentContinueAndFinish)
                    {
                        isPreviousFinished = false;
                        // 2) continue-task (text)
                        string contJson = BuildContinueTaskJson(taskId, text);
                        await SendTextAsync(ws, contJson, ct);

                        // 3) finish-task
                        string finishJson = BuildFinishTaskJson(taskId);
                        await SendTextAsync(ws, finishJson, ct);

                        sentContinueAndFinish = true;
                    }
                    else if (evt == "task-finished")
                    {
                        isPreviousFinished = true;
                        channel.TaskFinished = true;
                        break;
                    }
                    else if (evt == "task-failed" || evt == "error")
                    {
                        channel.TaskFinished = true;
                        throw new InvalidOperationException("Server returned failure: " + json);
                    }
                }
            }
            finally
            {
                // Close ws gracefully
                try
                {
                    if (ws.State == WebSocketState.Open)
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                }
                catch
                {
                    /* ignore */
                }

                // If no audio ever arrived, hard stop this channel
                if (!channel.HadAnyAudio)
                {
                    EnqueueMainThread(() => { channel.HardStop(); });
                }
            }
        }

        private static async Task SendTextAsync(ClientWebSocket ws, string text, CancellationToken ct)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
        }

        private void PushPcm16LeToRing(Channel channel, byte[] buf, int len)
        {
            // convert PCM16LE -> float[-1,1]
            int samples = len / SampleWidthBytes;
            if (samples <= 0) return;

            float[] tmp = new float[samples];
            int si = 0;
            for (int i = 0; i + 1 < len; i += 2)
            {
                short s = (short)(buf[i] | (buf[i + 1] << 8));
                tmp[si++] = Mathf.Clamp(s / 32768f, -1f, 1f);
            }

            channel.Ring.Write(tmp, 0, si);
        }

        // =========================================================
        // JSON builders (no external JSON lib)
        // =========================================================
        private string BuildRunTaskJson(string taskId, string voiceId, string instruction)
        {
            // instruction optional
            string instPart = "";
            if (!string.IsNullOrWhiteSpace(instruction))
            {
                instPart = $",\"instruction\":\"{JsonEscape(instruction)}\"";
            }

            return
                "{"
                + $"\"header\":{{\"action\":\"run-task\",\"task_id\":\"{taskId}\",\"streaming\":\"duplex\"}},"
                + "\"payload\":{"
                + "\"task_group\":\"audio\","
                + "\"task\":\"tts\","
                + "\"function\":\"SpeechSynthesizer\","
                + $"\"model\":\"{JsonEscape(model)}\","
                + "\"parameters\":{"
                + $"\"text_type\":\"{JsonEscape(textType)}\","
                + $"\"voice\":\"{JsonEscape(voiceId)}\","
                + $"\"format\":\"{JsonEscape(audioFormat)}\","
                + $"\"sample_rate\":{sampleRate},"
                + $"\"volume\":{volume},"
                + $"\"speech_rate\":{speechRate.ToString(System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"pitch_rate\":{pitchRate.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
                + instPart
                + "},"
                + "\"input\":{}"
                + "}"
                + "}";
        }

        private string BuildContinueTaskJson(string taskId, string text)
        {
            return
                "{"
                + $"\"header\":{{\"action\":\"continue-task\",\"task_id\":\"{taskId}\",\"streaming\":\"duplex\"}},"
                + "\"payload\":{"
                + "\"input\":{"
                + $"\"text\":\"{JsonEscape(text)}\""
                + "}"
                + "}"
                + "}";
        }

        private string BuildFinishTaskJson(string taskId)
        {
            return
                "{"
                + $"\"header\":{{\"action\":\"finish-task\",\"task_id\":\"{taskId}\",\"streaming\":\"duplex\"}},"
                + "\"payload\":{"
                + "\"input\":{}"
                + "}"
                + "}";
        }

        private static string JsonEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t");
        }

        private static string ExtractEventType(string json)
        {
            // Minimal parse for: "event":"task-started"
            const string key = "\"event\"";
            int k = json.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (k < 0) return null;

            int colon = json.IndexOf(':', k);
            if (colon < 0) return null;

            int firstQuote = json.IndexOf('"', colon + 1);
            if (firstQuote < 0) return null;

            int secondQuote = json.IndexOf('"', firstQuote + 1);
            if (secondQuote < 0) return null;

            return json.Substring(firstQuote + 1, secondQuote - firstQuote - 1);
        }

        private void EnqueueMainThread(Action act) => _mainThread.Enqueue(act);

        // =========================================================
        // Channel class: one AudioSource + streaming AudioClip + ring buffer + fade
        // =========================================================
        private sealed class Channel : IDisposable
        {
            public string Name { get; }
            public AudioSource Source { get; }
            public PcmFloatRingBuffer Ring { get; private set; }

            public bool TaskFinished { get; set; }
            public bool HadAnyAudio { get; set; }
            public bool PlayRequested { get; set; }

            private AudioClip _clip;
            private int _sampleRate;
            private int _channels;
            private int _capacitySamples;

            // Fade state
            private float _volNow;
            private float _volTarget;
            private float _fadeSpeed; // units per second
            private bool _hasFade;

            public Channel(string name, AudioSource src, int sampleRate, int channels, float bufferSeconds)
            {
                Name = name;
                Source = src;
                _sampleRate = sampleRate;
                _channels = channels;

                _capacitySamples = Mathf.CeilToInt(sampleRate * bufferSeconds) * channels;
                Ring = new PcmFloatRingBuffer(Mathf.Max(1024, _capacitySamples));

                CreateStreamingClip();
            }

            public void ResetForNewSpeech()
            {
                TaskFinished = false;
                HadAnyAudio = false;
                PlayRequested = false;

                Ring.Clear();
                HardStop();

                // Recreate clip to avoid weird state carry-over
                if (_clip != null)
                {
                    UnityEngine.Object.Destroy(_clip);
                    _clip = null;
                }

                CreateStreamingClip();
            }

            private void CreateStreamingClip()
            {
                int clipLengthSamples = _sampleRate * _channels * 10; // arbitrary loop length
                _clip = AudioClip.Create(
                    name: $"CosyVoiceStream_{Name}",
                    lengthSamples: clipLengthSamples,
                    channels: _channels,
                    frequency: _sampleRate,
                    stream: true,
                    pcmreadercallback: OnPcmRead,
                    pcmsetpositioncallback: OnPcmSetPos
                );
                Source.clip = _clip;
                Source.loop = true;
            }

            private void OnPcmRead(float[] data)
            {
                int read = Ring.Read(data, 0, data.Length);
                if (read < data.Length)
                    Array.Clear(data, read, data.Length - read);
            }

            private void OnPcmSetPos(int pos)
            {
                /* no-op for streaming */
            }

            public void EnsurePlaying()
            {
                if (Source.clip == null) Source.clip = _clip;
                if (!Source.isPlaying) Source.Play();
            }

            public void HardStop()
            {
                if (Source.isPlaying) Source.Stop();
            }

            public void SetVolumeImmediate(float v)
            {
                _volNow = Mathf.Clamp01(v);
                _volTarget = _volNow;
                _hasFade = false;
                Source.volume = _volNow;
            }

            public void FadeTo(float target, float seconds)
            {
                target = Mathf.Clamp01(target);
                _volTarget = target;

                if (seconds <= 0.0001f)
                {
                    SetVolumeImmediate(target);
                    return;
                }

                _fadeSpeed = Mathf.Abs(_volTarget - _volNow) / seconds;
                _hasFade = true;
            }

            public void UpdateFade(float dt)
            {
                if (!_hasFade) return;

                if (Mathf.Approximately(_volNow, _volTarget))
                {
                    _volNow = _volTarget;
                    Source.volume = _volNow;
                    _hasFade = false;
                    return;
                }

                float dir = (_volTarget > _volNow) ? 1f : -1f;
                _volNow += dir * _fadeSpeed * dt;

                // Clamp overshoot
                if (dir > 0f) _volNow = Mathf.Min(_volNow, _volTarget);
                else _volNow = Mathf.Max(_volNow, _volTarget);

                Source.volume = _volNow;

                if (Mathf.Approximately(_volNow, _volTarget))
                    _hasFade = false;
            }

            public void StopIfSilent()
            {
                if (Source.isPlaying && Source.volume <= 0.0001f)
                    Source.Stop();
            }

            public void AutoStopWhenFinishedAndDrained(int sampleRate, float minBufferedSecondsToStart)
            {
                if (!TaskFinished) return;
                if (!Source.isPlaying) return;

                // If ring buffer almost empty, stop.
                int threshold = Mathf.CeilToInt(sampleRate * Mathf.Max(0.02f, minBufferedSecondsToStart * 0.25f)) * _channels;
                if (Ring.ApproxAvailableSamples <= threshold)
                {
                    Source.Stop();
                    // Keep clip & ring allocated for reuse; next speech ResetForNewSpeech will recreate
                }
            }

            public void Dispose()
            {
                try
                {
                    if (Source != null && Source.isPlaying) Source.Stop();
                }
                catch
                {
                }

                if (_clip != null)
                {
                    UnityEngine.Object.Destroy(_clip);
                    _clip = null;
                }
            }
        }

        // =========================================================
        // Float ring buffer
        // =========================================================
        private sealed class PcmFloatRingBuffer
        {
            private readonly float[] _buf;
            private int _w;
            private int _r;
            private int _count;
            private readonly object _lock = new object();

            public int ApproxAvailableSamples
            {
                get
                {
                    lock (_lock) return _count;
                }
            }

            public PcmFloatRingBuffer(int capacity)
            {
                _buf = new float[Mathf.Max(1024, capacity)];
            }

            public void Clear()
            {
                lock (_lock)
                {
                    _w = 0;
                    _r = 0;
                    _count = 0;
                }
            }

            public void Write(float[] src, int offset, int length)
            {
                lock (_lock)
                {
                    for (int i = 0; i < length; i++)
                    {
                        // If full, drop oldest
                        if (_count == _buf.Length)
                        {
                            _r = (_r + 1) % _buf.Length;
                            _count--;
                        }

                        _buf[_w] = src[offset + i];
                        _w = (_w + 1) % _buf.Length;
                        _count++;
                    }
                }
            }

            public int Read(float[] dst, int offset, int length)
            {
                lock (_lock)
                {
                    int n = Mathf.Min(length, _count);
                    for (int i = 0; i < n; i++)
                    {
                        dst[offset + i] = _buf[_r];
                        _r = (_r + 1) % _buf.Length;
                        _count--;
                    }

                    return n;
                }
            }
        }
    }
}