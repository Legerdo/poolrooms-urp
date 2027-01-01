using System.Collections.Generic;
using UnityEngine;

namespace Pools
{
    /// <summary>
    /// Everything that is heard. Room reverb and the underwater filter sit on the listener and are blended between zones;
    /// each voice is placed and filtered along its real path through the openings. Water sounds come only from
    /// <see cref="WaterSystem.Disturbed"/>, i.e. from the record that also draws the ripple.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public sealed class AudioDirector : MonoBehaviour
    {
        public AudioBank bank; public AcousticSpace space; public PlayerMotor player; public AudioListener listener;
        const int Voices = 14; const float MasterGain = 2.2f;   // loudest moment of the route (diving in) ends near -6 dBFS

        sealed class Voice { public AudioSource Source; public AudioLowPassFilter Filter; public Vector3 Origin, Heard; public bool Wet, Own; public float Gain; public SoundEmitter Emitter; public float Cutoff = 20000, Level = 1; }
        readonly List<Voice> m_Shots = new List<Voice>(), m_Loops = new List<Voice>(); AudioSource m_Hall, m_Corridor, m_Tank, m_Lap, m_Under; AudioReverbFilter m_Reverb; AudioLowPassFilter m_Low; int m_Next, m_Last = -1; System.Random m_Random = new System.Random(77);
        float[] m_Weights; AcousticSpace.Zone m_Mix;
        /// <summary>0 in air, 1 under water. Smoothed, so crossing the surface never clicks.</summary>
        public float Underwater { get; private set; }
        public float ReverbDecay => m_Mix.decay;
        public float Cutoff => m_Low != null ? m_Low.cutoffFrequency : 0;
        public int ShotsPlayed { get; private set; }
        public int Zone { get; private set; }

        void Start()
        {
            var ear = listener.gameObject; m_Low = ear.AddComponent<AudioLowPassFilter>(); m_Low.cutoffFrequency = 22000; m_Low.lowpassResonanceQ = 1; m_Reverb = ear.AddComponent<AudioReverbFilter>(); m_Reverb.reverbPreset = AudioReverbPreset.User; m_Reverb.diffusion = 100; m_Reverb.density = 100; m_Reverb.hfReference = 5000; m_Reverb.lfReference = 250;
            for (int i = 0; i < Voices; i++) m_Shots.Add(Make("Shot " + i, false));
            foreach (var e in FindObjectsByType<SoundEmitter>()) { var v = Make("Loop " + e.name, true); v.Emitter = e; v.Wet = e.underwater; v.Source.clip = e.clip; v.Source.minDistance = e.minDistance; v.Source.maxDistance = e.maxDistance; v.Source.volume = 0; v.Source.time = (float)m_Random.NextDouble() * e.clip.length * 0.9f; v.Source.Play(); m_Loops.Add(v); }
            m_Hall = Bed(bank.airHall); m_Corridor = Bed(bank.airCorridor); m_Tank = Bed(bank.airTank); m_Lap = Bed(bank.lapping); m_Under = Bed(bank.underwater);
            m_Weights = new float[space.zones.Length]; UpdateZones(1f); ApplyReverb();
            WaterSystem.Disturbed += OnWater; player.Stepped += OnStep;
        }

        void OnDestroy() { WaterSystem.Disturbed -= OnWater; if (player != null) player.Stepped -= OnStep; }

        Voice Make(string n, bool loop)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = loop; s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1f; s.maxDistance = 60; s.dopplerLevel = 0; s.spread = 30;
            return new Voice { Source = s, Filter = g.AddComponent<AudioLowPassFilter>() };
        }

        AudioSource Bed(AudioClip c) { var g = new GameObject("Bed " + c.name); g.transform.SetParent(transform, false); var s = g.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.spatialBlend = 0; s.bypassListenerEffects = true; s.volume = 0; s.Play(); return s; }

        // ------------------------------------------------------------------ events
        AudioClip Pick(AudioClip[] set) { int i = m_Random.Next(set.Length); if (i == m_Last) i = (i + 1) % set.Length; m_Last = i; return set[i]; }

        void OnWater(WaterEvent e)
        {
            switch (e.Kind)
            {
                case WaterEventKind.Step: if (e.Body != null) Play(Pick(bank.stepWater), e.Position, 0.35f + 0.5f * e.Strength, true); break;
                case WaterEventKind.Wade: Play(Pick(bank.wade), e.Position, 0.40f + 0.45f * e.Strength, true); break;
                case WaterEventKind.Enter: Play(e.Strength > 0.45f ? bank.enterBig : bank.enterSmall, e.Position, 0.35f + 0.65f * e.Strength, true); break;
                case WaterEventKind.Exit: Play(bank.exit, e.Position, 0.5f, true); break;
                case WaterEventKind.Submerge: Play(bank.submerge, e.Position, 0.75f, true); break;
                case WaterEventKind.Surface: Play(bank.surface, e.Position, 0.6f, true); break;
                case WaterEventKind.Drip: Play(Pick(bank.drip), e.Position, 0.20f + 0.5f * e.Strength, false); break;
            }
        }

        void OnStep(Footstep s)
        {
            if (s.Surface == FootSurface.Water) { if (s.Depth > 2f && player.EyeSubmerged) Play(Pick(bank.stroke), s.Position, 0.45f, true, true); return; }   // steps in water sound through OnWater
            Play(Pick(s.Surface == FootSurface.WetTile ? bank.stepWet : bank.stepDry), s.Position, 0.20f + 0.07f * s.Speed, true);
        }

        void Play(AudioClip clip, Vector3 at, float gain, bool own, bool wet = false)
        {
            var v = m_Shots[m_Next]; m_Next = (m_Next + 1) % m_Shots.Count; v.Origin = at; v.Own = own; v.Wet = wet; v.Gain = gain; v.Source.Stop(); v.Source.clip = clip; v.Source.pitch = 0.94f + 0.12f * (float)m_Random.NextDouble(); v.Source.spatialBlend = own ? 0.55f : 1f; Place(v, at, 1f); v.Source.Play(); ShotsPlayed++;
        }

        // ------------------------------------------------------------------ propagation
        void Place(Voice v, Vector3 origin, float blend)
        {
            Vector3 ear = listener.transform.position; float gain = 1, occlusion = 0;
            if (!v.Own)
            {
                var path = space.Trace(ear, origin); Vector3 dir = path.Towards - ear; Vector3 heard = ear + (dir.sqrMagnitude > 1e-4f ? dir.normalized : listener.transform.forward) * Mathf.Max(path.Length, 0.1f);
                occlusion = Mathf.Clamp01(path.Portals * 0.16f + path.Bend * 0.75f); if (path.Portals == 0 && Physics.Linecast(ear, Vector3.MoveTowards(origin, ear, 0.25f))) occlusion = 0.38f;
                v.Heard = blend >= 1 ? heard : Vector3.Lerp(v.Heard, heard, blend);
            }
            else v.Heard = origin;
            float cutoff = 20000f * Mathf.Pow(900f / 20000f, occlusion); gain *= Mathf.Lerp(1f, 0.5f, occlusion);
            float through = v.Wet ? 1 - Underwater : v.Own ? 0 : Underwater; gain *= Mathf.Lerp(1f, 0.16f, through); cutoff = Mathf.Lerp(cutoff, Mathf.Min(cutoff, 800f), through);   // across the water surface
            v.Cutoff = blend >= 1 ? cutoff : Mathf.Lerp(v.Cutoff, cutoff, blend); v.Level = blend >= 1 ? gain : Mathf.Lerp(v.Level, gain, blend);
            v.Source.transform.position = v.Heard; v.Filter.cutoffFrequency = v.Cutoff; v.Source.volume = v.Level * (v.Emitter != null ? v.Emitter.volume : v.Gain);
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f); AudioListener.volume = GameSettings.Volume * MasterGain;
            Underwater = Mathf.Lerp(Underwater, player.EyeSubmerged ? 1f : 0f, 1 - Mathf.Exp(-dt / 0.09f)); if (Mathf.Abs(Underwater - (player.EyeSubmerged ? 1 : 0)) < 0.002f) Underwater = player.EyeSubmerged ? 1 : 0;
            float k = 1 - Mathf.Exp(-dt / 0.12f); foreach (var v in m_Loops) Place(v, v.Emitter.PositionFor(listener.transform.position), k); foreach (var v in m_Shots) if (v.Source.isPlaying && !v.Own) Place(v, v.Origin, k);
            UpdateZones(1 - Mathf.Exp(-dt / 0.22f)); ApplyReverb();
            float air = 1 - Underwater; m_Hall.volume = 0.34f * m_Mix.airHall * air; m_Corridor.volume = 0.30f * m_Mix.airCorridor * air; m_Tank.volume = 0.40f * m_Mix.airTank * air; m_Lap.volume = 0.30f * m_Mix.lapping * air; m_Under.volume = 0.62f * Underwater;
        }

        void UpdateZones(float blend)
        {
            Vector3 p = listener.transform.position; float sum = 0; Zone = space.ZoneOf(p);
            for (int i = 0; i < m_Weights.Length; i++) { float d = space.Distance(i, p); m_Weights[i] = Mathf.Exp(-d / 0.55f); if (i != Zone && d > 2.5f) m_Weights[i] = 0; sum += m_Weights[i]; }
            var m = new AcousticSpace.Zone();
            for (int i = 0; i < m_Weights.Length; i++)
            {
                float w = m_Weights[i] / sum; if (w <= 0) continue; var z = space.zones[i]; m.decay += z.decay * w; m.decayHF += z.decayHF * w; m.room += z.room * w; m.roomHF += z.roomHF * w; m.reflections += z.reflections * w; m.reverb += z.reverb * w; m.reflectionsDelay += z.reflectionsDelay * w; m.reverbDelay += z.reverbDelay * w; m.airHall += z.airHall * w; m.airCorridor += z.airCorridor * w; m.airTank += z.airTank * w; m.lapping += z.lapping * w;
            }
            float L(float a, float b) => Mathf.Lerp(a, b, blend);
            m_Mix.decay = L(m_Mix.decay, m.decay); m_Mix.decayHF = L(m_Mix.decayHF, m.decayHF); m_Mix.room = L(m_Mix.room, m.room); m_Mix.roomHF = L(m_Mix.roomHF, m.roomHF); m_Mix.reflections = L(m_Mix.reflections, m.reflections); m_Mix.reverb = L(m_Mix.reverb, m.reverb); m_Mix.reflectionsDelay = L(m_Mix.reflectionsDelay, m.reflectionsDelay); m_Mix.reverbDelay = L(m_Mix.reverbDelay, m.reverbDelay); m_Mix.airHall = L(m_Mix.airHall, m.airHall); m_Mix.airCorridor = L(m_Mix.airCorridor, m.airCorridor); m_Mix.airTank = L(m_Mix.airTank, m.airTank); m_Mix.lapping = L(m_Mix.lapping, m.lapping);
        }

        void ApplyReverb()
        {
            float u = Underwater; m_Low.cutoffFrequency = 22000f * Mathf.Pow(620f / 22000f, u);
            m_Reverb.dryLevel = 0; m_Reverb.room = Mathf.Lerp(m_Mix.room, -700, u); m_Reverb.roomHF = Mathf.Lerp(m_Mix.roomHF, -2600, u); m_Reverb.roomLF = 0; m_Reverb.decayTime = Mathf.Lerp(m_Mix.decay, 1.1f, u); m_Reverb.decayHFRatio = Mathf.Lerp(m_Mix.decayHF, 0.2f, u);
            m_Reverb.reflectionsLevel = Mathf.Lerp(m_Mix.reflections, -900, u); m_Reverb.reflectionsDelay = Mathf.Lerp(m_Mix.reflectionsDelay, 0.004f, u); m_Reverb.reverbLevel = Mathf.Lerp(m_Mix.reverb, -500, u); m_Reverb.reverbDelay = Mathf.Lerp(m_Mix.reverbDelay, 0.008f, u);
        }
    }
}
