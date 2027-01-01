using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pools
{
    /// <summary>
    /// Plays the fixed verification route by producing ordinary input for <see cref="PlayerMotor"/>: move axes and look
    /// deltas with a limited turn rate. It never writes a transform, so walls, stairs and water act as for a person.
    /// </summary>
    public sealed class RouteDriver : IPlayerInput
    {
        [Serializable] public struct Point
        {
            public string name; public Vector3 to; public bool swim; public bool hasGaze; public Vector3 gaze; public float wait, radius, timeout; public bool checkpoint;
        }

        readonly IReadOnlyList<Point> m_Points; int m_Index; float m_Time, m_PointTime, m_Wait; Vector2 m_Turn;
        public bool Loop, Hold; public int Laps { get; private set; }
        public bool Finished { get; private set; }
        public string Failure { get; private set; }
        public int Index => m_Index;
        public float Elapsed => m_Time;
        public readonly List<string> Log = new List<string>();
        public event Action<string> Reached;
        public string CurrentName => m_Index < m_Points.Count ? m_Points[m_Index].name : "end";

        public RouteDriver(IReadOnlyList<Point> points) { m_Points = points; }

        public PlayerIntent Read(PlayerMotor motor, float dt)
        {
            var i = new PlayerIntent(); if (Hold || Finished || Failure != null) return i;
            m_Time += dt; m_PointTime += dt; var p = m_Points[m_Index]; Vector3 eye = motor.EyePosition, feet = motor.transform.position;
            Vector3 delta = (p.swim && motor.Swimming ? p.to - eye : p.to - feet); if (!p.swim || !motor.Swimming) delta.y = 0;
            bool there = delta.magnitude < (p.radius > 0 ? p.radius : 0.25f);
            if (there || m_Wait > 0)
            {
                m_Wait += dt;
                if (m_Wait >= p.wait) { Arrive(p, feet); return Steer(motor, i, p, delta, dt); }
            }
            else if (m_PointTime > (p.timeout > 0 ? p.timeout : 40f)) { Failure = $"timeout at '{p.name}' eye {eye} feet {feet} swimming {motor.Swimming}"; Log.Add($"{m_Time:0.00}s FAIL {Failure}"); return i; }
            else
            {
                Vector3 flat = new Vector3(delta.x, 0, delta.z); float slow = Mathf.Clamp01(delta.magnitude / 0.35f);
                if (p.swim && motor.Swimming)
                {
                    Vector3 local = Quaternion.Inverse(Quaternion.Euler(-motor.Pitch, motor.Yaw, 0)) * delta.normalized; i.Move = new Vector2(local.x, Mathf.Max(local.z, 0)) * slow;
                    Vector3 residual = delta.normalized - Quaternion.Euler(-motor.Pitch, motor.Yaw, 0) * new Vector3(i.Move.x, 0, i.Move.y); i.Vertical = Mathf.Clamp(residual.y * 1.2f, -1, 1); if (Mathf.Abs(i.Vertical) < 0.12f) i.Vertical = 0;
                }
                else { Vector3 local = Quaternion.Inverse(Quaternion.Euler(0, motor.Yaw, 0)) * flat.normalized; i.Move = new Vector2(local.x, local.z) * Mathf.Max(slow, 0.35f); }
            }
            return Steer(motor, i, p, delta, dt);
        }

        void Arrive(Point p, Vector3 feet)
        {
            Log.Add($"{m_Time:0.00}s lap {Laps} {(p.checkpoint ? "CHECKPOINT" : "point")} {p.name} feet ({feet.x:0.00}, {feet.y:0.00}, {feet.z:0.00})"); Reached?.Invoke(p.name);
            m_Wait = 0; m_PointTime = 0; m_Index++; if (m_Index < m_Points.Count) return;
            Laps++; if (Loop) m_Index = 0; else Finished = true;
        }

        PlayerIntent Steer(PlayerMotor motor, PlayerIntent i, Point p, Vector3 delta, float dt)
        {
            if (Finished) return i;
            Vector3 look = p.hasGaze ? p.gaze - motor.EyePosition : delta; if (!p.hasGaze && !(p.swim && motor.Swimming)) { look.y = 0; look = look.normalized + Vector3.down * 0.07f; }
            if (!p.hasGaze && delta.magnitude < 0.5f) return Smooth(i, Vector2.zero, dt);
            float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, pitch = Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg;
            float ey = Mathf.DeltaAngle(motor.Yaw, yaw), ep = pitch - motor.Pitch;
            return Smooth(i, new Vector2(Mathf.Clamp(ey * 2.4f, -95f, 95f), Mathf.Clamp(ep * 2.2f, -55f, 55f)), dt);
        }

        PlayerIntent Smooth(PlayerIntent i, Vector2 rate, float dt) { m_Turn = Vector2.Lerp(m_Turn, rate, 1 - Mathf.Exp(-7f * dt)); i.Look = m_Turn * dt; return i; }

        // ------------------------------------------------------------------ the frozen route
        static Point W(string n, float x, float z, float wait = 0, bool cp = false, Vector3? gaze = null, float radius = 0.3f) => new Point { name = n, to = new Vector3(x, 0, z), wait = wait, checkpoint = cp, hasGaze = gaze.HasValue, gaze = gaze ?? Vector3.zero, radius = radius };
        static Point Sw(string n, float x, float y, float z, float wait = 0, bool cp = false, Vector3? gaze = null, float radius = 0.35f) => new Point { name = n, to = new Vector3(x, y, z), swim = true, wait = wait, checkpoint = cp, hasGaze = gaze.HasValue, gaze = gaze ?? Vector3.zero, radius = radius };

        public static readonly Point[] Standard =
        {
            W("A entrance", -7.8f, -7.05f, 0.6f, true, new Vector3(0, 1.45f, -7.05f)),
            W("A puddle", 1.2f, -6.95f), W("A past puddle", 3.9f, -7.05f),
            W("A look back", 4.2f, -7.05f, 2.2f, false, new Vector3(-1.5f, 0.7f, -6.9f)),
            W("A bend", 6.6f, -6.75f, 0, true), W("A exit leg", 7.05f, -4.8f), W("A foot bath", 7.05f, -1.8f),
            W("B reveal", 7.05f, 1.2f, 1.6f, true, new Vector3(11f, 1.9f, 17f)),
            W("B south west corner", 4.0f, 4.5f),
            W("B edge 1", 4.0f, 7.5f, 0, true, new Vector3(14.85f, 0.2f, 13.2f)),
            W("B edge 2 column leaves view", 4.0f, 17.4f, 0, true, new Vector3(13.5f, -0.9f, 10.8f)),
            W("B edge 3", 4.0f, 27.9f, 0.8f, true, new Vector3(15.5f, 0.6f, 20.4f)),
            W("B north west", 2.6f, 33.0f), W("Passage in", 2.55f, 36.3f), W("Passage out", 2.55f, 40.2f, 0, true),
            W("C west deck", 1.5f, 44.4f, 1.2f, false, new Vector3(8.5f, -1.4f, 45.6f)), W("C stair head", 1.7f, 49.5f), W("C stair top", 2.7f, 49.5f, 0, true, new Vector3(7.5f, -1.5f, 49.5f)),
            new Point { name = "C stair down", to = new Vector3(6.6f, 0, 49.5f), hasGaze = true, gaze = new Vector3(8.6f, -2.2f, 49.2f), radius = 0.4f },
            Sw("C dive", 8.1f, -1.5f, 49.2f, 0, true), Sw("C deep", 8.7f, -2.6f, 46.8f),
            Sw("C look up", 8.7f, -2.7f, 46.5f, 3.2f, true, new Vector3(8.0f, 4.0f, 45.2f), 0.45f),
            Sw("Tunnel in", 8.7f, -1.95f, 42.3f, 0, true), Sw("Tunnel middle", 8.7f, -1.95f, 36.0f), Sw("Tunnel out", 8.7f, -1.95f, 29.1f, 0, true),
            Sw("B look up", 8.7f, -1.8f, 27.3f, 2.6f, false, new Vector3(10.0f, 9.0f, 23.5f), 0.45f),
            Sw("B surfacing", 8.4f, 0.05f, 23.7f, 0, true, null, 0.5f), Sw("B swim", 7.0f, 0.0f, 15.0f, 0, false, null, 0.6f),
            Sw("B stair approach", 6.3f, 0.0f, 9.6f, 0, false, null, 0.6f),
            W("B stair foot", 6.3f, 8.1f, 0, false, null, 0.35f), W("B stair exit", 6.3f, 5.1f, 0, true),
            W("Return B", 7.05f, 1.2f), W("Return bath", 7.05f, -1.8f), W("Return bend", 6.9f, -6.3f, 0, true), W("Return corridor", 3.9f, -7.05f), W("Return A entrance", -7.8f, -7.05f, 0.4f, true),
        };
    }
}
