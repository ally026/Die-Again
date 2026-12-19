using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: AudioManager (Singleton).
    /// Keeps one shared audio instance across scenes, plays sound effects for death, respawn,
    /// switches, doors and hazards, changes music between menus and levels, and distorts sound
    /// as the world gets more corrupted. Any clip left empty is replaced by a generated placeholder
    /// sound so the game is never silent during development.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Music")]
        public AudioClip menuMusic;
        public AudioClip levelMusic;
        [Range(0f, 1f)] public float musicVolume = 0.45f;

        [Header("Sound effects")]
        public AudioClip deathClip;
        public AudioClip respawnClip;
        public AudioClip echoClip;
        public AudioClip switchOnClip;
        public AudioClip switchOffClip;
        public AudioClip doorOpenClip;
        public AudioClip doorCloseClip;
        public AudioClip hazardOnClip;
        public AudioClip checkpointClip;
        public AudioClip abilityClip;
        public AudioClip levelCompleteClip;
        public AudioClip levelFailedClip;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;

        private AudioSource _music;
        private AudioSource _sfx;
        private AudioDistortionFilter _musicDistortion;
        private AudioLowPassFilter _musicLowPass;
        private AudioDistortionFilter _sfxDistortion;
        private float _corruption;

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var prefab = Resources.Load<AudioManager>("DieAgain/AudioManager");
            if (prefab != null) Instantiate(prefab).name = "AudioManager";
            else new GameObject("AudioManager").AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            var musicGo = new GameObject("Music");
            musicGo.transform.SetParent(transform, false);
            _music = musicGo.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = musicVolume;
            _musicDistortion = musicGo.AddComponent<AudioDistortionFilter>();
            _musicDistortion.distortionLevel = 0f;
            _musicLowPass = musicGo.AddComponent<AudioLowPassFilter>();
            _musicLowPass.cutoffFrequency = 22000f;

            var sfxGo = new GameObject("SFX");
            sfxGo.transform.SetParent(transform, false);
            _sfx = sfxGo.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfxDistortion = sfxGo.AddComponent<AudioDistortionFilter>();
            _sfxDistortion.distortionLevel = 0f;

            FillMissingClips();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Subscribe<PlayerRespawnedEvent>(OnRespawned);
            EventBus.Subscribe<EchoCreatedEvent>(OnEchoCreated);
            EventBus.Subscribe<SwitchActivatedEvent>(OnSwitchOn);
            EventBus.Subscribe<SwitchReleasedEvent>(OnSwitchOff);
            EventBus.Subscribe<DoorStateChangedEvent>(OnDoor);
            EventBus.Subscribe<HazardStateChangedEvent>(OnHazard);
            EventBus.Subscribe<CheckpointReachedEvent>(OnCheckpoint);
            EventBus.Subscribe<AbilityChangedEvent>(OnAbility);
            EventBus.Subscribe<LevelCompletedEvent>(OnLevelCompleted);
            EventBus.Subscribe<LevelFailedEvent>(OnLevelFailed);
            EventBus.Subscribe<LevelStartedEvent>(OnLevelStarted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Unsubscribe<PlayerRespawnedEvent>(OnRespawned);
            EventBus.Unsubscribe<EchoCreatedEvent>(OnEchoCreated);
            EventBus.Unsubscribe<SwitchActivatedEvent>(OnSwitchOn);
            EventBus.Unsubscribe<SwitchReleasedEvent>(OnSwitchOff);
            EventBus.Unsubscribe<DoorStateChangedEvent>(OnDoor);
            EventBus.Unsubscribe<HazardStateChangedEvent>(OnHazard);
            EventBus.Unsubscribe<CheckpointReachedEvent>(OnCheckpoint);
            EventBus.Unsubscribe<AbilityChangedEvent>(OnAbility);
            EventBus.Unsubscribe<LevelCompletedEvent>(OnLevelCompleted);
            EventBus.Unsubscribe<LevelFailedEvent>(OnLevelFailed);
            EventBus.Unsubscribe<LevelStartedEvent>(OnLevelStarted);
        }

        // ------------------------------------------------------------------ public API

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || _sfx == null) return;
            // Corruption detunes effects slightly.
            _sfx.pitch = 1f + Random.Range(-0.25f, 0.1f) * _corruption;
            _sfx.PlayOneShot(clip, sfxVolume * volumeScale);
        }

        public void PlayMenuMusic() => PlayMusic(menuMusic);

        public void PlayLevelMusic(AudioClip overrideClip) => PlayMusic(overrideClip != null ? overrideClip : levelMusic);

        public void PlayMusic(AudioClip clip)
        {
            if (_music == null) return;
            if (clip == null)
            {
                _music.Stop();
                return;
            }
            if (_music.clip == clip && _music.isPlaying) return;
            _music.clip = clip;
            _music.volume = musicVolume;
            _music.Play();
        }

        /// <summary>Called by CorruptionEffects. 0 = clean sound, 1 = heavily distorted.</summary>
        public void SetDistortion(float level)
        {
            _corruption = Mathf.Clamp01(level);
            if (_musicDistortion != null) _musicDistortion.distortionLevel = _corruption * 0.55f;
            if (_sfxDistortion != null) _sfxDistortion.distortionLevel = _corruption * 0.35f;
            if (_musicLowPass != null) _musicLowPass.cutoffFrequency = Mathf.Lerp(22000f, 1400f, _corruption);
            if (_music != null) _music.pitch = Mathf.Lerp(1f, 0.88f, _corruption);
        }

        // ------------------------------------------------------------------ event handlers

        private void OnLevelStarted(LevelStartedEvent e) => SetDistortion(0f);
        private void OnPlayerDied(PlayerDiedEvent e) => PlaySfx(deathClip);
        private void OnRespawned(PlayerRespawnedEvent e) => PlaySfx(respawnClip, 0.7f);
        private void OnEchoCreated(EchoCreatedEvent e) => PlaySfx(echoClip, 0.6f);
        private void OnSwitchOn(SwitchActivatedEvent e) => PlaySfx(switchOnClip);
        private void OnSwitchOff(SwitchReleasedEvent e) => PlaySfx(switchOffClip, 0.7f);
        private void OnDoor(DoorStateChangedEvent e) => PlaySfx(e.Open ? doorOpenClip : doorCloseClip);
        private void OnHazard(HazardStateChangedEvent e) { if (e.Active && e.Hazard != null && e.Hazard.IsOnScreen) PlaySfx(hazardOnClip, 0.25f); }
        private void OnCheckpoint(CheckpointReachedEvent e) => PlaySfx(checkpointClip);
        private void OnAbility(AbilityChangedEvent e) { if (e.Ability != AbilityType.None) PlaySfx(abilityClip); }
        private void OnLevelCompleted(LevelCompletedEvent e) => PlaySfx(levelCompleteClip);
        private void OnLevelFailed(LevelFailedEvent e) => PlaySfx(levelFailedClip);

        // ------------------------------------------------------------------ placeholder sounds

        private void FillMissingClips()
        {
            if (menuMusic == null) menuMusic = Synth.Ambient("menuMusic", 55f, 0.25f, 4f, 16f);
            if (levelMusic == null) levelMusic = Synth.Ambient("levelMusic", 49f, 0.5f, 2f, 16f);
            if (deathClip == null) deathClip = Synth.Sweep("death", 520f, 70f, 0.45f, Synth.Wave.Square, 0.35f);
            if (respawnClip == null) respawnClip = Synth.Sweep("respawn", 220f, 880f, 0.25f, Synth.Wave.Sine, 0.4f);
            if (echoClip == null) echoClip = Synth.Sweep("echo", 660f, 330f, 0.35f, Synth.Wave.Sine, 0.25f, echo: true);
            if (switchOnClip == null) switchOnClip = Synth.Sweep("switchOn", 900f, 1200f, 0.06f, Synth.Wave.Square, 0.25f);
            if (switchOffClip == null) switchOffClip = Synth.Sweep("switchOff", 700f, 500f, 0.06f, Synth.Wave.Square, 0.2f);
            if (doorOpenClip == null) doorOpenClip = Synth.Sweep("doorOpen", 90f, 160f, 0.35f, Synth.Wave.Saw, 0.3f);
            if (doorCloseClip == null) doorCloseClip = Synth.Sweep("doorClose", 160f, 70f, 0.3f, Synth.Wave.Saw, 0.3f);
            if (hazardOnClip == null) hazardOnClip = Synth.Noise("hazard", 0.08f, 0.2f);
            if (checkpointClip == null) checkpointClip = Synth.Arpeggio("checkpoint", new[] { 523f, 659f, 784f }, 0.08f, 0.3f);
            if (abilityClip == null) abilityClip = Synth.Arpeggio("ability", new[] { 392f, 523f, 784f, 1046f }, 0.06f, 0.3f);
            if (levelCompleteClip == null) levelCompleteClip = Synth.Arpeggio("complete", new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.1f, 0.35f);
            if (levelFailedClip == null) levelFailedClip = Synth.Arpeggio("failed", new[] { 392f, 330f, 262f, 196f }, 0.15f, 0.35f);
        }

        /// <summary>Tiny procedural sound generator used only for placeholder sounds.</summary>
        private static class Synth
        {
            public enum Wave { Sine, Square, Saw }
            private const int Rate = 44100;

            public static AudioClip Sweep(string name, float f0, float f1, float seconds, Wave wave, float vol, bool echo = false)
            {
                int n = Mathf.CeilToInt(seconds * Rate);
                var data = new float[n];
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n;
                    float f = Mathf.Lerp(f0, f1, t);
                    phase += f / Rate;
                    float s = Osc(wave, (float)(phase % 1.0));
                    float env = Mathf.Min(1f, i / (Rate * 0.005f)) * (1f - t);
                    data[i] = s * env * vol;
                }
                if (echo)
                {
                    int d = Rate / 12;
                    for (int i = d; i < n; i++) data[i] += data[i - d] * 0.45f;
                }
                return Make(name, data);
            }

            /// <summary>Looping ambient track: a slow drone with a soft repeating blip, used as placeholder music.</summary>
            public static AudioClip Ambient(string name, float root, float pulseVolume, float pulseEvery, float seconds)
            {
                const int rate = 22050;
                int n = Mathf.CeilToInt(seconds * rate);
                var data = new float[n];
                float[] blip = { root * 8f, root * 12f, root * 9f, root * 6f };
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / seconds * 2f);
                    float drone = Mathf.Sin(2f * Mathf.PI * root * t) * 0.5f
                                + Mathf.Sin(2f * Mathf.PI * root * 1.5f * t) * 0.25f
                                + Mathf.Sin(2f * Mathf.PI * root * 2.01f * t) * 0.15f;
                    float local = t % pulseEvery;
                    int note = Mathf.FloorToInt(t / pulseEvery) % blip.Length;
                    float pulse = Mathf.Sin(2f * Mathf.PI * blip[note] * t) * Mathf.Exp(-local * 6f) * pulseVolume;
                    data[i] = (drone * lfo * 0.22f + pulse * 0.12f);
                }
                // Fade the loop seam.
                int fade = rate / 20;
                for (int i = 0; i < fade; i++)
                {
                    float k = i / (float)fade;
                    data[i] *= k;
                    data[n - 1 - i] *= k;
                }
                var clip = AudioClip.Create("gen_" + name, n, 1, rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            public static AudioClip Noise(string name, float seconds, float vol)
            {
                int n = Mathf.CeilToInt(seconds * Rate);
                var data = new float[n];
                var rng = new System.Random(7);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n;
                    data[i] = ((float)rng.NextDouble() * 2f - 1f) * (1f - t) * vol;
                }
                return Make(name, data);
            }

            public static AudioClip Arpeggio(string name, float[] notes, float noteSeconds, float vol)
            {
                int per = Mathf.CeilToInt(noteSeconds * Rate);
                var data = new float[per * notes.Length];
                for (int k = 0; k < notes.Length; k++)
                {
                    double phase = 0;
                    for (int i = 0; i < per; i++)
                    {
                        phase += notes[k] / Rate;
                        float env = 1f - i / (float)per;
                        data[k * per + i] = Osc(Wave.Square, (float)(phase % 1.0)) * env * vol * 0.6f;
                    }
                }
                return Make(name, data);
            }

            private static float Osc(Wave w, float p)
            {
                switch (w)
                {
                    case Wave.Square: return p < 0.5f ? 1f : -1f;
                    case Wave.Saw: return p * 2f - 1f;
                    default: return Mathf.Sin(p * Mathf.PI * 2f);
                }
            }

            private static AudioClip Make(string name, float[] data)
            {
                var clip = AudioClip.Create("gen_" + name, data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }
        }
    }
}
