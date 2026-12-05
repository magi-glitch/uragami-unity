using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 棒人間（HTML 版の src/pose.js と src/stickman.js を移した）。
    // モデルは作らず、キーフレーム（関節の角度）から毎コマ関節の位置を計算して線を引く。
    // ポーズは手描きの参照動画 2 本（走り・ダッシュ）から起こした物。
    // 走りの位相は「進んだ距離 ÷ 歩幅」で回すので、地面に着いている足が滑らない。
    // さらに地面に着いている脚だけは、足を地面に留めるよう 2 本の骨の IK で膝の位置を解く。
    public class Stickman
    {
        // ---- 寸法（全高 2.0 タイル） ----
        const float HipY = 0.78f, Torso = 0.60f, Thigh = 0.40f, Shin = 0.38f;
        const float UpperArm = 0.46f, ForeArm = 0.36f, HeadR = 0.28f;
        const float HipHalfW = 0.10f, ShoulderHalfW = 0.13f, LineW = 0.11f;

        // ---- キーフレーム。角度は度、0 = 真下、正 = 前へ回す ----
        // 脚は「足が着いた瞬間」を 0 とした 1 周期（2 歩）。反対の脚は +0.5 で読む。腕は脚と逆
        struct LegKey { public float t, thigh, knee; public LegKey(float t, float a, float b) { this.t = t; thigh = a; knee = b; } }
        struct ArmKey { public float t, upper, elbow; public ArmKey(float t, float a, float b) { this.t = t; upper = a; elbow = b; } }
        struct HipKey { public float t, dy; public HipKey(float t, float d) { this.t = t; dy = d; } }

        class MotionSet { public LegKey[] leg; public ArmKey[] arm; public HipKey[] hip; public float lean, step; }

        static readonly MotionSet Run = new MotionSet
        {
            leg = new[] {
                new LegKey(0.00f, 28, 18), new LegKey(0.12f, 12, 38), new LegKey(0.25f, -8, 25), new LegKey(0.38f, -32, 8),
                new LegKey(0.50f, -45, 25), new LegKey(0.62f, -22, 95), new LegKey(0.75f, 8, 100), new LegKey(0.88f, 32, 55),
                new LegKey(1.00f, 28, 18) },
            arm = new[] { new ArmKey(0.00f, 45, 58), new ArmKey(0.25f, 0, 68), new ArmKey(0.50f, -72, 62), new ArmKey(0.75f, -10, 70), new ArmKey(1.00f, 45, 58) },
            hip = new[] {
                new HipKey(0.00f, 0f), new HipKey(0.12f, -0.085f), new HipKey(0.30f, 0.02f), new HipKey(0.44f, 0.055f),
                new HipKey(0.50f, 0.04f), new HipKey(0.62f, -0.085f), new HipKey(0.80f, 0.02f), new HipKey(0.94f, 0.055f), new HipKey(1.00f, 0f) },
            lean = 16f, step = 1.05f,
        };

        // ダッシュ：体を深く倒し、後ろ脚を体と一直線に伸ばす
        static readonly MotionSet Dash = new MotionSet
        {
            leg = new[] {
                new LegKey(0.00f, 34, 26), new LegKey(0.12f, 16, 52), new LegKey(0.25f, -14, 30), new LegKey(0.38f, -44, 8),
                new LegKey(0.50f, -62, 18), new LegKey(0.62f, -30, 110), new LegKey(0.75f, 10, 118), new LegKey(0.88f, 38, 68),
                new LegKey(1.00f, 34, 26) },
            arm = new[] { new ArmKey(0.00f, 58, 72), new ArmKey(0.25f, 6, 82), new ArmKey(0.50f, -88, 74), new ArmKey(0.75f, -14, 84), new ArmKey(1.00f, 58, 72) },
            hip = new[] {
                new HipKey(0.00f, 0f), new HipKey(0.12f, -0.10f), new HipKey(0.30f, 0.03f), new HipKey(0.44f, 0.075f),
                new HipKey(0.50f, 0.06f), new HipKey(0.62f, -0.10f), new HipKey(0.80f, 0.03f), new HipKey(0.94f, 0.075f), new HipKey(1.00f, 0f) },
            lean = 43f, step = 1.45f,
        };

        // 採用案 B「大股」：歩幅を大きく、手足の回転をゆっくりに（速度 = 歩幅 × 回転なので、回転を落とすぶん歩幅が伸びる）
        const float StepMul = 1.85f, LeanMul = 1.05f, HipMul = 1.15f, SwingMul = 1.10f, ArmMul = 0.85f;

        static float StepLength(bool dash) => (dash ? Dash.step : Run.step) * StepMul;

        // ---- 線 ----
        const int Bones = 9, RingN = 24;
        readonly LineRenderer[] lines = new LineRenderer[Bones];
        readonly LineRenderer head;
        readonly Transform root;

        // ダッシュの残像（4 コマ前・8 コマ前・12 コマ前の形を薄く出す）
        class Snap { public Vector3[] bones = new Vector3[Bones * 2]; public Vector3[] ring = new Vector3[RingN]; }
        readonly List<Snap> history = new List<Snap>();
        readonly LineRenderer[][] ghostLines = new LineRenderer[3][];
        readonly LineRenderer[] ghostHeads = new LineRenderer[3];

        float phase;            // 走りの位相（ラジアン。π で 1 歩）
        float yaw;              // 体の向き（ラジアン。0 = +x を向く）
        float boilT;            // 手描きの震えの時計
        Vector2 boil;
        int plantHalf = -1;     // 地面に着いている脚（0 = A、1 = B）
        float plantX;           // その足を留める x（シミュレーションの座標）

        readonly Vector3[] cur = new Vector3[Bones * 2];
        readonly Vector3[] ring = new Vector3[RingN];

        public Stickman()
        {
            root = new GameObject("棒人間").transform;
            var ink = Paint.Get(new Color(0.10f, 0.094f, 0.082f));
            for (int i = 0; i < Bones; i++) lines[i] = MakeLine("骨", ink, 2, false);
            head = MakeLine("頭", ink, RingN, true);
            var ghost = Paint.Get(new Color(0.10f, 0.094f, 0.082f, 0.16f), transparent: true);
            for (int g = 0; g < 3; g++)
            {
                ghostLines[g] = new LineRenderer[Bones];
                for (int i = 0; i < Bones; i++) ghostLines[g][i] = MakeLine("残像", ghost, 2, false);
                ghostHeads[g] = MakeLine("残像の頭", ghost, RingN, true);
            }
        }

        LineRenderer MakeLine(string name, Material m, int n, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = m;
            lr.useWorldSpace = true;
            lr.positionCount = n;
            lr.loop = loop;
            lr.widthMultiplier = LineW;
            lr.numCapVertices = loop ? 0 : 4;      // 線の端を丸く
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.View;     // いつもカメラの方を向けて、線の太さを保つ
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        public void SetVisible(bool v) { root.gameObject.SetActive(v); }

        // キー列を 0〜1 の位相で読む（線形補間）
        static void Sample<T>(T[] keys, float t, System.Func<T, float> time, out int i, out float u)
        {
            float p = ((t % 1f) + 1f) % 1f;
            i = 0;
            while (i < keys.Length - 2 && time(keys[i + 1]) <= p) i++;
            float span = time(keys[i + 1]) - time(keys[i]);
            u = span > 1e-6f ? (p - time(keys[i])) / span : 0f;
        }
        static void Leg(LegKey[] k, float t, out float thigh, out float knee)
        {
            Sample(k, t, x => x.t, out int i, out float u);
            thigh = Mathf.Lerp(k[i].thigh, k[i + 1].thigh, u); knee = Mathf.Lerp(k[i].knee, k[i + 1].knee, u);
        }
        static void Arm(ArmKey[] k, float t, out float upper, out float elbow)
        {
            Sample(k, t, x => x.t, out int i, out float u);
            upper = Mathf.Lerp(k[i].upper, k[i + 1].upper, u); elbow = Mathf.Lerp(k[i].elbow, k[i + 1].elbow, u);
        }
        static float Hip(HipKey[] k, float t)
        {
            Sample(k, t, x => x.t, out int i, out float u);
            return Mathf.Lerp(k[i].dy, k[i + 1].dy, u);
        }

        // 角度（度、0 = 真下、正 = 前）から向き
        static Vector2 Dir(float deg) => new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad));

        // 2 本の骨の IK：根 a から先 b へ届くときの、まん中の関節の位置
        static Vector2 SolveIK(Vector2 a, ref Vector2 b, float l1, float l2, float bend)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            float maxD = (l1 + l2) * 0.999f;
            if (len > maxD) { d *= maxD / len; len = maxD; b = a + d; }
            if (len < 1e-5f) len = 1e-5f;
            float t = (l1 * l1 - l2 * l2 + len * len) / (2f * len);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - t * t));
            Vector2 u = d / len;
            Vector2 perp = new Vector2(-u.y * bend, u.x * bend);
            return a + u * t + perp * h;
        }

        // pos：補間したプレイヤーの角の位置（シミュレーションの座標）
        public void Update(PlayerMotor p, Vector3 pos, bool is3D, float dt)
        {
            float px = pos.x + p.box.w / 2f, py = pos.y, pz = pos.z + p.box.d / 2f;

            // 手描きの震え（1 秒に 10 回、ほんの少しずらす）
            boilT += dt;
            if (boilT > 0.1f) { boilT = 0f; boil = new Vector2(Random.Range(-0.01f, 0.01f), Random.Range(-0.01f, 0.01f)); }
            px += boil.x; py += boil.y;

            // 体の向き。2D は左右だけ、3D は進む向き。急に回らないよう少しずつ寄せる
            float want = p.facing > 0f ? 0f : Mathf.PI;
            if (is3D && new Vector2(p.vel.x, p.vel.z).magnitude > 0.4f) want = Mathf.Atan2(-p.vel.z, p.vel.x);
            float dyaw = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            yaw += dyaw * Mathf.Min(1f, dt * 22f);

            bool dash = p.sprinting;
            var set = dash ? Dash : Run;
            float speed = is3D ? new Vector2(p.vel.x, p.vel.z).magnitude : Mathf.Abs(p.vel.x);
            float speed01 = Mathf.Min(1f, speed / Mathf.Max(Tune.runMax, 0.001f));
            bool airborne = !p.grounded;
            phase += Mathf.PI * speed * dt / StepLength(dash);
            float ph = (phase / (Mathf.PI * 2f)) % 1f;
            float s01 = airborne ? 0.55f : speed01;

            // ---- ポーズ ----
            float sw = SwingMul * (0.25f + 0.75f * s01);
            float lean = set.lean * LeanMul * (0.35f + 0.65f * s01);
            float hipDY = Hip(set.hip, ph) * HipMul * s01;
            Leg(set.leg, ph, out float thA, out float knA);
            Leg(set.leg, ph + 0.5f, out float thB, out float knB);
            Arm(set.arm, ph + 0.5f, out float upA, out float elA);
            Arm(set.arm, ph, out float upB, out float elB);
            thA *= sw; knA *= sw; thB *= sw; knB *= sw;
            upA *= sw * ArmMul; upB *= sw * ArmMul;
            elA *= 0.4f + 0.6f * sw; elB *= 0.4f + 0.6f * sw;

            // ---- 関節（体の中の座標。+x が前、+y が上） ----
            float lr = lean * Mathf.Deg2Rad;
            var hip = new Vector2(0f, HipY + hipDY);
            var chest = hip + new Vector2(Mathf.Sin(lr), Mathf.Cos(lr)) * Torso;
            var headC = chest + new Vector2(Mathf.Sin(lr), Mathf.Cos(lr)) * HeadR * 0.9f;
            var kneeA = hip + Dir(thA) * Thigh; var footA = kneeA + Dir(thA - knA) * Shin;
            var kneeB = hip + Dir(thB) * Thigh; var footB = kneeB + Dir(thB - knB) * Shin;
            var shoulder = chest + new Vector2(0f, -0.04f);
            var elbA = shoulder + Dir(upA) * UpperArm; var handA = elbA + Dir(upA + elA) * ForeArm;
            var elbB = shoulder + Dir(upB) * UpperArm; var handB = elbB + Dir(upB + elB) * ForeArm;

            // ---- 地面に着いている脚の足を留める ----
            float fwd = p.facing > 0f ? 1f : -1f;
            int half = ph < 0.5f ? 0 : 1;
            if (half != plantHalf) { plantHalf = half; plantX = px + (half == 0 ? footA.x : footB.x) * fwd; }
            if (!airborne && speed01 > 0.05f && !is3D)
            {
                float localX = (plantX - px) * fwd;
                if (Mathf.Abs(localX - hip.x) < (Thigh + Shin) * 0.95f)
                {
                    var target = new Vector2(localX, 0f);
                    var knee = SolveIK(hip, ref target, Thigh, Shin, -1f);
                    if (half == 0) { kneeA = knee; footA = target; } else { kneeB = knee; footB = target; }
                }
            }

            // ---- 体の中の座標 → 世界（シミュレーションの座標）→ Unity ----
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            Vector3 W(Vector2 q, float side) =>
                Paint.ToWorld(px + q.x * c + side * s, py + q.y, pz - q.x * s + side * c);

            int n = 0;
            void Bone(Vector2 a, Vector2 b, float side) { cur[n++] = W(a, side); cur[n++] = W(b, side); }
            Bone(hip, chest, 0f);
            Bone(hip, kneeA, HipHalfW); Bone(kneeA, footA, HipHalfW);
            Bone(hip, kneeB, -HipHalfW); Bone(kneeB, footB, -HipHalfW);
            Bone(shoulder, elbA, ShoulderHalfW); Bone(elbA, handA, ShoulderHalfW);
            Bone(shoulder, elbB, -ShoulderHalfW); Bone(elbB, handB, -ShoulderHalfW);
            for (int i = 0; i < RingN; i++)
            {
                float a = i / (float)RingN * Mathf.PI * 2f;
                ring[i] = W(headC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * HeadR, 0f);
            }
            for (int i = 0; i < Bones; i++) { lines[i].SetPosition(0, cur[i * 2]); lines[i].SetPosition(1, cur[i * 2 + 1]); }
            head.SetPositions(ring);

            // ---- ダッシュの残像 ----
            var snap = history.Count >= 14 ? history[13] : new Snap();
            if (history.Count >= 14) history.RemoveAt(13);
            System.Array.Copy(cur, snap.bones, cur.Length);
            System.Array.Copy(ring, snap.ring, ring.Length);
            history.Insert(0, snap);
            for (int g = 0; g < 3; g++)
            {
                int idx = (g + 1) * 4;
                bool on = dash && idx < history.Count;
                ghostHeads[g].gameObject.SetActive(on);
                for (int i = 0; i < Bones; i++)
                {
                    ghostLines[g][i].gameObject.SetActive(on);
                    if (on) { ghostLines[g][i].SetPosition(0, history[idx].bones[i * 2]); ghostLines[g][i].SetPosition(1, history[idx].bones[i * 2 + 1]); }
                }
                if (on) ghostHeads[g].SetPositions(history[idx].ring);
            }
        }
    }
}
