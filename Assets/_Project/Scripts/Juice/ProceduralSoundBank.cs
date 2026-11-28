using System;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Juice
{
    public sealed class ProceduralSoundBank : IInitializable, IDisposable
    {
        private const int SampleRate = 44100;

        public AudioClip WaterLoopClip { get; private set; }
        public AudioClip FireLoopClip { get; private set; }
        public AudioClip SteamClip { get; private set; }
        public AudioClip PropImpactClip { get; private set; }
        public AudioClip ExplosionClip { get; private set; }
        public AudioClip VictoryChimeClip { get; private set; }
        public AudioClip TrampolineBoingClip { get; private set; }
        public AudioClip WoodBreakClip { get; private set; }
        public AudioClip HardLandClip { get; private set; }
        public AudioClip CatMeowClip { get; private set; }
        public AudioClip RescueSavedClip { get; private set; }
        public AudioClip RagdollThudClip { get; private set; }
        public AudioClip AxeSwingClip { get; private set; }
        public AudioClip AxeChopClip { get; private set; }

        public void Initialize()
        {
            WaterLoopClip = CreateWaterLoop();
            FireLoopClip = CreateFireLoop();
            SteamClip = CreateSteamClip();
            PropImpactClip = CreatePropImpactClip();
            ExplosionClip = CreateExplosionClip();
            VictoryChimeClip = CreateVictoryChimeClip();
            TrampolineBoingClip = CreateTrampolineBoingClip();
            WoodBreakClip = CreateWoodBreakClip();
            HardLandClip = CreateHardLandClip();
            CatMeowClip = CreateCatMeowClip();
            RescueSavedClip = CreateRescueSavedClip();
            RagdollThudClip = CreateRagdollThudClip();
            AxeSwingClip = CreateAxeSwingClip();
            AxeChopClip = CreateAxeChopClip();
        }

        public void Dispose()
        {
            DestroyClip(WaterLoopClip);
            DestroyClip(FireLoopClip);
            DestroyClip(SteamClip);
            DestroyClip(PropImpactClip);
            DestroyClip(ExplosionClip);
            DestroyClip(VictoryChimeClip);
            DestroyClip(TrampolineBoingClip);
            DestroyClip(WoodBreakClip);
            DestroyClip(HardLandClip);
            DestroyClip(CatMeowClip);
            DestroyClip(RescueSavedClip);
            DestroyClip(RagdollThudClip);
            DestroyClip(AxeSwingClip);
            DestroyClip(AxeChopClip);
        }

        private static void DestroyClip(AudioClip clip)
        {
            if (clip != null)
            {
                UnityEngine.Object.Destroy(clip);
            }
        }

        private static AudioClip CreateWaterLoop()
        {
            int samples = SampleRate;
            float[] data = new float[samples];
            System.Random rng = new System.Random(101);
            float lp = 0f;
            float hpPrevIn = 0f;
            float hpPrevOut = 0f;

            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                hpPrevOut = 0.92f * (hpPrevOut + lp - hpPrevIn);
                hpPrevIn = lp;

                float phase = (i / (float)samples) * Mathf.PI * 2f;
                float mod = 0.85f + 0.15f * Mathf.Sin(phase * 6f);
                data[i] = Mathf.Clamp(hpPrevOut * mod * 0.45f, -0.9f, 0.9f);
            }

            // Crossfade loop seam
            int fade = 512;
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                data[i] = Mathf.Lerp(data[samples - fade + i], data[i], t);
            }

            return BuildClip("Proc_WaterLoop", data);
        }

        private static AudioClip CreateFireLoop()
        {
            int samples = (int)(SampleRate * 1.5f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(202);
            float rumble = 0f;
            float crackleEnv = 0f;

            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                rumble = rumble * 0.96f + white * 0.04f;
                if (rng.NextDouble() < 0.0025)
                {
                    crackleEnv = 0.8f;
                }
                crackleEnv *= 0.965f;
                float crackle = white * crackleEnv * 0.35f;
                data[i] = Mathf.Clamp(rumble * 1.4f + crackle, -0.8f, 0.8f);
            }

            return BuildClip("Proc_FireLoop", data);
        }

        private static AudioClip CreateSteamClip()
        {
            int samples = (int)(SampleRate * 0.45f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(303);
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.5f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.7f;
                prev = white;
                data[i] = Mathf.Clamp(hp * env * 0.45f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_Steam", data);
        }

        private static AudioClip CreatePropImpactClip()
        {
            int samples = (int)(SampleRate * 0.25f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(150f, 52f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
                float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 45f) * 0.35f;
                data[i] = Mathf.Clamp((thud * 0.75f + click), -0.95f, 0.95f);
            }

            return BuildClip("Proc_PropImpact", data);
        }

        private static AudioClip CreateTeammateYellClip()
        {
            int samples = (int)(SampleRate * 0.46f);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                // Two-syllable comedic "Oi-Oi!" pitch bend
                float freq = t < 0.45f
                    ? Mathf.Lerp(260f, 440f, t / 0.45f)
                    : Mathf.Lerp(320f, 520f, (t - 0.45f) / 0.55f);

                phase += (2f * Mathf.PI * freq) / SampleRate;
                float pulseEnv = t < 0.42f
                    ? Mathf.Sin((t / 0.42f) * Mathf.PI)
                    : (t > 0.48f ? Mathf.Sin(((t - 0.48f) / 0.52f) * Mathf.PI) : 0.05f);

                float voice = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.25f + Mathf.Sin(phase * 3f) * 0.15f);
                data[i] = Mathf.Clamp(voice * pulseEnv * 0.55f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_TeammateYell", data);
        }

        private static AudioClip CreateExplosionClip()
        {
            int samples = (int)(SampleRate * 0.9f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(606);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(110f, 28f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t * 4.5f);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + white * 0.14f;
                float blast = lp * Mathf.Exp(-t * 5.2f) * 1.4f;

                data[i] = Mathf.Clamp((boom * 0.7f + blast * 0.7f), -0.98f, 0.98f);
            }

            return BuildClip("Proc_Explosion", data);
        }

        private static AudioClip CreateVictoryChimeClip()
        {
            int samples = (int)(SampleRate * 0.65f);
            float[] data = new float[samples];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                int noteIdx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t * notes.Length));
                float localT = (t * notes.Length) - noteIdx;
                float freq = notes[noteIdx];
                float env = Mathf.Sin(Mathf.Min(1f, localT * 6f) * Mathf.PI * 0.5f) * Mathf.Exp(-localT * 3.5f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate));
                data[i] = Mathf.Clamp(tone * env * 0.45f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_VictoryChime", data);
        }

        private static AudioClip CreateTrampolineBoingClip()
        {
            int samples = (int)(SampleRate * 0.42f);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float vibrato = Mathf.Sin(t * Mathf.PI * 16f) * 38f * (1f - t);
                float freq = Mathf.Lerp(135f, 430f, Mathf.Pow(t, 0.55f)) + vibrato;
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t * 18f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 4.8f);
                float tone = Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 2f) * 0.22f;
                data[i] = Mathf.Clamp(tone * env * 0.65f, -0.95f, 0.95f);
            }

            return BuildClip("Proc_TrampolineBoing", data);
        }

        private static AudioClip CreateWoodBreakClip()
        {
            int samples = (int)(SampleRate * 0.36f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(707);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(125f, 44f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 9f);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.55f + white * 0.45f;
                float snap1 = Mathf.Exp(-Mathf.Abs(t - 0.02f) * 75f);
                float snap2 = Mathf.Exp(-Mathf.Abs(t - 0.09f) * 65f) * 0.85f;
                float snap3 = Mathf.Exp(-Mathf.Abs(t - 0.17f) * 55f) * 0.6f;
                float cracks = (white - lp * 0.4f) * (snap1 + snap2 + snap3);

                data[i] = Mathf.Clamp((thud * 0.5f + cracks * 0.75f), -0.95f, 0.95f);
            }

            return BuildClip("Proc_WoodBreak", data);
        }

        private static AudioClip CreateHardLandClip()
        {
            int samples = (int)(SampleRate * 0.22f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(808);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(108f, 36f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.78f + white * 0.22f;
                float crunch = lp * Mathf.Exp(-t * 28f) * 0.55f;

                data[i] = Mathf.Clamp((thump * 0.8f + crunch), -0.95f, 0.95f);
            }

            return BuildClip("Proc_HardLand", data);
        }

        private static AudioClip CreateCatMeowClip()
        {
            int samples = (int)(SampleRate * 0.36f);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = t < 0.35f
                    ? Mathf.Lerp(640f, 980f, t / 0.35f)
                    : Mathf.Lerp(980f, 510f, (t - 0.35f) / 0.65f);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 0.85f);
                float tone = Mathf.Sin(phase) * 0.62f + Mathf.Sin(phase * 2f) * 0.25f + Mathf.Sin(phase * 3f) * 0.13f;
                data[i] = Mathf.Clamp(tone * env * 0.55f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_CatMeow", data);
        }

        private static AudioClip CreateRescueSavedClip()
        {
            int samples = (int)(SampleRate * 0.45f);
            float[] data = new float[samples];
            float[] notes = { 587.33f, 880.0f };

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                int idx = t < 0.42f ? 0 : 1;
                float localT = idx == 0 ? (t / 0.42f) : ((t - 0.42f) / 0.58f);
                float env = Mathf.Sin(Mathf.Min(1f, localT * 7f) * Mathf.PI * 0.5f) * Mathf.Exp(-localT * 3.2f);
                float freq = notes[idx];
                float tone = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate)) * 0.7f
                           + Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * (i / (float)SampleRate)) * 0.25f;
                data[i] = Mathf.Clamp(tone * env * 0.5f, -0.9f, 0.9f);
            }

            return BuildClip("Proc_RescueSaved", data);
        }

        private static AudioClip CreateRagdollThudClip()
        {
            int samples = (int)(SampleRate * 0.19f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(909);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(145f, 44f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 16f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.7f + white * 0.3f;
                float slap = lp * Mathf.Exp(-t * 32f) * 0.45f;
                data[i] = Mathf.Clamp(thump * 0.75f + slap, -0.92f, 0.92f);
            }

            return BuildClip("Proc_RagdollThud", data);
        }

        private static AudioClip CreateAxeSwingClip()
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.16f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                float noise = (UnityEngine.Random.value * 2f - 1f) * 0.35f;
                float whoosh = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 110f, t) * (i / (float)SampleRate)) * 0.25f;
                data[i] = (noise + whoosh) * env;
            }
            return BuildClip("Proc_AxeSwing", data);
        }

        private static AudioClip CreateAxeChopClip()
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.14f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Exp(-t * 22f);
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 65f, t) * (i / (float)SampleRate));
                float crack = (UnityEngine.Random.value * 2f - 1f) * 0.55f * Mathf.Exp(-t * 35f);
                data[i] = (thump * 0.7f + crack) * env;
            }
            return BuildClip("Proc_AxeChop", data);
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
