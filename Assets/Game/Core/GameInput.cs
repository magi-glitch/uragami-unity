using UnityEngine;
using UnityEngine.InputSystem;

namespace Uragami
{
    // キーボードとパッドを 1 つの入力にまとめる。
    // 画面の更新（Update）と、ゲームの 1 コマ（1/60 秒）はずれるので、
    // 「押した瞬間」は Poll で覚えておき、次の 1 コマの BeginStep で 1 回だけ使う。
    public class GameInput : IGameInput
    {
        bool jumpLatch, switchLatch, hammerLatch;

        // BeginStep のあと、その 1 コマの間だけ true
        public bool JumpPressed { get; private set; }
        public bool SwitchPressed { get; private set; }
        public bool HammerPressed { get; private set; }

        const float Dead = 0.25f;   // スティックの遊び

        // 画面の更新ごとに呼ぶ
        public void Poll()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            if ((k != null && k.spaceKey.wasPressedThisFrame) ||
                (g != null && g.buttonSouth.wasPressedThisFrame)) jumpLatch = true;
            if ((k != null && k.kKey.wasPressedThisFrame) ||
                (g != null && (g.rightShoulder.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame))) switchLatch = true;
            if ((k != null && k.jKey.wasPressedThisFrame) ||
                (g != null && g.buttonWest.wasPressedThisFrame)) hammerLatch = true;
        }

        // ゲームの 1 コマの始めに呼ぶ
        public void BeginStep()
        {
            JumpPressed = jumpLatch; jumpLatch = false;
            SwitchPressed = switchLatch; switchLatch = false;
            HammerPressed = hammerLatch; hammerLatch = false;
        }

        Vector2 Stick()
        {
            var g = Gamepad.current;
            if (g == null) return Vector2.zero;
            Vector2 v = g.leftStick.ReadValue();
            Vector2 p = g.dpad.ReadValue();
            if (p.sqrMagnitude > v.sqrMagnitude) v = p;
            return v.magnitude < Dead ? Vector2.zero : v;
        }

        // 左右：右が +1
        public float MoveX
        {
            get
            {
                var k = Keyboard.current;
                float x = 0f;
                if (k != null)
                {
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
                }
                if (x == 0f) x = Stick().x;
                return Mathf.Clamp(x, -1f, 1f);
            }
        }

        // 奥行き：HTML 版と同じく、手前（部屋の側）が +1、奥が -1。上キーは奥
        public float MoveZ
        {
            get
            {
                var k = Keyboard.current;
                float z = 0f;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) z -= 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) z += 1f;
                }
                if (z == 0f) z = -Stick().y;
                return Mathf.Clamp(z, -1f, 1f);
            }
        }

        public bool JumpHeld
        {
            get
            {
                var k = Keyboard.current; var g = Gamepad.current;
                return (k != null && k.spaceKey.isPressed) || (g != null && g.buttonSouth.isPressed);
            }
        }

        public bool DashHeld
        {
            get
            {
                var k = Keyboard.current; var g = Gamepad.current;
                return (k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed || k.lKey.isPressed)) ||
                       (g != null && (g.rightTrigger.ReadValue() > 0.5f || g.leftTrigger.ReadValue() > 0.5f));
            }
        }

        public bool DownHeld
        {
            get
            {
                var k = Keyboard.current;
                if (k != null && (k.sKey.isPressed || k.downArrowKey.isPressed)) return true;
                return Stick().y < -0.5f;
            }
        }
    }
}
