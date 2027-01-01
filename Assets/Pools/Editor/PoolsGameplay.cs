using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using M = Pools.EditorTools.PoolsAssets.M;

namespace Pools.EditorTools
{
    /// <summary>Player, sound and moving objects placed into the finished architecture.</summary>
    public static class PoolsGameplay
    {
        const string AudioDir = PoolsAssets.Art + "/Audio";

        public static void Build(PoolsParts p)
        {
            var view = Object.FindAnyObjectByType<PoolsView>(); var cam = view.GetComponent<Camera>(); cam.fieldOfView = GameSettings.DefaultFov;
            var pg = new GameObject("Player") { layer = 2 }; pg.transform.SetPositionAndRotation(PoolsLevel.Spawn, Quaternion.Euler(0, 90, 0)); pg.AddComponent<CharacterController>(); var motor = pg.AddComponent<PlayerMotor>(); motor.eye = cam.transform;

            var ui = new GameObject("Settings Menu"); var doc = ui.AddComponent<UIDocument>(); doc.panelSettings = Panel(); var menu = ui.AddComponent<SettingsMenu>(); menu.view = cam; menu.player = motor;
            var sd = new GameObject("Session").AddComponent<SessionDirector>(); sd.player = motor; sd.view = view; sd.menu = menu;

            var bodies = Object.FindObjectsByType<WaterBody>(); WaterBody B(string n) => bodies.First(b => b.name.EndsWith(n));
            var ring = new PartMesh(); ring.Torus(0.33f, 0.095f, 56, 24, 0); var rg = p.Go("Swim Ring"); rg.AddComponent<MeshFilter>().sharedMesh = p.Save(ring.ToMesh("SwimRing")); var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = p.Mats[(int)M.Rubber]; rr.receiveGI = ReceiveGI.LightProbes;
            var f = rg.AddComponent<FloatingObject>(); f.body = B("B Pool"); f.centre = new Vector3(11.4f, 0, 19.5f); f.drift = new Vector2(1.3f, 9f); rg.transform.position = new Vector3(11.4f, PoolsLevel.Level, 19.5f);

            var bank = Bank(); var space = Space(); var ag = new GameObject("Audio"); var dir = ag.AddComponent<AudioDirector>(); dir.bank = bank; dir.space = space; dir.player = motor; dir.listener = cam.GetComponent<AudioListener>();
            int i = 0; foreach (float x in new[] { -6.6f, -1.8f, 3.0f }) Emitter(ag.transform, $"Hum {i++}", bank.hum, 0.13f, new Vector3(x, 2.6f, -7.05f), 0.7f);
            var drain = Emitter(ag.transform, "Overflow channel", bank.drain, 0.20f, new Vector3(4.125f, -0.05f, 18f), 0.7f); drain.lineA = new Vector3(4.125f, -0.05f, 6f); drain.lineB = new Vector3(4.125f, -0.05f, 30f);
            var d = ag.AddComponent<Drips>(); Drips.Spot S(float x, float y, float z, float every, float s, WaterBody b) => new Drips.Spot { position = new Vector3(x, y, z), meanInterval = every, strength = s, body = b };
            d.spots = new[] { S(6.9f, PoolsLevel.Level, 47.1f, 4.5f, 0.24f, B("C Tank")), S(10.8f, PoolsLevel.Level, 43.8f, 7.5f, 0.18f, B("C Tank")), S(0.45f, 0f, -6.9f, 5f, 0.12f, null), S(7.2f, -0.05f, -1.8f, 8f, 0.14f, B("E Foot Bath")), S(8.1f, PoolsLevel.Level, 28.2f, 11f, 0.20f, B("B Pool")) };
        }

        static SoundEmitter Emitter(Transform parent, string name, AudioClip clip, float volume, Vector3 at, float min) { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.position = at; var e = g.AddComponent<SoundEmitter>(); e.clip = clip; e.volume = volume; e.minDistance = min; return e; }

        static T Asset<T>(string path) where T : ScriptableObject { var a = AssetDatabase.LoadAssetAtPath<T>(path); if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); } return a; }

        static PanelSettings Panel()
        {
            string theme = PoolsAssets.Settings + "/Pools_Theme.tss"; if (!File.Exists(theme)) { File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n"); AssetDatabase.ImportAsset(theme); }
            var s = Asset<PanelSettings>(PoolsAssets.Settings + "/Pools_Panel.asset"); s.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme); s.scaleMode = PanelScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2Int(1920, 1080); s.match = 1; EditorUtility.SetDirty(s); return s;
        }

        static AudioBank Bank()
        {
            foreach (var path in Directory.GetFiles(AudioDir, "*.wav").Select(x => x.Replace('\\', '/')))
            {
                var ai = (AudioImporter)AssetImporter.GetAtPath(path); bool loop = path.Contains("loop_"); var want = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; var s = ai.defaultSampleSettings;
                if (s.loadType == want && s.compressionFormat == (loop ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.PCM)) continue;
                s.loadType = want; s.compressionFormat = loop ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.PCM; s.preloadAudioData = true; ai.defaultSampleSettings = s; ai.SaveAndReimport();
            }
            AudioClip C(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{n}.wav"); AudioClip[] Set(string n, int k) => Enumerable.Range(0, k).Select(i => C($"{n}_{i}")).ToArray();
            var b = Asset<AudioBank>(PoolsAssets.Settings + "/Pools_AudioBank.asset"); b.stepDry = Set("step_dry", 6); b.stepWet = Set("step_wet", 6); b.stepWater = Set("step_water", 6); b.wade = Set("wade", 6); b.stroke = Set("stroke", 5); b.drip = Set("drip", 6);
            b.enterSmall = C("enter_small"); b.enterBig = C("enter_big"); b.exit = C("exit"); b.submerge = C("submerge"); b.surface = C("surface"); b.hum = C("loop_hum"); b.airHall = C("loop_air_hall"); b.airCorridor = C("loop_air_corridor"); b.airTank = C("loop_air_tank"); b.lapping = C("loop_lapping"); b.underwater = C("loop_underwater"); b.drain = C("loop_drain"); EditorUtility.SetDirty(b); return b;
        }

        static AcousticSpace Space()
        {
            var a = Asset<AcousticSpace>(PoolsAssets.Settings + "/Pools_Acoustics.asset");
            AcousticSpace.Zone Z(string n, Vector3 min, Vector3 max, float decay, float hf, float room, float roomHF, float refl, float rd, float rev, float vd, float hall, float corr, float tank, float lap) => new AcousticSpace.Zone { name = n, min = min, max = max, decay = decay, decayHF = hf, room = room, roomHF = roomHF, reflections = refl, reflectionsDelay = rd, reverb = rev, reverbDelay = vd, airHall = hall, airCorridor = corr, airTank = tank, lapping = lap };
            a.zones = new[]   // the flooded passage comes first: its box lies inside the bounds of B and C
            {
                Z("Flooded passage", new Vector3(7.5f, -3f, 30f), new Vector3(9.9f, -0.9f, 42.6f), 1.2f, 0.3f, -900, -1500, -700, 0.005f, -400, 0.010f, 0, 0, 0, 0),
                Z("A corridor", new Vector3(-9f, 0, -8.1f), new Vector3(8.1f, 2.7f, -6f), 1.05f, 0.70f, -750, -350, -500, 0.006f, -350, 0.011f, 0.05f, 1, 0, 0),
                Z("A exit leg", new Vector3(6f, -0.15f, -6f), new Vector3(8.1f, 2.7f, 0), 1.25f, 0.65f, -750, -450, -600, 0.007f, -350, 0.012f, 0.35f, 0.6f, 0, 0.15f),
                Z("B hall", new Vector3(0, -3f, 0), new Vector3(21f, 9f, 36f), 3.60f, 0.52f, -950, -700, -1700, 0.034f, -250, 0.052f, 1, 0, 0.1f, 1),
                Z("Passage", new Vector3(1.5f, 0, 36f), new Vector3(3.6f, 2.7f, 39.6f), 1.15f, 0.60f, -800, -600, -600, 0.006f, -350, 0.011f, 0.35f, 0.3f, 0.35f, 0.2f),
                Z("C tank room", new Vector3(0, -4.8f, 39.6f), new Vector3(12f, 5.4f, 52.2f), 2.30f, 0.45f, -750, -950, -1100, 0.016f, -200, 0.026f, 0.05f, 0, 1, 0.45f),
            };
            AcousticSpace.Portal Q(int x, int y, float px, float py, float pz) => new AcousticSpace.Portal { a = x, b = y, centre = new Vector3(px, py, pz) };
            a.portals = new[] { Q(1, 2, 7.05f, 1.35f, -6f), Q(2, 3, 7.05f, 1.35f, 0), Q(3, 4, 2.55f, 1.3f, 36f), Q(4, 5, 2.55f, 1.3f, 39.6f), Q(3, 0, 8.7f, -1.95f, 30f), Q(0, 5, 8.7f, -1.95f, 42.6f) }; EditorUtility.SetDirty(a); return a;
        }
    }
}
