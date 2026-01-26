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
    ///
    /// FEATURES
    /// - Two AudioSources (A/B) for crossfade.
    /// - Streaming PCM16LE -> float ring -> AudioClip.Create(stream:true)
    /// - Low-GC: no per-chunk float allocations, ring uses block copy + short lock.
    /// - Finish detection: after task-finished, wait for audio-thread consecutive empty reads (no tail cut).
    ///
    /// PRIORITY & INTERRUPT POLICY
    /// - SpeakAsync(text, instruction, voiceId, npcTransform, priority)
    /// - If idle: start speaking.
    /// - If busy:
    ///     * If priority > currentPriority: interrupt current speech.
    ///     * Else (priority <= currentPriority): drop new request (return immediately).
    /// - Same priority cannot interrupt each other.
    ///
    /// COMPLETION SEMANTICS
    /// - If NOT interrupted: SpeakAsync returns only when playback is truly finished (no sound left).
    /// - If interrupted by higher priority: interrupted SpeakAsync returns quickly (no waiting for drain).
    /// </summary>
    public class CosyVoiceWsTTS : MonoBehaviour
    {
        // =========================================================
        // CONFIG
        // =========================================================
        [Header("Auth / Endpoint")]
        [Tooltip("DashScope API Key (bearer). If empty, reads from ../qwen_key.txt")]
        public string apiKey = "";

        [Tooltip("CosyVoice WebSocket inference endpoint (Beijing).")]
        public string wsUrl = "wss://dashscope.aliyuncs.com/api-ws/v1/inference";

        [Header("Model Defaults")]
        public string model = "cosyvoice-v3-flash";
        public string textType = "PlainText";
        public string audioFormat = "pcm";
        public int sampleRate = 24000;
        public int channels = 1;
        [Range(0, 100)] public int volume = 50;
        public float speechRate = 1.0f;
        public float pitchRate = 1.0f;

        [Header("Playback / Spatial")]
        [Tooltip("If empty, script will create two AudioSources on this GameObject.")]
        public AudioSource sourceA;
        public AudioSource sourceB;

        [Range(0f, 1f)]
        public float spatialBlend = 1f;

        [Header("Buffer (<= 20s utterance)")]
        [Tooltip("Max expected utterance length in seconds. Buffer is sized to hold the whole utterance (+ headroom).")]
        [Range(5f, 60f)]
        public float maxUtteranceSeconds = 22f;

        [Tooltip("How much audio must be buffered before starting playback (seconds).")]
        [Range(0f, 0.5f)]
        public float minBufferedSecondsToStart = 0.08f;

        [Header("Fade")]
        [Tooltip("Fade-in seconds when starting playback.")]
        [Range(0.0f, 0.2f)]
        public float startFadeInSeconds = 0.03f;

        [Tooltip("Finish fade-out seconds (prevents hard cut at the end).")]
        [Range(0.0f, 0.2f)]
        public float finishFadeOutSeconds = 0.05f;

        [Tooltip("Interrupt fade-out seconds for the interrupted channel.")]
        [Range(0.0f, 0.5f)]
        public float interruptFadeOutSeconds = 0.12f;

        [Header("Finish Detection")]
        [Tooltip("How many consecutive empty reads on the audio thread after task-finished to consider playback fully drained.")]
        [Range(1, 10)]
        public int consecutiveEmptyReadsToFinish = 3;

        [Tooltip("Keep AudioSources playing silently to avoid Play() startup gaps.")]
        public bool keepPlayingWhenSilent = true;

        // =========================================================
        // Singleton
        // =========================================================
        public static CosyVoiceWsTTS Instance { get; private set; }

        // =========================================================
        // Internals
        // =========================================================
        private const int SampleWidthBytes = 2; // PCM16LE
        private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();

        private Transform _followTarget;
        private bool _hasFollowTarget;

        private Channel _chA;
        private Channel _chB;
        private Channel _active;   // currently used for latest started speech
        private Channel _inactive; // the other

        // Global session guard (monotonic)
        private int _globalSessionId = 0;

        // State for priority/interrupt
        private readonly object _stateLock = new object();
        private bool _isSpeaking;
        private int _currentPriority = int.MinValue;
        private int _currentSessionId;
        private CancellationTokenSource _currentSpeakCts; // canceled on interrupt/StopAll

        // StopAll cancellation (global)
        private CancellationTokenSource _stopAllCts = new CancellationTokenSource();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            EnsureAudioSources();
            LoadApiKey();

            _chA = new Channel("A", sourceA, sampleRate, channels, maxUtteranceSeconds);
            _chB = new Channel("B", sourceB, sampleRate, channels, maxUtteranceSeconds);

            _active = _chA;
            _inactive = _chB;

            _chA.SetVolumeImmediate(0f);
            _chB.SetVolumeImmediate(0f);

            if (keepPlayingWhenSilent)
            {
                _chA.EnsurePlaying();
                _chB.EnsurePlaying();
            }
        }

        private void LoadApiKey()
        {
            if (!string.IsNullOrEmpty(apiKey))
                return;

            try
            {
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
            s.loop = true;
            s.playOnAwake = false;
        }

        private void Update()
        {
            while (_mainThread.TryDequeue(out var act))
            {
                try { act?.Invoke(); }
                catch (Exception e) { Debug.LogError(e); }
            }

            _chA.UpdateFade(Time.unscaledDeltaTime);
            _chB.UpdateFade(Time.unscaledDeltaTime);

            // Complete normal (non-interrupted) speeches when drained
            _chA.TryCompleteWhenDrained(keepPlayingWhenSilent, consecutiveEmptyReadsToFinish, finishFadeOutSeconds);
            _chB.TryCompleteWhenDrained(keepPlayingWhenSilent, consecutiveEmptyReadsToFinish, finishFadeOutSeconds);

            // If both silent and we are keeping alive, nothing else required here.
        }

        private void LateUpdate()
        {
            if (_hasFollowTarget && _followTarget != null)
                transform.position = _followTarget.position;
        }

        private void OnDestroy()
        {
            try { _stopAllCts?.Cancel(); } catch { }
            try { _currentSpeakCts?.Cancel(); } catch { }
            _chA?.Dispose();
            _chB?.Dispose();
        }

        /// <summary>
        /// Speak with priority.
        /// - Higher priority may interrupt lower priority.
        /// - Same priority cannot interrupt each other.
        /// - Lower/equal priority while busy is dropped (returns immediately).
        ///
        /// Completion:
        /// - Normal finish: waits until playback truly ends.
        /// - Interrupted: returns quickly.
        /// </summary>
        public async Task SpeakAsync(string text, string instruction, string voiceId, Transform npcTransform, int priority)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("apiKey is empty.");

            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("text is empty.");

            if (string.IsNullOrWhiteSpace(voiceId))
                throw new ArgumentException("voiceId is empty.");

            int mySession = 0;
            Channel myChannel = null;
            Channel oldChannel = null;
            CancellationToken myToken;

            // Decide start / drop / interrupt under lock
            lock (_stateLock)
            {
                if (_isSpeaking)
                {
                    // Only strictly higher priority may interrupt.
                    if (priority > _currentPriority)
                    {
                        // Interrupt current speech
                        try { _currentSpeakCts?.Cancel(); } catch { }

                        // Signal interrupted completion immediately (so old SpeakAsync returns)
                        // and fade out old channel quickly.
                        oldChannel = _active;
                        oldChannel.SignalInterrupted(interruptFadeOutSeconds);

                        // swap channels for new speech so we can crossfade
                        myChannel = (_active == _chA) ? _chB : _chA;

                        // new session id
                        mySession = Interlocked.Increment(ref _globalSessionId);

                        // new CTS linked to StopAll
                        _currentSpeakCts = CancellationTokenSource.CreateLinkedTokenSource(_stopAllCts.Token);
                        myToken = _currentSpeakCts.Token;

                        // update state
                        _currentPriority = priority;
                        _currentSessionId = mySession;
                        _active = myChannel;
                        _inactive = oldChannel;

                        _isSpeaking = true;
                    }
                    else
                    {
                        // Busy + not strictly higher: drop
                        return;
                    }
                }
                else
                {
                    // idle: start
                    myChannel = _active; // keep current active
                    mySession = Interlocked.Increment(ref _globalSessionId);

                    _currentSpeakCts = CancellationTokenSource.CreateLinkedTokenSource(_stopAllCts.Token);
                    myToken = _currentSpeakCts.Token;

                    _isSpeaking = true;
                    _currentPriority = priority;
                    _currentSessionId = mySession;
                }
            }

            try
            {
                // Follow target
                _followTarget = npcTransform;
                _hasFollowTarget = npcTransform != null;

                // MAIN THREAD BARRIER: reset channel before WS starts
                await EnqueueMainThreadAsync(() =>
                {
                    // Prepare new channel
                    myChannel.ResetForNewSpeech(mySession);
                    myChannel.Source.spatialBlend = spatialBlend;

                    if (keepPlayingWhenSilent)
                        myChannel.EnsurePlaying();

                    // start silent, fade in when enough buffered
                    myChannel.SetVolumeImmediate(0f);

                    // If we interrupted someone, ensure old is fading out already
                    // (handled via SignalInterrupted)
                });

                // WS generation phase (ends at task-finished or cancellation)
                await RunWebSocketDuplexAsync(
                    channel: myChannel,
                    text: text,
                    instruction: instruction,
                    voiceId: voiceId,
                    mySession: mySession,
                    ct: myToken
                );

                // If we were canceled (interrupted by higher priority or StopAll), return quickly.
                if (myToken.IsCancellationRequested || myChannel.WasInterrupted)
                    return;

                // WAIT UNTIL PLAYBACK REALLY FINISHES (tail included)
                await myChannel.WaitPlaybackDoneAsync(myToken);
            }
            finally
            {
                // Release "speaking" state only if we are still the current session.
                lock (_stateLock)
                {
                    if (_isSpeaking && _currentSessionId == mySession)
                    {
                        _isSpeaking = false;
                        _currentPriority = int.MinValue;
                        _currentSessionId = 0;

                        try { _currentSpeakCts?.Dispose(); } catch { }
                        _currentSpeakCts = null;
                    }
                }
            }
        }

        /// <summary>
        /// Stop immediately. Cancels any in-flight generation and returns all awaiting SpeakAsync quickly.
        /// </summary>
        public void StopAll()
        {
            // Cancel all
            try { _stopAllCts.Cancel(); } catch { }
            try { _currentSpeakCts?.Cancel(); } catch { }

            // recreate stop token for future runs
            try { _stopAllCts.Dispose(); } catch { }
            _stopAllCts = new CancellationTokenSource();

            // invalidate sessions
            Interlocked.Increment(ref _globalSessionId);

            EnqueueMainThread(() =>
            {
                _chA.HardStopOrSilence(keepPlayingWhenSilent);
                _chB.HardStopOrSilence(keepPlayingWhenSilent);
            });

            lock (_stateLock)
            {
                _isSpeaking = false;
                _currentPriority = int.MinValue;
                _currentSessionId = 0;

                try { _currentSpeakCts?.Dispose(); } catch { }
                _currentSpeakCts = null;
            }
        }

        // =========================================================
        // WebSocket Duplex
        // =========================================================
        private async Task RunWebSocketDuplexAsync(Channel channel, string text, string instruction, string voiceId, int mySession, CancellationToken ct)
        {
            using var ws = new ClientWebSocket();
            ws.Options.SetRequestHeader("Authorization", "bearer " + apiKey);

            string taskId = Guid.NewGuid().ToString("D");
            bool sentContinueAndFinish = false;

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

                    // Session guard / interruption guard
                    if (mySession != _globalSessionId || channel.SessionId != mySession || channel.WasInterrupted)
                        break;

                    if (msgType == WebSocketMessageType.Binary)
                    {
                        if (total > 0)
                        {
                            channel.HadAnyAudio = true;
                            PushPcm16LeToRing_NoAlloc(channel, recvBuffer, total);

                            if (!channel.PlayRequested)
                            {
                                int needSamples = Mathf.CeilToInt(sampleRate * Mathf.Max(0f, minBufferedSecondsToStart)) * channels;
                                if (channel.Ring.ApproxAvailableSamples >= needSamples)
                                {
                                    channel.PlayRequested = true;

                                    EnqueueMainThread(() =>
                                    {
                                        if (ct.IsCancellationRequested) return;
                                        if (mySession != _globalSessionId || channel.SessionId != mySession || channel.WasInterrupted) return;

                                        channel.EnsurePlaying();
                                        if (startFadeInSeconds > 0f) channel.FadeTo(1f, startFadeInSeconds);
                                        else channel.SetVolumeImmediate(1f);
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
                        // 2) continue-task (send whole text once)
                        string contJson = BuildContinueTaskJson(taskId, text);
                        await SendTextAsync(ws, contJson, ct);

                        // 3) finish-task
                        string finishJson = BuildFinishTaskJson(taskId);
                        await SendTextAsync(ws, finishJson, ct);

                        sentContinueAndFinish = true;
                    }
                    else if (evt == "task-finished")
                    {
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
                try
                {
                    if (ws.State == WebSocketState.Open)
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                }
                catch { /* ignore */ }

                if (!channel.HadAnyAudio)
                {
                    EnqueueMainThread(() =>
                    {
                        if (channel.SessionId != mySession) return;
                        channel.HardStopOrSilence(keepPlayingWhenSilent);
                    });
                }
            }
        }

        private static async Task SendTextAsync(ClientWebSocket ws, string text, CancellationToken ct)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
        }

        // =========================================================
        // PCM -> Ring (NO per-chunk allocations)
        // =========================================================
        private void PushPcm16LeToRing_NoAlloc(Channel channel, byte[] buf, int len)
        {
            int samples = len / SampleWidthBytes;
            if (samples <= 0) return;

            float[] scratch = channel.GetOrResizeScratch(samples);

            int si = 0;
            for (int i = 0; i + 1 < len; i += 2)
            {
                short s = (short)(buf[i] | (buf[i + 1] << 8));
                scratch[si++] = Mathf.Clamp(s / 32768f, -1f, 1f);
            }

            channel.Ring.Write(scratch, 0, si);
        }

        // =========================================================
        // JSON builders
        // =========================================================
        private string BuildRunTaskJson(string taskId, string voiceId, string instruction)
        {
            string instPart = "";
            if (!string.IsNullOrWhiteSpace(instruction))
                instPart = $",\"instruction\":\"{JsonEscape(instruction)}\"";

            return "{"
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
            return "{"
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
            return "{"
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

        private Task EnqueueMainThreadAsync(Action act)
        {
            var tcs = new TaskCompletionSource<bool>();
            _mainThread.Enqueue(() =>
            {
                try { act?.Invoke(); tcs.TrySetResult(true); }
                catch (Exception e) { tcs.TrySetException(e); }
            });
            return tcs.Task;
        }

        // =========================================================
        // Channel
        // =========================================================
        private sealed class Channel : IDisposable
        {
            public string Name { get; }
            public AudioSource Source { get; }
            public PcmFloatRingBuffer Ring { get; private set; }

            public bool TaskFinished { get; set; }
            public bool HadAnyAudio { get; set; }
            public bool PlayRequested { get; set; }
            public int SessionId { get; private set; }

            public bool WasInterrupted { get; private set; }

            private AudioClip _clip;
            private readonly int _sampleRate;
            private readonly int _channels;

            // Reusable scratch (no per-chunk allocations)
            private float[] _scratch;

            // Fade state
            private float _volNow;
            private float _volTarget;
            private float _fadeSpeed;
            private bool _hasFade;

            // Audio-thread tail detection
            private int _emptyReadStreak;

            // Playback done barrier (per speech)
            private TaskCompletionSource<bool> _playbackDoneTcs;

            public Channel(string name, AudioSource src, int sampleRate, int channels, float maxUtteranceSeconds)
            {
                Name = name;
                Source = src;
                _sampleRate = sampleRate;
                _channels = channels;

                int capacitySamples = Mathf.CeilToInt(sampleRate * maxUtteranceSeconds) * channels;
                Ring = new PcmFloatRingBuffer(Mathf.Max(1024, capacitySamples));

                CreateStreamingClip();
            }

            public void ResetForNewSpeech(int sessionId)
            {
                SessionId = sessionId;

                TaskFinished = false;
                HadAnyAudio = false;
                PlayRequested = false;
                WasInterrupted = false;

                _emptyReadStreak = 0;

                _playbackDoneTcs =
                    new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

                Ring.Clear();

                if (Source.clip == null) Source.clip = _clip;
            }

            public Task WaitPlaybackDoneAsync(CancellationToken ct)
            {
                var tcs = _playbackDoneTcs;
                if (tcs == null) return Task.CompletedTask;

                if (ct.CanBeCanceled)
                    ct.Register(() => tcs.TrySetResult(false)); // do not throw; return quickly

                return tcs.Task;
            }

            public void SignalInterrupted(float fadeOutSeconds)
            {
                WasInterrupted = true;

                // Complete any awaiters immediately (interrupted return quickly)
                _playbackDoneTcs?.TrySetResult(false);
                _playbackDoneTcs = null;

                // Fast fade-out and clear buffer so it won't leak into future
                if (fadeOutSeconds > 0f) FadeTo(0f, fadeOutSeconds);
                else SetVolumeImmediate(0f);

                Ring.Clear();
                TaskFinished = false;
                PlayRequested = false;
                _emptyReadStreak = 0;
            }

            public float[] GetOrResizeScratch(int needed)
            {
                if (_scratch == null || _scratch.Length < needed)
                {
                    int newSize = Mathf.NextPowerOfTwo(Mathf.Max(needed, 1024));
                    _scratch = new float[newSize];
                }
                return _scratch;
            }

            private void CreateStreamingClip()
            {
                int clipLengthSamples = _sampleRate * _channels * 10;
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

                if (TaskFinished)
                {
                    if (read == 0) _emptyReadStreak++;
                    else _emptyReadStreak = 0;
                }
                else
                {
                    _emptyReadStreak = 0;
                }
            }

            private void OnPcmSetPos(int pos) { }

            public void EnsurePlaying()
            {
                if (Source.clip == null) Source.clip = _clip;
                if (!Source.isPlaying) Source.Play();
            }

            public void HardStopOrSilence(bool keepPlaying)
            {
                Ring.Clear();
                TaskFinished = false;
                PlayRequested = false;
                _emptyReadStreak = 0;
                WasInterrupted = false;

                _playbackDoneTcs?.TrySetResult(false);
                _playbackDoneTcs = null;

                if (keepPlaying)
                {
                    SetVolumeImmediate(0f);
                    EnsurePlaying();
                }
                else
                {
                    if (Source.isPlaying) Source.Stop();
                    SetVolumeImmediate(0f);
                }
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

                if (dir > 0f) _volNow = Mathf.Min(_volNow, _volTarget);
                else _volNow = Mathf.Max(_volNow, _volTarget);

                Source.volume = _volNow;

                if (Mathf.Approximately(_volNow, _volTarget))
                    _hasFade = false;
            }

            /// <summary>
            /// Called from Update(): if drained (and not interrupted), complete playback task.
            /// </summary>
            public void TryCompleteWhenDrained(bool keepPlaying, int needEmptyReads, float finishFadeSeconds)
            {
                if (WasInterrupted) return;
                if (!TaskFinished) return;

                if (_emptyReadStreak < Mathf.Max(1, needEmptyReads))
                    return;

                // drained now
                if (finishFadeSeconds > 0f) FadeTo(0f, finishFadeSeconds);
                else SetVolumeImmediate(0f);

                if (!keepPlaying)
                {
                    if (Source.isPlaying && Source.volume <= 0.0001f)
                        Source.Stop();
                }

                TaskFinished = false;
                PlayRequested = false;
                _emptyReadStreak = 0;

                _playbackDoneTcs?.TrySetResult(true);
                _playbackDoneTcs = null;
            }

            public void Dispose()
            {
                try { if (Source != null && Source.isPlaying) Source.Stop(); } catch { }

                _playbackDoneTcs?.TrySetResult(false);
                _playbackDoneTcs = null;

                if (_clip != null)
                {
                    UnityEngine.Object.Destroy(_clip);
                    _clip = null;
                }
            }
        }

        // =========================================================
        // Ring buffer (block-copy; short locks)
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
                get { lock (_lock) return _count; }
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
                if (length <= 0) return;

                lock (_lock)
                {
                    int overflow = (_count + length) - _buf.Length;
                    if (overflow > 0)
                    {
                        _r = (_r + overflow) % _buf.Length;
                        _count -= overflow;
                        if (_count < 0) _count = 0;
                    }

                    int first = Mathf.Min(length, _buf.Length - _w);
                    Array.Copy(src, offset, _buf, _w, first);

                    int remain = length - first;
                    if (remain > 0)
                        Array.Copy(src, offset + first, _buf, 0, remain);

                    _w = (_w + length) % _buf.Length;
                    _count = Mathf.Min(_buf.Length, _count + length);
                }
            }

            public int Read(float[] dst, int offset, int length)
            {
                if (length <= 0) return 0;

                lock (_lock)
                {
                    int n = Mathf.Min(length, _count);
                    if (n <= 0) return 0;

                    int first = Mathf.Min(n, _buf.Length - _r);
                    Array.Copy(_buf, _r, dst, offset, first);

                    int remain = n - first;
                    if (remain > 0)
                        Array.Copy(_buf, 0, dst, offset + first, remain);

                    _r = (_r + n) % _buf.Length;
                    _count -= n;
                    return n;
                }
            }
        }
    }
}