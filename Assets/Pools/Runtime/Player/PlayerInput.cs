using UnityEngine;
using UnityEngine.InputSystem;

namespace Pools
{
    /// <summary>What a player wants this frame. The motor does not know whether a person or a recorded route asks.</summary>
    public struct PlayerIntent
    {
        public Vector2 Move;        // x right, y forward, length <= 1
        public Vector2 Look;        // degrees this frame: x yaw right, y pitch up
        public float Vertical;      // swimming: +1 rise, -1 dive
        public bool Brisk;
    }

    public interface IPlayerInput { PlayerIntent Read(PlayerMotor motor, float dt); }

    /// <summary>Keyboard + mouse and gamepad.</summary>
    public sealed class DeviceInput : IPlayerInput
    {
        public bool Blocked;

        public PlayerIntent Read(PlayerMotor motor, float dt)
        {
            var i = new PlayerIntent(); if (Blocked) return i;
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
            if (k != null)
            {
                i.Move.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                i.Move.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                i.Vertical = (k.spaceKey.isPressed ? 1 : 0) - (k.leftCtrlKey.isPressed || k.cKey.isPressed ? 1 : 0);
                i.Brisk = k.leftShiftKey.isPressed;
            }
            if (m != null && Cursor.lockState == CursorLockMode.Locked) i.Look = m.delta.ReadValue() * (0.08f * GameSettings.Sensitivity);
            if (g != null)
            {
                i.Move += g.leftStick.ReadValue(); var r = g.rightStick.ReadValue(); i.Look += r * (r.magnitude * 150f * GameSettings.Sensitivity * dt);
                i.Vertical += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue(); i.Brisk |= g.leftStickButton.isPressed;
            }
            i.Move = Vector2.ClampMagnitude(i.Move, 1f); i.Vertical = Mathf.Clamp(i.Vertical, -1f, 1f); return i;
        }
    }
}
