using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// All sound is synthesised at startup: no audio files. A pool of 2D sources plays effects;
    /// one looping source plays the music. Sound and Music on/off are saved in PlayerPrefs and
    /// applied through this one gain layer (no mixer asset needed).
    /// </summary>
    public static class Sfx
    {
        public enum Id { Click, Pop, Whack, Golden, Boom, Beep, Go, Win, Correct, Wrong, Tap, Whoosh, Miss, Tick, Fuse, Clank }

        const int Rate = 44100;
        const float SfxGain = 0.8f, MusicGain = 0.32f;

        static readonly Dictionary<Id, AudioClip> clips = new Dictionary<Id, AudioClip>();
        static AudioSource[] pool;
        static AudioSource music;
        static int next;

        public static bool SoundOn
        {
            get => PlayerPrefs.GetInt("pm.sound", 1) == 1;
            set { PlayerPrefs.SetInt("pm.sound", value ? 1 : 0); }
        }

        public static bool MusicOn
        {
            get => PlayerPrefs.GetInt("pm.music", 1) == 1;
            set { PlayerPrefs.SetInt("pm.music", value ? 1 : 0); if (music != null) music.volume = value ? MusicGain : 0; }
        }

        public static bool Ready => pool != null;

        public static void Init(GameObject host)
        {
            // In the Editor, statics outlive a Play-mode restart while the sources are destroyed: rebuild then.
            if (pool != null && pool[0] != null) return;
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = host.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0;
            }
            music = host.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            music.volume = MusicOn ? MusicGain : 0;

            clips[Id.Click] = Make("click", 0.05f, (t, i) => Noise() * Env(t, 0.001f, 0.03f) * 0.5f + Sine(1800 * t) * Env(t, 0.001f, 0.025f) * 0.4f);
            clips[Id.Tap] = Make("tap", 0.06f, (t, i) => Sine(Sweep(t, 1500, 900, 0.05f)) * Env(t, 0.001f, 0.04f) * 0.6f);
            clips[Id.Pop] = Make("pop", 0.12f, (t, i) => Sine(Sweep(t, 320, 760, 0.09f)) * Env(t, 0.003f, 0.09f) * 0.55f);
            clips[Id.Whack] = MakeWhack();
            clips[Id.Golden] = Make("golden", 0.45f, (t, i) =>
                (t < 0.08f ? Square(988 * t, 0.25f) * Env(t, 0.002f, 0.08f) : Square(1319 * t, 0.25f) * Env(t - 0.08f, 0.002f, 0.34f)) * 0.3f
                + Sine(2637 * t) * Env(t - 0.08f, 0.002f, 0.2f) * 0.12f);
            clips[Id.Boom] = MakeBoom();
            clips[Id.Beep] = Make("beep", 0.16f, (t, i) => (Sine(660 * t) + Sine(1980 * t) * 0.2f) * Env(t, 0.004f, 0.14f) * 0.5f);
            clips[Id.Go] = Make("go", 0.45f, (t, i) => (Sine(990 * t) + Sine(1980 * t) * 0.35f + Square(495 * t, 0.5f) * 0.12f) * Env(t, 0.004f, 0.42f) * 0.5f);
            clips[Id.Win] = MakeFanfare();
            clips[Id.Correct] = Make("correct", 0.3f, (t, i) =>
                (Sine(880 * t) * Env(t, 0.002f, 0.09f) + Sine(1320 * t) * Env(t - 0.07f, 0.002f, 0.22f)) * 0.45f);
            clips[Id.Wrong] = Make("wrong", 0.32f, (t, i) => Square(Sweep(t, 190, 120, 0.3f), 0.5f) * Env(t, 0.004f, 0.3f) * 0.22f);
            clips[Id.Whoosh] = MakeWhoosh();
            clips[Id.Miss] = Make("miss", 0.1f, (t, i) => Noise() * Env(t, 0.002f, 0.08f) * 0.18f);
            // A short crackly hiss: a lit fuse, so a bomb popping up is heard as well as seen.
            clips[Id.Fuse] = Make("fuse", 0.32f, (t, i) => Noise() * (0.55f + 0.45f * Square(41 * t, 0.35f)) * Env(t, 0.01f, 0.3f) * 0.2f);
            clips[Id.Clank] = Make("clank", 0.22f, (t, i) => (Sine(1180 * t) + 0.6f * Sine(1730 * t) + 0.4f * Sine(2650 * t)) * Env(t, 0.001f, 0.2f) * 0.22f);
            clips[Id.Tick] = Make("tick", 0.05f, (t, i) => Sine(2400 * t) * Env(t, 0.001f, 0.04f) * 0.35f);

            music.clip = MakeMusic();
            music.Play();
        }

        /// <summary>Play an effect. <paramref name="pitchVary"/> randomises pitch slightly so repeats don't grate.</summary>
        public static void Play(Id id, float volume = 1f, float pitch = 1f, float pitchVary = 0.06f)
        {
            if (pool == null || !SoundOn || !clips.TryGetValue(id, out var clip)) return;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = pitch * (1f + UnityEngine.Random.Range(-pitchVary, pitchVary));
            src.volume = volume * SfxGain;
            src.PlayOneShot(clip);
        }

        /// <summary>For tests: how many effect sources are playing right now.</summary>
        public static int Playing()
        {
            int n = 0;
            if (pool != null) foreach (var s in pool) if (s.isPlaying) n++;
            return n;
        }

        public static bool MusicPlaying => music != null && music.isPlaying;

        // ── Synthesis helpers ─────────────────────────────────────────────────────────────

        static System.Random rng = new System.Random(7);
        static float Noise() => (float)(rng.NextDouble() * 2 - 1);
        static float Sine(float cycles) => Mathf.Sin(cycles * Mathf.PI * 2);
        static float Square(float cycles, float duty) => (cycles - Mathf.Floor(cycles)) < duty ? 1f : -1f;
        static float Tri(float cycles) { float f = cycles - Mathf.Floor(cycles); return 4 * Mathf.Abs(f - 0.5f) - 1; }

        /// <summary>Cycles elapsed for a frequency sliding from f0 to f1 over <paramref name="dur"/> (exponential).</summary>
        static float Sweep(float t, float f0, float f1, float dur)
        {
            t = Mathf.Min(t, dur);
            float k = Mathf.Log(f1 / f0) / dur;
            return Mathf.Abs(k) < 1e-4f ? f0 * t : f0 * (Mathf.Exp(k * t) - 1) / k;
        }

        /// <summary>Attack/decay envelope: linear attack, exponential-ish decay, zero outside.</summary>
        static float Env(float t, float attack, float decay)
        {
            if (t < 0) return 0;
            if (t < attack) return t / attack;
            float d = (t - attack) / decay;
            return d >= 1 ? 0 : Mathf.Pow(1 - d, 2.2f);
        }

        static AudioClip Make(string name, float seconds, Func<float, int, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)Rate, i);
            return Build(name, data);
        }

        /// <summary>5 ms fade at both ends (raw edges click), then make the clip.</summary>
        static AudioClip Build(string name, float[] data)
        {
            int fade = Mathf.Min(Rate / 200, data.Length / 2);
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                data[i] *= g;
                data[data.Length - 1 - i] *= g;
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeWhack()
        {
            int n = (int)(0.18f * Rate);
            var d = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float thump = Sine(Sweep(t, 220, 55, 0.12f)) * Env(t, 0.001f, 0.15f);
                lp += (Noise() - lp) * 0.35f;   // one-pole low-pass: a cardboard "thwack"
                float clap = lp * Env(t, 0.001f, 0.05f) * 1.6f;
                d[i] = (thump * 0.8f + clap) * 0.6f;
            }
            return Build("whack", d);
        }

        static AudioClip MakeBoom()
        {
            int n = (int)(0.9f * Rate);
            var d = new float[n];
            float brown = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + Noise() * 0.08f, -1, 1);
                lp += (Noise() - lp) * Mathf.Lerp(0.5f, 0.04f, Mathf.Clamp01(t / 0.5f));
                float body = Sine(Sweep(t, 120, 35, 0.6f)) * Env(t, 0.002f, 0.6f);
                d[i] = (body * 0.7f + lp * Env(t, 0.001f, 0.75f) * 1.2f + brown * Env(t, 0.01f, 0.85f) * 0.5f) * 0.55f;
            }
            return Build("boom", d);
        }

        static AudioClip MakeWhoosh()
        {
            int n = (int)(0.35f * Rate);
            var d = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float k = t / 0.35f;
                lp += (Noise() - lp) * Mathf.Lerp(0.03f, 0.25f, Mathf.Sin(k * Mathf.PI));
                d[i] = lp * Mathf.Sin(k * Mathf.PI) * 0.5f;
            }
            return Build("whoosh", d);
        }

        static AudioClip MakeFanfare()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float[] starts = { 0f, 0.11f, 0.22f, 0.33f };
            float[] lengths = { 0.14f, 0.14f, 0.14f, 0.75f };
            int n = (int)(1.15f * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0;
                for (int k = 0; k < notes.Length; k++)
                {
                    float lt = t - starts[k];
                    if (lt < 0 || lt > lengths[k] + 0.05f) continue;
                    float vib = k == 3 ? 1 + 0.006f * Mathf.Sin(lt * 34f) : 1;
                    float env = Env(lt, 0.006f, lengths[k]);
                    s += (Square(notes[k] * vib * lt, 0.25f) * 0.35f + Tri(notes[k] * vib * lt) * 0.6f) * env;
                }
                d[i] = s * 0.38f;
            }
            return Build("fanfare", d);
        }

        /// <summary>
        /// A 16-second upbeat chiptune loop at 120 BPM: I–V–vi–IV in C with a bouncing bass,
        /// off-beat chord stabs, a pentatonic hook and a simple kick/snare/hat kit.
        /// </summary>
        static AudioClip MakeMusic()
        {
            const float bpm = 120f;
            const float beat = 60f / bpm;          // 0.5 s
            const int bars = 8;
            int n = (int)(bars * 4 * beat * Rate);
            var d = new float[n];

            // Chord roots per bar (MIDI) and chord tones (semitones over the root).
            int[] roots = { 48, 43, 45, 41, 48, 43, 41, 43 };             // C G Am F C G F G
            int[][] chords = { new[] { 0, 4, 7 }, new[] { 0, 4, 7 }, new[] { 0, 3, 7 }, new[] { 0, 4, 7 },
                               new[] { 0, 4, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 } };
            // Melody: 8th-note steps per bar, pentatonic degrees over C (−1 = rest).
            int[] scale = { 72, 74, 76, 79, 81, 84 };
            int[][] hook =
            {
                new[] { 0, -1, 2, 3, 4, -1, 3, 2 }, new[] { 1, -1, 1, 2, 3, -1, -1, -1 },
                new[] { 4, -1, 3, 4, 5, 4, 3, -1 }, new[] { 2, -1, 1, 0, 1, -1, -1, -1 },
                new[] { 0, -1, 2, 3, 4, -1, 3, 2 }, new[] { 1, -1, 1, 2, 3, -1, 4, -1 },
                new[] { 5, 4, 3, -1, 2, -1, 1, -1 }, new[] { 1, 2, 3, -1, -1, -1, -1, -1 },
            };

            float Hz(int midi) => 440f * Mathf.Pow(2, (midi - 69) / 12f);
            float lpNoise = 0;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                int beatIdx = (int)(t / beat);
                int bar = beatIdx / 4;
                float inBeat = t - beatIdx * beat;
                int eighth = (int)(t / (beat / 2));
                float inEighth = t - eighth * (beat / 2);
                int step = eighth % 8;
                int root = roots[bar];
                float s = 0;

                // Bass: root / octave bouncing on 8ths (triangle).
                int bassNote = root - 12 + (step % 2 == 1 ? 12 : 0);
                s += Tri(Hz(bassNote) * inEighth) * Env(inEighth, 0.004f, 0.22f) * 0.42f;

                // Chord stabs on the off-beats (soft square).
                if (step % 2 == 1)
                    foreach (var iv in chords[bar])
                        s += Square(Hz(root + 12 + iv) * inEighth, 0.5f) * Env(inEighth, 0.003f, 0.12f) * 0.07f;

                // Hook (25% pulse, slight vibrato).
                int deg = hook[bar][step];
                if (deg >= 0)
                {
                    float f = Hz(scale[deg]) * (1 + 0.004f * Mathf.Sin(t * 30f));
                    s += Square(f * inEighth, 0.25f) * Env(inEighth, 0.005f, 0.24f) * 0.13f;
                }

                // Drums: kick on 1 & 3, snare on 2 & 4, hats on every 8th.
                int beatInBar = beatIdx % 4;
                if (beatInBar == 0 || beatInBar == 2)
                    s += Sine(Sweep(inBeat, 150, 45, 0.15f)) * Env(inBeat, 0.001f, 0.16f) * 0.55f;
                float nz = Noise();
                lpNoise += (nz - lpNoise) * 0.5f;
                if (beatInBar == 1 || beatInBar == 3)
                    s += lpNoise * Env(inBeat, 0.001f, 0.12f) * 0.32f;
                s += (nz - lpNoise) * Env(inEighth, 0.0005f, 0.03f) * 0.12f;

                d[i] = Mathf.Clamp(s * 0.55f, -1, 1);
            }
            return Build("music", d);
        }
    }
}
