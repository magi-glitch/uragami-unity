using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // プレイヤーの絵。棒人間（Stickman）と、3D のときの足もとの影
    // （企画書「3D では接地影を常に出す」：どこに降りるかを読めるようにするため）
    public class PlayerView
    {
        readonly Stickman stick = new Stickman();
        readonly Transform shadow;
        bool visible = true;

        public PlayerView()
        {
            var c = new Color(0f, 0f, 0f, 0.3f);
            shadow = Paint.MakeBox(new Box(0, 0, 0, 1, 1, 1), c, null, "影", transparent: true).transform;
        }

        public void SetVisible(bool v)
        {
            visible = v;
            stick.SetVisible(v);
            if (!v) shadow.gameObject.SetActive(false);
        }

        // pos：補間したプレイヤーの角の位置。solids3D：影を落とす先を探す地形
        public void Sync(Vector3 pos, PlayerMotor p, float t, List<Box> solids3D, float dt)
        {
            if (visible) stick.Update(p, pos, t > 0.5f, dt);

            // 影：真下でいちばん高い床の上面に置く（3D のときだけ）
            bool show = t > 0.5f && visible;
            shadow.gameObject.SetActive(show);
            if (!show) return;
            var b = new Box(pos.x, pos.y, pos.z, Tune.PlayerW, Tune.PlayerH, Tune.PlayerW);
            float top = float.NegativeInfinity;
            foreach (var s in solids3D)
            {
                if (s.x >= b.x + b.w || s.x + s.w <= b.x || s.z >= b.z + b.d || s.z + s.d <= b.z) continue;
                float y = s.y + s.h;
                if (y <= b.y + 0.05f && y > top) top = y;
            }
            if (float.IsNegativeInfinity(top)) { shadow.gameObject.SetActive(false); return; }
            Paint.Place(shadow, new Box(b.x, top + 0.01f, b.z, b.w, 0.02f, b.d));
        }
    }
}
