using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Pools.Tests
{
    /// <summary>The real scene, controller and collision, driven through the same input interface as the keyboard.</summary>
    public sealed class MovementTests
    {
        sealed class Scripted : IPlayerInput { public Func<PlayerMotor, float, PlayerIntent> Act; public PlayerIntent Read(PlayerMotor m, float dt) => Act != null ? Act(m, dt) : default; }

        PlayerMotor m_Player; readonly Scripted m_Input = new Scripted();

        [UnitySetUp] public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Poolrooms"); yield return null;
            m_Player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); Assert.NotNull(m_Player); foreach (var menu in UnityEngine.Object.FindObjectsByType<SettingsMenu>()) menu.CaptureCursor = false; m_Input.Act = null; m_Player.Input = m_Input; Time.timeScale = 1;
        }
        [TearDown] public void Restore() => Time.timeScale = 1;

        // room volumes from the design dimensions (feet position); anything else is outside the building
        static readonly Bounds[] s_Rooms =
        {
            Box(-9.1f, 8.2f, -0.2f, 2.8f, -8.2f, -5.9f), Box(5.9f, 8.2f, -0.3f, 2.8f, -8.2f, 0.1f), Box(-0.1f, 21.1f, -3.2f, 9f, -0.1f, 36.1f), Box(1.4f, 3.7f, -0.1f, 3f, 35.9f, 39.7f), Box(-0.1f, 12.1f, -5f, 5.4f, 39.5f, 52.3f), Box(7.4f, 10f, -3.2f, -0.7f, 29.9f, 42.7f),
        };
        static Bounds Box(float x0, float x1, float y0, float y1, float z0, float z1) { var b = new Bounds(); b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); return b; }
        static bool InBuilding(Vector3 p) => s_Rooms.Any(r => r.Contains(p));

        IEnumerator For(float seconds, Action each = null) { float end = Time.time + seconds; while (Time.time < end) { each?.Invoke(); yield return null; } }

        [UnityTest] public IEnumerator WallsStopThePlayer()
        {
            var starts = new[] { new Vector3(-7f, 0.02f, -7.05f), new Vector3(7.05f, 0.02f, -4.5f), new Vector3(2f, 0.02f, 20f), new Vector3(18.5f, 0.02f, 33f), new Vector3(2.5f, 0.02f, 38f), new Vector3(1.5f, 0.02f, 45f) };
            Time.timeScale = 2;
            foreach (var s in starts) for (int k = 0; k < 4; k++)
            {
                m_Player.Place(s, k * 90 + 20); m_Input.Act = (m, dt) => new PlayerIntent { Move = Vector2.up, Brisk = true };
                yield return For(1.6f, () => Assert.IsTrue(InBuilding(m_Player.transform.position), $"left the building at {m_Player.transform.position} from {s} heading {k * 90 + 20}"));
            }
        }

        [UnityTest] public IEnumerator RandomWanderingNeverLeavesTheBuilding([Values(11, 29, 47)] int seed)
        {
            var rng = new System.Random(seed); var starts = new[] { new Vector3(7.05f, 0.02f, 2f), new Vector3(1.5f, 0.02f, 45f), new Vector3(0f, 0.02f, -7f), new Vector3(3.9f, 0.02f, 15f) }; float turn = 0, next = 0; Vector2 move = Vector2.up; float vertical = 0; bool swam = false; Time.timeScale = 4;
            foreach (var s in starts)
            {
                m_Player.Place(s, (float)rng.NextDouble() * 360);
                m_Input.Act = (m, dt) =>
                {
                    next -= dt; if (next <= 0) { next = 0.5f + (float)rng.NextDouble() * 2.5f; turn = ((float)rng.NextDouble() - 0.5f) * 140f; move = Vector2.ClampMagnitude(new Vector2((float)rng.NextDouble() - 0.5f, 0.4f + (float)rng.NextDouble()), 1); vertical = rng.NextDouble() < 0.4 ? (float)rng.NextDouble() * 2 - 1 : 0; }
                    return new PlayerIntent { Move = move, Look = new Vector2(turn * dt, (-Mathf.Sin(m.Yaw * 0.05f) * 20 - m.Pitch) * dt), Vertical = vertical, Brisk = true };
                };
                yield return For(24f, () => { swam |= m_Player.Swimming; Vector3 p = m_Player.transform.position; Assert.IsTrue(InBuilding(p), $"outside at {p}, seed {seed}"); Assert.IsFalse(float.IsNaN(p.x + p.y + p.z)); });
            }
            TestContext.WriteLine($"swam {swam}, posture changes {m_Player.StateChanges}, submerge changes {m_Player.SubmergeChanges}");
        }

        [UnityTest, Timeout(240000)] public IEnumerator RouteConnectsEveryRoom()
        {
            var route = new RouteDriver(RouteDriver.Standard); m_Player.Input = route; Time.timeScale = 4; Vector3 last = m_Player.transform.position; var visited = new bool[s_Rooms.Length]; float longest = 0;
            while (!route.Finished && route.Failure == null)
            {
                yield return null; Vector3 p = m_Player.transform.position; bool posture = m_Player.Swimming; longest = Mathf.Max(longest, new Vector2(p.x - last.x, p.z - last.z).magnitude / Mathf.Max(Time.deltaTime, 1e-4f)); last = p;
                Assert.IsTrue(InBuilding(p), $"outside at {p}"); for (int i = 0; i < s_Rooms.Length; i++) visited[i] |= s_Rooms[i].Contains(p);
            }
            Assert.IsNull(route.Failure, string.Join("\n", route.Log)); Assert.IsTrue(visited.All(v => v), "a room was not visited"); Assert.Less(longest, 3.5f, "horizontal speed above walking speed: something teleported the player");
            foreach (var c in RouteDriver.Standard.Where(c => c.checkpoint)) Assert.IsTrue(route.Log.Any(l => l.Contains("CHECKPOINT " + c.name)), c.name);
            Assert.AreEqual(2, m_Player.StateChanges, "walk > swim > walk"); Assert.AreEqual(2, m_Player.SubmergeChanges, "one dive, one surfacing");
        }

        [UnityTest] public IEnumerator StairsLeadInAndOutOfTheWater()
        {
            m_Player.Place(new Vector3(6.3f, 0.02f, 5f), 0); var depths = new List<float>(); int events = 0; void On(WaterEvent e) { if (e.Kind == WaterEventKind.Enter || e.Kind == WaterEventKind.Exit) events++; } WaterSystem.Disturbed += On;
            m_Input.Act = (m, dt) => new PlayerIntent { Move = Vector2.up }; yield return For(7f, () => depths.Add(m_Player.WaterDepth)); Assert.Greater(depths.Max(), 1.0f, "never got to the pool floor"); Assert.IsFalse(m_Player.EyeSubmerged); Assert.AreEqual(1, events, "one entry event");
            m_Input.Act = (m, dt) => new PlayerIntent { Move = Vector2.down }; yield return For(11f); WaterSystem.Disturbed -= On;
            Assert.Less(m_Player.transform.position.z, 5.9f, "did not get out"); Assert.IsFalse(m_Player.Swimming); Assert.Less(Mathf.Abs(m_Player.transform.position.y), 0.06f); Assert.AreEqual(2, events, "one entry and one exit event");
        }

        [UnityTest] public IEnumerator FloatingAtTheSurfaceDoesNotFlicker()
        {
            m_Player.Place(new Vector3(10f, -2.2f, 26f), 180); m_Input.Act = (m, dt) => new PlayerIntent { Vertical = 1 }; yield return For(5f); Assert.IsTrue(m_Player.Swimming); Assert.IsFalse(m_Player.EyeSubmerged, "did not come up");
            int submerge = m_Player.SubmergeChanges, state = m_Player.StateChanges; m_Input.Act = null; yield return For(12f); Assert.AreEqual(submerge, m_Player.SubmergeChanges, "eye state changed while floating"); Assert.AreEqual(state, m_Player.StateChanges);
        }

        /// <summary>Holds the eye exactly on the moving water line, where a plain comparison would switch with every wave.</summary>
        [UnityTest] public IEnumerator EyeOnTheWaterLineSwitchesRarely()
        {
            m_Player.Place(new Vector3(10f, -2.2f, 26f), 180); m_Input.Act = (m, dt) => new PlayerIntent { Vertical = 1 }; yield return For(4f); m_Player.floatEye = 0f; m_Input.Act = null; yield return For(1.5f); int before = m_Player.SubmergeChanges; float start = Time.time, lastChange = -9, shortest = 9; int count = before; 
            yield return For(15f, () => { if (m_Player.SubmergeChanges != count) { count = m_Player.SubmergeChanges; shortest = Mathf.Min(shortest, Time.time - lastChange); lastChange = Time.time; } });
            TestContext.WriteLine($"{count - before} changes in 15 s, shortest interval {shortest:0.000} s"); Assert.LessOrEqual(count - before, 4); Assert.Greater(shortest, 0.25f);
        }

        /// <summary>Walking to and fro across the depth where wading becomes swimming must not toggle the posture.</summary>
        [UnityTest] public IEnumerator PostureHasHysteresis()
        {
            m_Player.Place(new Vector3(10f, -1.3f, 13f), 0); m_Input.Act = (m, dt) => new PlayerIntent { Move = Vector2.up }; float limit = Time.time + 20; while (!m_Player.Swimming && Time.time < limit) yield return null; Assert.IsTrue(m_Player.Swimming, "never started to swim on the slope");
            int before = m_Player.StateChanges; yield return For(16f, () => { float s = Mathf.Sin(Time.time * 2.2f); m_Input.Act = (m, dt) => new PlayerIntent { Move = new Vector2(0, s * 0.35f) }; }); TestContext.WriteLine($"{m_Player.StateChanges - before} posture changes in 16 s"); Assert.LessOrEqual(m_Player.StateChanges - before, 2);
        }

        [UnityTest] public IEnumerator UnderwaterStateReachesEveryConsumer()
        {
            m_Player.Place(new Vector3(8.7f, -2.6f, 36f), 0); yield return For(1.5f); Assert.IsTrue(m_Player.EyeSubmerged, "flooded tunnel"); Assert.IsTrue(m_Player.Swimming); var audio = UnityEngine.Object.FindAnyObjectByType<AudioDirector>(); yield return For(1f); Assert.Greater(audio.Underwater, 0.95f); Assert.Less(audio.Cutoff, 3000f);
            m_Player.Place(new Vector3(2f, 0.02f, 20f), 0); yield return For(2.5f); Assert.IsFalse(m_Player.EyeSubmerged); Assert.Less(audio.Underwater, 0.05f); Assert.Greater(audio.Cutoff, 15000f);
        }

        [UnityTest] public IEnumerator RoomsSoundDifferent()
        {
            var audio = UnityEngine.Object.FindAnyObjectByType<AudioDirector>(); var decay = new List<float>();
            foreach (var p in new[] { new Vector3(-5f, 0.02f, -7.05f), new Vector3(10f, 0.02f, 3f), new Vector3(1.5f, 0.02f, 45f) }) { m_Player.Place(p, 0); yield return For(2.5f); decay.Add(audio.ReverbDecay); }
            TestContext.WriteLine(string.Join(", ", decay)); Assert.Greater(decay[1], decay[0] * 1.5f); Assert.Greater(Mathf.Abs(decay[2] - decay[0]), 0.3f);
        }

        [UnityTest] public IEnumerator SettingsAreKeptInRange()
        {
            float s = GameSettings.Sensitivity, f = GameSettings.Fov; try { GameSettings.Fov = 300; Assert.LessOrEqual(GameSettings.Fov, 110); GameSettings.Fov = 1; Assert.GreaterOrEqual(GameSettings.Fov, 50); GameSettings.Sensitivity = -5; Assert.Greater(GameSettings.Sensitivity, 0); } finally { GameSettings.Sensitivity = s; GameSettings.Fov = f; }
            yield return null;
        }
    }
}
