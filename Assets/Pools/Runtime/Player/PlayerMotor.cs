using System;
using UnityEngine;

namespace Pools
{
    public enum FootSurface { DryTile, WetTile, Water }
    public readonly struct Footstep
    {
        public readonly FootSurface Surface; public readonly Vector3 Position; public readonly float Depth, Speed;
        public Footstep(FootSurface s, Vector3 p, float depth, float speed) { Surface = s; Position = p; Depth = depth; Speed = speed; }
    }

    /// <summary>
    /// First person body: walking, wading and swimming on one CharacterController. All water decisions use the same
    /// <see cref="WaterBody"/> data as the renderer. The eye is never teleported: changing posture keeps its height.
    /// </summary>
    [RequireComponent(typeof(CharacterController)), DisallowMultipleComponent]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("Body (m)")] public float standHeight = 1.75f, standEye = 1.62f, swimHeight = 0.90f, swimEye = 0.77f;
        [Header("Speed (m/s)")] public float walkSpeed = 1.75f, briskSpeed = 2.9f, swimSpeed = 1.35f;
        [Header("Water")] public float swimDepth = 1.32f, standDepth = 1.16f, floatEye = 0.14f;
        public Transform eye;

        public event Action<Footstep> Stepped;
        public event Action<bool> EyeSubmergedChanged;

        public IPlayerInput Input { get; set; }
        public bool Swimming { get; private set; }
        public bool EyeSubmerged { get; private set; }
        public bool Grounded { get; private set; }
        public WaterBody Water { get; private set; }
        public float WaterDepth { get; private set; }
        public Vector3 Velocity => m_Velocity;
        public Vector3 EyePosition => eye.position;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public int StateChanges { get; private set; }
        public int SubmergeChanges { get; private set; }

        CharacterController m_Body; Vector3 m_Velocity; float m_EyeHeight, m_EyeY, m_Stride, m_StrokeTime, m_LastEnter = -9, m_LastExit = -9; bool m_Wet, m_Left; WaterBody m_WetBody;

        void Awake()
        {
            m_Body = GetComponent<CharacterController>(); SetPosture(false); m_EyeHeight = standEye; Yaw = transform.eulerAngles.y; m_EyeY = transform.position.y + standEye; PlaceEye();
            Input ??= new DeviceInput();
        }

        void SetPosture(bool swim)
        {
            m_Body.height = swim ? swimHeight : standHeight; m_Body.center = new Vector3(0, m_Body.height / 2, 0); m_Body.radius = 0.28f; m_Body.stepOffset = swim ? 0.05f : 0.22f; m_Body.slopeLimit = 50f; m_Body.skinWidth = 0.025f; m_Body.minMoveDistance = 0f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f); if (dt <= 0) return;
            var intent = Input.Read(this, dt);
            Yaw = Mathf.Repeat(Yaw + intent.Look.x, 360f); Pitch = Mathf.Clamp(Pitch + intent.Look.y, -87f, 87f);
            transform.rotation = Quaternion.Euler(0, Yaw, 0);

            SampleWater();
            if (Swimming) TryStand(); else if (Water != null && WaterDepth > swimDepth) StartSwimming();
            if (Swimming) Swim(intent, dt); else Walk(intent, dt);
            SampleWater(); Contact();
            UpdateEye(dt);
        }

        void SampleWater()
        {
            Vector3 p = transform.position; Water = WaterBody.Find(p + Vector3.up * 0.05f, 2.5f);
            WaterDepth = Water == null ? 0f : Water.level - p.y;
            if (Water == null && Swimming) { Water = WaterBody.Find(EyePosition, 0.6f); WaterDepth = Water == null ? 0f : Water.level - p.y; }
        }

        // ------------------------------------------------------------------ on foot
        void Walk(in PlayerIntent i, float dt)
        {
            float wade = Mathf.Clamp01(WaterDepth / 1.2f), speed = (i.Brisk ? briskSpeed : walkSpeed) * Mathf.Lerp(1f, 0.52f, Mathf.Sqrt(wade));
            Vector3 wish = transform.rotation * new Vector3(i.Move.x, 0, i.Move.y) * speed; float grip = (Grounded ? Mathf.Lerp(11f, 3.5f, wade) : 1.2f);
            Vector3 flat = Vector3.Lerp(new Vector3(m_Velocity.x, 0, m_Velocity.z), wish, 1 - Mathf.Exp(-grip * dt));
            float vy = Grounded && m_Velocity.y <= 0 ? -2.0f : m_Velocity.y - 9.81f * (1 - 0.85f * wade) * dt;
            Vector3 before = transform.position; m_Velocity = new Vector3(flat.x, vy, flat.z);
            var hit = m_Body.Move(m_Velocity * dt); Grounded = (hit & CollisionFlags.Below) != 0 || m_Body.isGrounded;
            Vector3 moved = transform.position - before; moved.y = 0; float actual = moved.magnitude / dt;
            if (moved.sqrMagnitude < flat.sqrMagnitude * dt * dt * 0.95f) { m_Velocity.x = moved.x / dt; m_Velocity.z = moved.z / dt; }   // walls take the speed away
            if (!Grounded) return;
            m_Stride += moved.magnitude; float stride = Mathf.Lerp(0.74f, 0.52f, wade) * (i.Brisk ? 1.18f : 1f);
            if (m_Stride > stride) { m_Stride = 0; Step(actual); }
            else if (actual < 0.05f) m_Stride = Mathf.Min(m_Stride, stride * 0.6f);
        }

        void Step(float speed)
        {
            m_Left = !m_Left; Vector3 p = transform.position + transform.right * (m_Left ? -0.11f : 0.11f) + transform.forward * 0.12f; SampleWater(); var sys = WaterSystem.Instance;
            if (Water != null && WaterDepth > 0.02f)
            {
                float s = Mathf.Clamp01(0.10f + 0.16f * speed * Mathf.Clamp01(WaterDepth / 0.5f + 0.25f));
                sys?.Disturb(WaterDepth < 0.35f ? WaterEventKind.Step : WaterEventKind.Wade, new Vector3(p.x, Water.level, p.z), s, Water); Stepped?.Invoke(new Footstep(FootSurface.Water, p, WaterDepth, speed));
            }
            else
            {
                bool wet = sys != null && sys.InPuddle(p); if (wet) sys.Disturb(WaterEventKind.Step, p, 0.06f, null);
                Stepped?.Invoke(new Footstep(wet ? FootSurface.WetTile : FootSurface.DryTile, p, 0, speed));
            }
        }

        // ------------------------------------------------------------------ swimming
        void StartSwimming()
        {
            float eyeY = m_EyeY; Swimming = true; StateChanges++; Grounded = false; SetPosture(true); m_EyeHeight = swimEye;
            m_Body.enabled = false; transform.position = new Vector3(transform.position.x, eyeY - swimEye, transform.position.z); m_Body.enabled = true;
            m_Velocity.y = m_Velocity.y < -2.5f ? m_Velocity.y * 0.45f : Mathf.Max(m_Velocity.y, -0.35f);
        }

        void TryStand()
        {
            Vector3 e = transform.position + Vector3.up * swimEye; float level = Water != null ? Water.level : float.NegativeInfinity;
            if (Water != null && e.y < level - 0.35f) return;
            if (!Physics.SphereCast(new Ray(e, Vector3.down), 0.16f, out var h, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || h.normal.y < 0.6f) { if (Water == null) Stand(transform.position.y); return; }
            if (Water != null && level - h.point.y > standDepth) return;
            Vector3 foot = new Vector3(e.x, h.point.y, e.z);
            m_Body.enabled = false; bool blocked = Physics.CheckCapsule(foot + Vector3.up * 0.55f, foot + Vector3.up * (standHeight - 0.28f), 0.24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); m_Body.enabled = true;
            if (!blocked) Stand(h.point.y + 0.03f);
        }

        void Stand(float groundY)
        {
            float eyeY = m_EyeY; Swimming = false; StateChanges++; m_Body.enabled = false; SetPosture(false); transform.position = new Vector3(transform.position.x, groundY, transform.position.z); m_Body.enabled = true;
            m_EyeHeight = Mathf.Clamp(eyeY - groundY, 0.5f, standEye); m_Velocity.y = 0; Grounded = true;
        }

        void Swim(in PlayerIntent i, float dt)
        {
            float time = WaterSystem.Instance != null ? WaterSystem.Instance.WaterTime : Time.time; Vector3 e = transform.position + Vector3.up * swimEye;
            Vector3 wish = Quaternion.Euler(-Pitch, Yaw, 0) * new Vector3(i.Move.x, 0, i.Move.y) + Vector3.up * i.Vertical; wish = Vector3.ClampMagnitude(wish, 1f) * (swimSpeed * (i.Brisk ? 1.3f : 1f));
            bool open = Water != null && Water.openSurface; float surface = open ? Water.SurfaceHeight(e.x, e.z, time) : float.PositiveInfinity;
            bool diving = (Pitch < -18f && i.Move.y > 0.1f) || i.Vertical < -0.1f;
            if (e.y > surface - 0.30f && !diving) wish.y = Mathf.Clamp((surface + floatEye - e.y) * 3.2f, -0.9f, 0.9f);              // float: the eye rides the real surface
            else if (wish.sqrMagnitude < 0.01f) wish.y = 0.04f;
            if (e.y > surface + floatEye + 0.05f) wish.y = Mathf.Min(wish.y, -0.3f);
            m_Velocity = Vector3.Lerp(m_Velocity, wish, 1 - Mathf.Exp(-2.8f * dt));
            Vector3 before = transform.position; m_Body.Move(m_Velocity * dt); Vector3 moved = (transform.position - before) / dt;
            if (moved.sqrMagnitude < m_Velocity.sqrMagnitude * 0.9f) m_Velocity = Vector3.Lerp(m_Velocity, moved, 0.5f);

            if (i.Move.sqrMagnitude > 0.05f || Mathf.Abs(i.Vertical) > 0.1f) m_StrokeTime += dt; else m_StrokeTime = Mathf.Min(m_StrokeTime, 0.7f);
            if (m_StrokeTime < 1.25f) return;
            m_StrokeTime = 0; Vector3 p = EyePosition + transform.forward * 0.45f;
            if (open && e.y > surface - 0.35f) WaterSystem.Instance?.Disturb(WaterEventKind.Wade, new Vector3(p.x, Water.level, p.z), 0.42f, Water);
            Stepped?.Invoke(new Footstep(FootSurface.Water, p, 9f, m_Velocity.magnitude));
        }

        // ------------------------------------------------------------------ contact and eye
        void Contact()
        {
            bool wet = Water != null && (m_Wet ? WaterDepth > 0.004f : WaterDepth > 0.02f);
            if (wet == m_Wet) return;
            var body = wet ? Water : m_WetBody; m_Wet = wet; m_WetBody = Water; var sys = WaterSystem.Instance; if (sys == null || body == null) return;
            Vector3 p = new Vector3(transform.position.x, body.level, transform.position.z);
            if (wet && Time.time - m_LastEnter > 0.5f) { m_LastEnter = Time.time; sys.Disturb(WaterEventKind.Enter, p, 0.16f + Mathf.Clamp01(-m_Velocity.y - 2.1f) * 0.7f, body); }
            else if (!wet && Time.time - m_LastExit > 0.5f) { m_LastExit = Time.time; sys.Disturb(WaterEventKind.Exit, p, 0.14f, body); }
        }

        void UpdateEye(float dt)
        {
            if (!Swimming) m_EyeHeight = Mathf.MoveTowards(Mathf.Lerp(m_EyeHeight, standEye, 1 - Mathf.Exp(-3.2f * dt)), standEye, 0.05f * dt);
            float target = transform.position.y + m_EyeHeight;
            m_EyeY = Swimming || !Grounded ? target : Mathf.Clamp(Mathf.Lerp(m_EyeY, target, 1 - Mathf.Exp(-13f * dt)), target - 0.28f, target + 0.28f);   // stairs feel like a ramp
            PlaceEye();

            float time = WaterSystem.Instance != null ? WaterSystem.Instance.WaterTime : Time.time; Vector3 e = EyePosition; var body = WaterBody.Find(e, 0.3f); bool under = false;
            if (body != null) { if (!body.openSurface) under = true; else { float s = body.SurfaceHeight(e.x, e.z, time); under = EyeSubmerged ? e.y < s + 0.055f : e.y < s - 0.035f; } }   // 9 cm of hysteresis, more than the eye lags behind a wave; the picture itself is split per pixel
            if (under == EyeSubmerged) return;
            EyeSubmerged = under; SubmergeChanges++; EyeSubmergedChanged?.Invoke(under);
            if (body != null && body.openSurface) WaterSystem.Instance?.Disturb(under ? WaterEventKind.Submerge : WaterEventKind.Surface, new Vector3(e.x, body.level, e.z), 0.5f, body);
        }

        void PlaceEye() { eye.SetPositionAndRotation(new Vector3(transform.position.x, m_EyeY, transform.position.z), Quaternion.Euler(-Pitch, Yaw, 0)); }

        /// <summary>Initial placement only (scene start, tests). Never used while a route is running.</summary>
        public void Place(Vector3 feet, float yaw, float pitch = 0)
        {
            m_Body.enabled = false; Swimming = false; SetPosture(false); transform.position = feet; m_Body.enabled = true; m_Velocity = Vector3.zero; Yaw = yaw; Pitch = pitch; m_EyeHeight = standEye; m_EyeY = feet.y + standEye; m_Wet = false; EyeSubmerged = false; PlaceEye();
        }
    }
}
