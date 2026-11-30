using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Roc
{
    [Serializable]
    public sealed class RocSave
    {
        public int month = 4;
        public int cash = 1000000;
        public int earnings;
        public int principal;
        public int linksThisMonth;
        public string[] report = new string[4];
        public List<string> cards = new List<string>();
        public List<string> talks = new List<string>();
        public bool openingComplete;
        public bool finalUnlocked;
        public bool authorUnlocked;
        public string deskData;
        public string investigationData;
        public string storyData;
        public string interviewData;
    }

    [Serializable]
    public sealed class RocSettings
    {
        public float music = .42f;
        public float effects = 1f;
        public float voice = .73f;
        public bool mute;
    }

    public sealed class RocGame : MonoBehaviour
    {
        const string SaveName = "roc-native-save-v1.json";
        const string SettingsName = "roc-native-settings-v1.json";

        [SerializeField] RocPage[] pages;
        [SerializeField] RectTransform safeArea;
        [SerializeField] bool testShortcuts = true;
        [SerializeField] AudioSource musicA;
        [SerializeField] AudioSource musicB;
        [SerializeField] AudioSource voice;
        [SerializeField] AudioSource effects;

        RocPage active;
        string visitOrigin = "Desk";
        Rect lastSafeArea;
        Vector2Int lastScreen;
        Coroutine musicTransition;
        AudioSource currentMusic;
        AudioSource nextMusic;
        string musicId;
        float musicGain;
        float voiceDuck = 1f;
        float crisisDuck = 1f;
        Coroutine crisisDuckRun;
        string saveDirectory;
        bool testMute;
        public RocSave State { get; private set; }
        public RocSettings Settings { get; private set; }
        public bool TestShortcuts => testShortcuts;
        public void SetTestShortcuts(bool enabled) => testShortcuts = enabled;
        public bool Muted => testMute || (Settings != null && Settings.mute);
        public float EffectsVolume => Muted ? 0f : Settings.effects;
        public bool HasSave { get; private set; }
        public string Route => active == null ? "" : active.name;

        public void Configure(RocPage[] authoredPages, RectTransform authoredSafeArea, params AudioSource[] sources)
        {
            pages = authoredPages;
            safeArea = authoredSafeArea;
            musicA = sources[0];
            musicB = sources[1];
            voice = sources[2];
            effects = sources[3];
        }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            testMute = Array.IndexOf(args, "-rocQaMute") >= 0;
            saveDirectory = Application.persistentDataPath;
            int overrideIndex = Array.IndexOf(args, "-rocQaSaveDir");
            if (testMute && overrideIndex >= 0 && overrideIndex + 1 < args.Length)
                saveDirectory = args[overrideIndex + 1];
            if (testMute) AudioListener.volume = 0f;
            Application.targetFrameRate = 60;
            Settings = Read<RocSettings>(SettingsName) ?? new RocSettings();
            State = Read<RocSave>(SaveName);
            HasSave = State != null;
            State ??= new RocSave();
            State.cards ??= new List<string>();
            State.talks ??= new List<string>();
            if (State.report == null || State.report.Length != 4) State.report = new string[4];
            currentMusic = musicA;
            nextMusic = musicB;
            FitSafeArea();
            foreach (var page in pages) if (page) page.gameObject.SetActive(false);
        }

        void Start() => Go("Menu");

        void Update()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size != lastScreen || Screen.safeArea != lastSafeArea) FitSafeArea();
#if !UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.F11) && !Application.isMobilePlatform)
                Screen.fullScreen = !Screen.fullScreen;
#endif
        }

        void FitSafeArea()
        {
            if (!safeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastSafeArea = Screen.safeArea;
            safeArea.anchorMin = new Vector2(lastSafeArea.xMin / lastScreen.x, lastSafeArea.yMin / lastScreen.y);
            safeArea.anchorMax = new Vector2(lastSafeArea.xMax / lastScreen.x, lastSafeArea.yMax / lastScreen.y);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }

        public void StartNew()
        {
            var authorUnlocked = State.authorUnlocked;
            State = new RocSave { authorUnlocked = authorUnlocked };
            Persist();
            Go("Opening");
        }

        public void Resume()
        {
            if (!HasSave) return;
            Go(State.openingComplete ? "Desk" : "Opening");
        }

        public void Go(string name)
        {
            var target = Array.Find(pages, p => p && p.name == name);
            if (!target)
            {
                Debug.LogError("Missing editable page " + name);
                return;
            }
            if (target == active) return;
            if (name == "Interviews" && (Route == "Investigation" || Route == "Desk")) visitOrigin = Route;
            if (active)
            {
                active.Hidden();
                active.gameObject.SetActive(false);
            }
            active = target;
            active.gameObject.SetActive(true);
            active.Shown();
            UpdateMusic();
        }

        public void ReturnToDeskOrInvestigation() => Go(visitOrigin);

        public bool HasCard(string id) => !string.IsNullOrEmpty(id) && State.cards.Contains(id);

        public void Grant(string id)
        {
            if (!string.IsNullOrEmpty(id) && !HasCard(id)) State.cards.Add(id);
        }

        public void Persist()
        {
            if (State == null) return;
            if (Write(SaveName, State)) HasSave = true;
        }

        public void SaveSettings()
        {
            Write(SettingsName, Settings);
            if (voice) voice.volume = Muted ? 0f : Settings.voice;
            if (effects) effects.volume = EffectsVolume;
            if (currentMusic) currentMusic.mute = Muted;
            if (nextMusic) nextMusic.mute = Muted;
            ApplyMusicVolume();
        }

        float EffectiveMusicVolume => musicGain * Settings.music * voiceDuck * crisisDuck;

        void ApplyMusicVolume()
        {
            if (musicTransition == null && currentMusic) currentMusic.volume = EffectiveMusicVolume;
        }

        public void SetVoiceDuck(bool active)
        {
            float target = active ? .32f : 1f;
            if (Mathf.Approximately(voiceDuck, target)) return;
            voiceDuck = target;
            ApplyMusicVolume();
        }

        public void TriggerCrisisDuck()
        {
            if (!isActiveAndEnabled) return;
            if (crisisDuckRun != null) StopCoroutine(crisisDuckRun);
            crisisDuckRun = StartCoroutine(RunCrisisDuck());
        }

        IEnumerator RunCrisisDuck()
        {
            for (float t = 0; t < .8f; t += Time.unscaledDeltaTime)
            {
                crisisDuck = 1f - .98f * Mathf.SmoothStep(0, 1, t / .8f);
                ApplyMusicVolume();
                yield return null;
            }
            crisisDuck = .02f;
            ApplyMusicVolume();
            for (float t = 0; t < 1.0f; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0; t < 3.0f; t += Time.unscaledDeltaTime)
            {
                crisisDuck = .02f + .98f * Mathf.SmoothStep(0, 1, t / 3.0f);
                ApplyMusicVolume();
                yield return null;
            }
            crisisDuck = 1f;
            ApplyMusicVolume();
            crisisDuckRun = null;
        }

        public void PlayVoice(AudioClip clip)
        {
            if (!clip || !voice || Muted) return;
            voice.Stop();
            voice.clip = clip;
            voice.volume = Settings.voice;
            voice.Play();
        }

        public void StopVoice()
        {
            if (voice) voice.Stop();
        }

        public void PlayEffect(AudioClip clip)
        {
            if (!clip || !effects || Muted) return;
            effects.volume = EffectsVolume;
            effects.PlayOneShot(clip);
        }

        public void UpdateMusic()
        {
            switch (Route)
            {
                case "Menu": Crossfade("music/darkest-child", .70f); break;
                case "Opening": Crossfade("music/intervention", .52f, 1f, 2.10f, true); break;
                case "Interviews": Crossfade("music/intervention", .38f); break;
                case "Ending": Crossfade(null, 0f, 1f, 0f, true); break;
                default:
                    if (State.month <= 5) Crossfade("music/darkest-child", .48f, .90f);
                    else Crossfade(State.month == 6 ? "music/anabasis" : "music/katabasis", .48f);
                    break;
            }
        }

        public void ReportMusic(bool visible)
        {
            if (visible) Crossfade("music/long-dark", .42f);
            else UpdateMusic();
        }

        void Crossfade(string key, float gain, float pitch = 1f, float offset = 0, bool now = false)
        {
            var clip = RocUi.Audio(key);
            if (key == musicId && Mathf.Approximately(gain, musicGain) &&
                (currentMusic.clip == clip && Mathf.Approximately(currentMusic.pitch, pitch))) return;
            musicId = key;
            musicGain = gain;
            if (musicTransition != null)
            {
                StopCoroutine(musicTransition);
                musicTransition = null;
            }
            if (now)
            {
                nextMusic.Stop();
                currentMusic.Stop();
                currentMusic.clip = clip;
                currentMusic.pitch = pitch;
                currentMusic.loop = true;
                currentMusic.mute = Muted;
                currentMusic.volume = EffectiveMusicVolume;
                if (clip && !testMute)
                {
                    currentMusic.time = Mathf.Clamp(offset, 0, clip.length - .01f);
                    currentMusic.Play();
                }
                return;
            }
            musicTransition = StartCoroutine(BlendTrack(clip, gain, pitch));
        }

        IEnumerator BlendTrack(AudioClip clip, float gain, float pitch)
        {
            var outgoing = currentMusic;
            var incoming = nextMusic;
            float start = outgoing.volume;
            incoming.Stop();
            incoming.clip = clip;
            incoming.pitch = pitch;
            incoming.loop = true;
            incoming.mute = Muted;
            incoming.volume = 0;
            if (clip && !testMute) incoming.Play();
            for (float elapsed = 0; elapsed < .9f; elapsed += Time.unscaledDeltaTime)
            {
                float mix = Mathf.SmoothStep(0, 1, elapsed / .9f);
                outgoing.volume = (1 - mix) * start;
                incoming.volume = mix * EffectiveMusicVolume;
                yield return null;
            }
            outgoing.Stop();
            incoming.volume = EffectiveMusicVolume;
            currentMusic = incoming;
            nextMusic = outgoing;
            musicTransition = null;
        }

        T Read<T>(string name) where T : class
        {
            try
            {
                var file = Path.Combine(saveDirectory, name);
                return File.Exists(file) ? JsonUtility.FromJson<T>(File.ReadAllText(file)) : null;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not read R.O.C. save: " + error.Message);
                return null;
            }
        }

        bool Write<T>(string name, T payload)
        {
            try
            {
                Directory.CreateDirectory(saveDirectory);
                var path = Path.Combine(saveDirectory, name);
                var temp = path + ".part";
                File.WriteAllText(temp, JsonUtility.ToJson(payload, true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".previous");
                else File.Move(temp, path);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not save R.O.C. data: " + error.Message);
                return false;
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && HasSave) Persist();
        }
    }
}


