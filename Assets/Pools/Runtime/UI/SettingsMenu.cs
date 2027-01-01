using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Pools
{
    /// <summary>Esc opens a small panel: sensitivity, field of view, volume, continue, quit. Nothing is drawn while playing.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsMenu : MonoBehaviour
    {
        public Camera view; public PlayerMotor player;
        VisualElement m_Panel; public bool Open { get; private set; }
        /// <summary>False in automated runs: the cursor is never captured.</summary>
        public bool CaptureCursor { get; set; } = true;

        void Start() { Build(); Show(Open); }

        void Update()
        {
            var k = Keyboard.current; if (k != null && k.escapeKey.wasPressedThisFrame) Show(!Open);
            view.fieldOfView = GameSettings.Fov;
            if (!Open && CaptureCursor && UnityEngine.Cursor.lockState != CursorLockMode.Locked && Application.isFocused && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Lock(true);
        }

        void OnApplicationFocus(bool focus) { if (focus && !Open) Lock(true); }
        void Lock(bool on) { if (!CaptureCursor) on = false; UnityEngine.Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; UnityEngine.Cursor.visible = !on; }

        public void Show(bool open)
        {
            Open = open; if (m_Panel != null) m_Panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;   // the session may ask before the panel exists
            if (player != null && player.Input is DeviceInput d) d.Blocked = open; Lock(!open); if (!open) PlayerPrefs.Save();
        }

        void Build()
        {
            var root = GetComponent<UIDocument>().rootVisualElement; root.pickingMode = PickingMode.Ignore;
            m_Panel = new VisualElement(); var s = m_Panel.style; s.position = Position.Absolute; s.left = 64; s.bottom = 64; s.width = 400; s.paddingLeft = s.paddingRight = 28; s.paddingTop = s.paddingBottom = 24; s.backgroundColor = new Color(0.03f, 0.06f, 0.065f, 0.88f); s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4; root.Add(m_Panel);
            Row("마우스 감도", 0.1f, 4f, GameSettings.Sensitivity, "0.00", v => GameSettings.Sensitivity = v); Row("시야각 (세로 °)", 50, 95, GameSettings.Fov, "0", v => GameSettings.Fov = v); Row("음량", 0, 1, GameSettings.Volume, "0.00", v => GameSettings.Volume = v);
            var help = new Label("이동 WASD · 빠르게 Shift · 물속 Space 상승 / Ctrl 하강"); help.style.color = new Color(0.66f, 0.76f, 0.75f); help.style.fontSize = 13; help.style.marginTop = 14; help.style.marginBottom = 14; help.style.whiteSpace = WhiteSpace.Normal; m_Panel.Add(help);
            var bar = new VisualElement(); bar.style.flexDirection = FlexDirection.Row; m_Panel.Add(bar); bar.Add(Button("계속", () => Show(false))); bar.Add(Button("끝내기", Application.Quit));
        }

        static Button Button(string text, System.Action action) { var b = new Button(action) { text = text }; b.style.flexGrow = 1; b.style.height = 36; b.style.fontSize = 15; b.style.marginLeft = 0; b.style.marginRight = 8; b.style.color = new Color(0.93f, 0.97f, 0.96f); b.style.backgroundColor = new Color(0.10f, 0.24f, 0.25f); return b; }

        void Row(string label, float lo, float hi, float value, string format, System.Action<float> set)
        {
            var head = new VisualElement(); head.style.flexDirection = FlexDirection.Row; head.style.justifyContent = Justify.SpaceBetween; head.style.marginTop = 6; var a = new Label(label); var b = new Label(value.ToString(format)); foreach (var l in new[] { a, b }) { l.style.color = new Color(0.90f, 0.95f, 0.94f); l.style.fontSize = 15; head.Add(l); }
            var slider = new Slider(lo, hi) { value = value }; slider.RegisterValueChangedCallback(e => { set(e.newValue); b.text = e.newValue.ToString(format); }); m_Panel.Add(head); m_Panel.Add(slider);
        }
    }
}
