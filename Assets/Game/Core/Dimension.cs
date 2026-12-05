using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 2D⇄3D の切り替え（HTML 版の src/dimension.js と、physics.js の projectToPlane を移した）。
    // 決まり：
    //   ・いつでも 1 ボタンで切り替わる。時間の制限やゲージは無い
    //   ・切り替えの演出（24 コマ）の間は、プレイヤーも仕掛けも全部止まる（演出の長さが操作の重さにならない）
    //   ・3D → 2D は「安全に降りられる場所」を先に決めてから入る。無ければ不発（何も起きない・罰も無い）
    //   ・壁の中に戻されて死ぬ、ということが仕組みの上で起きない
    public class Dimension
    {
        public bool Is3D { get; private set; }
        public int cooldown;           // 連打で 2 回動くのだけを防ぐ（時間の制限ではない）
        public string feedback;        // 不発の理由（画面に出す）
        public float feedbackTime;
        public int switches;           // 切り替えた回数

        class Trans
        {
            public bool to3D;
            public int frame, total;
            public Vector3 start, end;
            public Vector3? mid;       // 寄せる途中で通る所（壁の角を避ける）
            public bool footed;        // めくったとき足が地面にあったか
        }
        Trans trans;

        public bool Transitioning => trans != null;

        static float EaseInOutCubic(float t) =>
            t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

        // 切り替えの進み具合。0 = 2D、1 = 3D（カメラと絵が使う）
        public float T
        {
            get
            {
                if (trans == null) return Is3D ? 1f : 0f;
                float e = EaseInOutCubic(Mathf.Min(1f, trans.frame / (float)trans.total));
                return trans.to3D ? e : 1f - e;
            }
        }

        void Notify(string kind) { feedback = kind; feedbackTime = 0.9f; }

        // その位置の紙が四隅を画鋲で留められているか（留められていればめくれない）
        public static LvRect PinnedSheetAt(LevelData level, Box box)
        {
            if (level.pinnedSheets == null) return null;
            float cx = box.CenterX, cy = box.CenterY;
            foreach (var s in level.pinnedSheets)
                if (cx >= s.x && cx <= s.x + s.w && cy >= s.y && cy <= s.y + s.h) return s;
            return null;
        }

        // 切り替えのボタンが押されたとき。うまくいけば "ok"、だめなら理由を返す。
        // all3D：3D でぶつかる物と刺さる物の全部（地形・トゲ・画鋲・仕掛け）。land2D：紙の上の地形とトゲ（戻る場所を決める用）
        public string Request(PlayerMotor p, LevelData level, List<Box> all3D, List<Box> land2D, List<Box> hard3D)
        {
            if (trans != null) return "busy";
            if (cooldown > 0) return "cooldown";

            if (!Is3D)
            {
                // 画鋲で四隅を留められた紙はめくれない（理由が見た目で分かる制限）
                if (PinnedSheetAt(level, p.box) != null) { Notify("pinned"); return "pinned"; }
                // 3D に出る位置が、部屋の物に埋まっていないか
                if (Collide.FirstHit(p.box, all3D, false) != null) { Notify("blocked"); return "blocked"; }
                Begin(true, p, null, null);
                return "ok";
            }

            if (!ProjectToPlane(p.box, level.planeZ, land2D, 2f, out var target)) { Notify("blocked"); return "blocked"; }
            if (!ClearRoute(p.box, target, hard3D, out var mid)) { Notify("blocked"); return "blocked"; }
            Begin(false, p, target, mid);
            return "ok";
        }

        void Begin(bool to3D, PlayerMotor p, Vector3? target, Vector3? mid)
        {
            var start = new Vector3(p.box.x, p.box.y, p.box.z);
            trans = new Trans
            {
                to3D = to3D,
                frame = 0,
                total = Mathf.Max(1, Tune.switchFrames),
                start = start,
                end = target ?? start,
                mid = mid,
                // 戻った直後の猶予は、めくったときに足が地面にあったときだけ渡す。
                // 空中でめくるたびに渡すと、めくる→跳ぶを繰り返して何度でも空中で跳べてしまう
                footed = p.grounded || p.coyote > 0,
            };
            switches++;
        }

        // 1 コマ進める。切り替えの演出中は true を返し、呼ぶ側はほかの物を止める。
        public bool Step(PlayerMotor p, LevelData level, List<Box> land2D, List<Box> hard3D)
        {
            if (feedback != null)
            {
                feedbackTime -= Tune.DT;
                if (feedbackTime <= 0f) feedback = null;
            }

            if (trans != null)
            {
                var tr = trans;
                p.SyncPrev();
                tr.frame++;
                float e = EaseInOutCubic(Mathf.Min(1f, tr.frame / (float)tr.total));
                Vector3 a, b; float k;
                if (tr.mid == null) { a = tr.start; b = tr.end; k = e; }
                else if (e < 0.5f) { a = tr.start; b = tr.mid.Value; k = e * 2f; }
                else { a = tr.mid.Value; b = tr.end; k = e * 2f - 1f; }
                var pos = Vector3.Lerp(a, b, k);
                p.box.x = pos.x; p.box.y = pos.y; p.box.z = pos.z;

                if (tr.frame >= tr.total)
                {
                    Is3D = tr.to3D;
                    cooldown = Tune.switchCooldown;
                    p.invuln = Tune.invulnFrames;
                    p.coyote = tr.footed ? Tune.switchCoyote : 0;   // 戻った位置で足場がずれた瞬間の救済
                    trans = null;
                }
                return true;
            }

            if (cooldown > 0) cooldown--;

            // 3D のまま画鋲どめの紙の上へ来たら、紙へ引き戻される（留められた紙は浮いていられない）。
            // 降りられる床が無いときは引き戻さない（落として殺さないため）
            if (Is3D && PinnedSheetAt(level, p.box) != null)
            {
                if (ProjectToPlane(p.box, level.planeZ, land2D, 3f, out var target) &&
                    ClearRoute(p.box, target, hard3D, out var mid))
                {
                    Begin(false, p, target, mid);
                    Notify("snapback");
                    return true;
                }
            }
            return false;
        }

        public void Reset()
        {
            Is3D = false; cooldown = 0; trans = null; feedback = null;
        }

        // ------------------------------------------------------------------
        // 3D → 2D で戻る場所を決める（企画書の優先順のまま）
        //   1. (x, y) を保ったまま紙へ貼り付く
        //   2. 危ない場所なら、まわりを円く探して安全な所へ押し出す
        //   3. 安全な所が無ければ不発
        // 「安全」＝ (a) 地形に埋まらない (b) トゲに重ならない (c) 真下に床があり、そこへ落ちる途中でトゲに当たらない。
        // (c) が無いと、トゲの真上や穴の上へ戻して殺してしまう。
        public static bool ProjectToPlane(Box box, float planeZ, List<Box> land, float maxRadius, out Vector3 result)
        {
            var probe = box.Clone();
            probe.z = planeZ - box.d / 2f;
            var slabSolids = new List<Box>();
            var slabHazards = new List<Box>();
            foreach (var s in land)
            {
                if (!Collide.InSlab(s, planeZ)) continue;
                if (s.kind == "solid") slabSolids.Add(s); else slabHazards.Add(s);
            }
            var slabAll = new List<Box>(slabSolids);
            slabAll.AddRange(slabHazards);

            bool IsSafe()
            {
                if (Collide.FirstHit(probe, slabAll, true) != null) return false;
                return FootingBelow(probe, slabSolids, slabHazards, 24f);
            }

            if (IsSafe()) { result = new Vector3(probe.x, probe.y, probe.z); return true; }

            int stepPx = 2;
            int maxSteps = Mathf.CeilToInt((maxRadius / Tune.PX) / stepPx);
            for (int r = 1; r <= maxSteps; r++)
            {
                float radius = r * stepPx * Tune.PX;
                int samples = Mathf.Max(8, r * 8);
                for (int i = 0; i < samples; i++)
                {
                    float ang = (i / (float)samples) * Mathf.PI * 2f;
                    probe.x = box.x + Mathf.Cos(ang) * radius;
                    probe.y = box.y + Mathf.Sin(ang) * radius;
                    if (IsSafe()) { result = new Vector3(probe.x, probe.y, probe.z); return true; }
                }
            }
            result = Vector3.zero;
            return false;
        }

        // 真下に床があり、そこへ落ちる途中でトゲに当たらないか
        static bool FootingBelow(Box probe, List<Box> solids, List<Box> hazards, float maxDrop)
        {
            float x0 = probe.x, x1 = probe.x + probe.w, feet = probe.y;
            float top = float.NegativeInfinity;
            foreach (var s in solids)
            {
                if (s.x + s.w <= x0 || s.x >= x1) continue;
                float t = s.y + s.h;
                if (t > feet + 1e-4f) continue;     // 足もとより上の床は落ちる先ではない
                if (t < feet - maxDrop) continue;   // 遠すぎる
                if (t > top) top = t;
            }
            if (float.IsNegativeInfinity(top)) return false;   // 落ちる先が無い＝奈落
            foreach (var h in hazards)
            {
                if (h.x + h.w <= x0 || h.x >= x1) continue;
                if (h.y < feet + 1e-4f && h.y + h.h > top + 1e-4f) return false;
            }
            return true;
        }

        // 3D → 2D で紙へ寄せる道すじ。まっすぐ寄せると壁の角を突き抜けることがあるので、
        // まっすぐ → 横と高さが先 → 奥行きが先、の順に、途中で固い物に当たらない道を選ぶ。どれもだめなら false
        static bool ClearRoute(Box s, Vector3 target, List<Box> hard, out Vector3? mid)
        {
            mid = null;
            float w = s.w, h = s.h, d = s.d;
            bool Free(Vector3 a, Vector3 b)
            {
                for (int i = 1; i <= 12; i++)
                {
                    float u = i / 12f;
                    var bx = new Box(a.x + (b.x - a.x) * u + 0.03f, a.y + (b.y - a.y) * u + 0.03f, a.z + (b.z - a.z) * u + 0.03f,
                                     w - 0.06f, h - 0.06f, d - 0.06f);
                    if (Collide.FirstHit(bx, hard, false) != null) return false;
                }
                return true;
            }
            var a0 = new Vector3(s.x, s.y, s.z);
            if (Free(a0, target)) return true;
            var cands = new[] { new Vector3(target.x, target.y, a0.z), new Vector3(a0.x, a0.y, target.z) };
            foreach (var m in cands)
            {
                var mb = new Box(m.x + 0.03f, m.y + 0.03f, m.z + 0.03f, w - 0.06f, h - 0.06f, d - 0.06f);
                if (Collide.FirstHit(mb, hard, false) == null && Free(a0, m) && Free(m, target)) { mid = m; return true; }
            }
            return false;
        }
    }
}
