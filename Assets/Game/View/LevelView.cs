using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 面の地形・紙・旗・書き込みを画面に出す。
    // 2D では紙の厚みにかからない物（部屋の側にだけある物）を薄く描く（企画書の「濃い線＝当たる、薄い線＝当たらない」）。
    // 3D へ切り替えると、部屋の物は濃くなる。
    public class LevelView
    {
        public readonly Transform root;

        class Fader { public MeshRenderer r; public Color c; }
        readonly List<Fader> roomThings = new List<Fader>();
        readonly List<MeshRenderer> flags = new List<MeshRenderer>();
        int lastBucket = -1;

        public LevelView(LevelData data, float fallY)
        {
            root = new GameObject("面").transform;

            float minX = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            int i = 0;
            foreach (var s in data.solids)
            {
                minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x + s.w); maxY = Mathf.Max(maxY, s.y + s.h);
                Color c = s.kind == "spike" ? Paint.Ink : s.kind == "pin" ? Paint.Pin : Paint.Ground;
                var go = Paint.MakeBox(s, c, root, s.kind + "_" + (i++));
                if (!Collide.InSlab(s, data.planeZ)) AddRoomThing(go, c);
            }
            if (data.goal != null) maxX = Mathf.Max(maxX, data.goal.x + data.goal.w);

            // 紙：面の後ろに貼った白い紙（奥行き -0.5 の面）。破れ目の所だけ紙が無い
            float x0 = minX - 12f, x1 = maxX + 24f, y0 = fallY, y1 = maxY + 14f;
            var cuts = new List<Vector2>();
            if (data.tears != null) foreach (var t in data.tears) cuts.Add(new Vector2(t.x0, t.x1));
            cuts.Sort((a, b) => a.x.CompareTo(b.x));
            float cx = x0;
            foreach (var cut in cuts)
            {
                if (cut.x > cx) Paint.MakeBox(new Box(cx, y0, -0.56f, cut.x - cx, y1 - y0, 0.04f), Color.white, root, "紙");
                cx = Mathf.Max(cx, cut.y);
            }
            if (x1 > cx) Paint.MakeBox(new Box(cx, y0, -0.56f, x1 - cx, y1 - y0, 0.04f), Color.white, root, "紙");

            // ゴール：黒い棒と赤い旗
            if (data.goal != null)
            {
                var g = data.goal;
                float px = g.x + g.w / 2f;
                Paint.MakeBox(new Box(px - 0.08f, g.y, -0.1f, 0.16f, g.h, 0.2f), Paint.Ink, root, "ゴールの棒");
                Paint.MakeBox(new Box(px + 0.08f, g.y + g.h - 1.2f, -0.05f, 1.2f, 0.8f, 0.1f), Paint.Pin, root, "ゴールの旗");
            }

            // チェックポイントの旗：取ると赤くなる
            if (data.checkpoints != null)
                foreach (var c in data.checkpoints)
                {
                    Paint.MakeBox(new Box(c.x - 0.05f, c.y, -0.08f, 0.1f, 2.6f, 0.1f), Paint.Ink, root, "旗の棒");
                    var f = Paint.MakeBox(new Box(c.x + 0.05f, c.y + 1.8f, -0.04f, 0.8f, 0.6f, 0.06f), Paint.Ground, root, "旗");
                    flags.Add(f.GetComponent<MeshRenderer>());
                }

            // 紙への書き込み（面の名前など）
            if (data.notes != null)
                foreach (var n in data.notes)
                {
                    if (string.IsNullOrEmpty(n.text)) continue;
                    var go = new GameObject("書き込み");
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = Paint.ToWorld(n.x, n.y, -0.5f + 0.01f);
                    var tm = go.AddComponent<TextMesh>();
                    tm.text = n.text;
                    tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    tm.fontSize = 64;
                    tm.characterSize = (n.size > 0f ? n.size : 0.7f) * 0.16f;
                    tm.anchor = TextAnchor.UpperLeft;
                    tm.color = Paint.Ink;
                    go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
                }
        }

        void AddRoomThing(GameObject go, Color c)
        {
            roomThings.Add(new Fader { r = go.GetComponent<MeshRenderer>(), c = c });
        }

        // t：0 = 2D、1 = 3D。部屋の物の濃さを変える（材質を作りすぎないよう 10 段に丸める）
        public void SetDimension(float t)
        {
            int bucket = Mathf.RoundToInt(Mathf.Lerp(4f, 10f, t));
            if (bucket == lastBucket) return;
            lastBucket = bucket;
            float a = bucket / 10f;
            foreach (var f in roomThings)
            {
                var c = f.c; c.a = a;
                f.r.sharedMaterial = Paint.Get(c, transparent: a < 0.99f);
            }
        }

        public void SetCheckpoint(int taken)
        {
            for (int i = 0; i < flags.Count; i++)
                flags[i].sharedMaterial = Paint.Get(i <= taken ? Paint.Pin : Paint.Ground);
        }

        public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }
    }
}
