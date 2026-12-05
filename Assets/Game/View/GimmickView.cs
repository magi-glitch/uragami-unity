using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 仕掛けを画面に出す。毎コマ、仕掛けの今の状態に合わせて形と色を直す
    public class GimmickView
    {
        readonly Transform root;
        readonly List<System.Action<float>> updaters = new List<System.Action<float>>();

        static readonly Color Room = new Color(0.55f, 0.55f, 0.57f);    // 部屋の物（棚など）
        static readonly Color PaperPart = new Color(0.82f, 0.80f, 0.74f); // 紙でできた物（破れる紙・バネ）

        public GimmickView(GimmickSet set, float planeZ)
        {
            root = new GameObject("仕掛け").transform;
            foreach (var g in set.all)
            {
                switch (g)
                {
                    case Crumble c: AddCrumble(c); break;
                    case Spring s: AddSpring(s); break;
                    case TimedPin p: AddTimedPin(p); break;
                    case Lift l: AddLift(l); break;
                    case TimedSpike k: AddTimedSpike(k); break;
                    case Hidden h: AddHidden(h); break;
                    case Ball b: AddBall(b); break;
                }
            }
        }

        // t：0 = 2D、1 = 3D
        public void Sync(float t) { foreach (var u in updaters) u(t); }

        public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }

        GameObject Make(Box b, Color c, string name, PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject go;
            if (type == PrimitiveType.Cube) go = Paint.MakeBox(b, c, root, name);
            else
            {
                go = GameObject.CreatePrimitive(type);
                go.name = name;
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root, false);
                Paint.Place(go.transform, b);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = Paint.Get(c);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        static void SetRoomAlpha(MeshRenderer r, Color c, float t)
        {
            float a = Mathf.Round(Mathf.Lerp(0.4f, 1f, t) * 10f) / 10f;
            c.a = a;
            r.sharedMaterial = Paint.Get(c, transparent: a < 0.99f);
        }

        void AddCrumble(Crumble c)
        {
            var box = c.SolidBox(false);
            var go = Make(box, PaperPart, "破れる紙");
            var r = go.GetComponent<MeshRenderer>();
            updaters.Add(t =>
            {
                go.SetActive(c.state != "gone");
                r.sharedMaterial = Paint.Get(Color.Lerp(PaperPart, Paint.Ink, Mathf.Round(c.Crack * 4f) / 4f * 0.6f));
            });
        }

        void AddSpring(Spring s)
        {
            float w = s.s.w > 0f ? s.s.w : 1.4f, h = s.s.h > 0f ? s.s.h : 0.5f;
            float z = s.s.z != 0f ? s.s.z - 0.6f : -0.5f;
            var go = Make(new Box(s.s.x, s.s.y, z, w, h, 1.2f), PaperPart, "紙のバネ");
            updaters.Add(t =>
            {
                float k = 1f - 0.5f * s.squash;
                Paint.Place(go.transform, new Box(s.s.x, s.s.y, z, w, h * k, 1.2f));
            });
        }

        void AddTimedPin(TimedPin p)
        {
            var head = Make(new Box(p.s.x, p.s.y, -0.5f, 0.45f, 0.45f, 0.2f), Paint.Pin, "出入りする画鋲の頭");
            var shaft = Make(new Box(p.s.x + 0.15f, p.s.y + 0.15f, -0.5f, 0.15f, 0.15f, 1f), Paint.Pin, "出入りする画鋲の針");
            updaters.Add(t =>
            {
                float o = p.Out;
                shaft.SetActive(o > 0.02f);
                if (o > 0.02f) Paint.Place(shaft.transform, new Box(p.s.x + 0.15f, p.s.y + 0.15f, -0.5f, 0.15f, 0.15f, 5.5f * o));
            });
            _ = head;
        }

        void AddLift(Lift l)
        {
            var go = Make(l.Box3D, Room, "動く棚");
            var r = go.GetComponent<MeshRenderer>();
            updaters.Add(t =>
            {
                Paint.Place(go.transform, l.Box3D);
                SetRoomAlpha(r, Room, t);
            });
        }

        void AddTimedSpike(TimedSpike k)
        {
            var go = Make(new Box(k.s.x, k.s.y, -0.5f, k.W, 0.1f, 1.2f), Paint.Ink, "出入りするトゲ");
            updaters.Add(t =>
            {
                float o = k.Out;
                go.SetActive(o > 0.02f);
                if (o > 0.02f) Paint.Place(go.transform, new Box(k.s.x, k.s.y, -0.5f, k.W, k.h * o, 1.2f));
            });
        }

        void AddHidden(Hidden h)
        {
            var box = new Box(h.s.x, h.s.y, h.s.d > 0f ? h.s.z : -0.5f, h.s.w > 0f ? h.s.w : 1f, h.s.h > 0f ? h.s.h : 1f, h.s.d > 0f ? h.s.d : 1f);
            var go = Make(box, Paint.Ground, "隠しブロック");
            updaters.Add(t =>
            {
                go.SetActive(h.shown);
                float k = 1f + 0.25f * h.pop;
                go.transform.localScale = new Vector3(box.w * k, box.h * k, box.d);
            });
        }

        void AddBall(Ball b)
        {
            if (b.lead == 0)
            {
                var cannon = Make(b.SolidBox(true), Paint.Ink, "砲台");
                var cr = cannon.GetComponent<MeshRenderer>();
                updaters.Add(t => SetRoomAlpha(cr, Paint.Ink, t));
            }
            float d = b.r * 2f;
            var ball = Make(new Box((float)b.x - b.r, b.s.y - b.r, b.s.z - b.r, d, d, d), Paint.Ink, "鉄球", PrimitiveType.Sphere);
            var br = ball.GetComponent<MeshRenderer>();
            // 紙に落ちた影（2D でやられるのはこちら）
            var shadow = Make(new Box((float)b.x - b.r, b.s.y - b.r, -0.5f, d, d, 0.05f), Paint.Ink, "鉄球の影", PrimitiveType.Sphere);
            var sr = shadow.GetComponent<MeshRenderer>();
            var shadowColor = new Color(0.12f, 0.12f, 0.14f);
            updaters.Add(t =>
            {
                ball.SetActive(b.Active);
                shadow.SetActive(b.Active);
                if (!b.Active) return;
                Paint.Place(ball.transform, new Box((float)b.x - b.r, b.s.y - b.r, b.s.z - b.r, d, d, d));
                ball.transform.localRotation = Quaternion.Euler(0f, 0f, b.spin * Mathf.Rad2Deg);
                Paint.Place(shadow.transform, new Box((float)b.x - b.r, b.s.y - b.r, -0.5f, d, d, 0.05f));
                SetRoomAlpha(br, Paint.Ink, t);
                // 影は 2D では濃く（当たる）、3D では薄く（ただの影）
                var c = shadowColor; c.a = Mathf.Round(Mathf.Lerp(1f, 0.3f, t) * 10f) / 10f;
                sr.sharedMaterial = Paint.Get(c, transparent: c.a < 0.99f);
            });
        }
    }
}
