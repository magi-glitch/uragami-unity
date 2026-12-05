using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 動く仕掛け（HTML 版の src/gimmicks.js と src/balls.js を移した）。
    // 全部に共通の約束：
    //   Step で進む / Reset で始めの状態へ戻る（やられたときに必ず呼ぶ）
    //   SolidBox(is3D)  … 今その次元で足場なら箱を返す（足場でなければ null）
    //   HazardBox(is3D) … 今その次元で触れるとやられるなら箱を返す
    public abstract class Gimmick
    {
        public virtual void Reset(bool hard) { }
        public virtual void Step(float dt, PlayerMotor p, bool is3D) { }
        public virtual Box SolidBox(bool is3D) => null;
        public virtual Box HazardBox(bool is3D) => null;
    }

    // 破れる紙。乗って delay 秒で破れ、respawn 秒で戻る
    public class Crumble : Gimmick
    {
        public readonly LvCrumble s;
        public float t, gone;
        public string state;   // ok / cracking / gone
        public Crumble(LvCrumble s) { this.s = s; Reset(true); }
        float Delay => s.delay > 0f ? s.delay : 0.33f;
        public override void Reset(bool hard) { t = 0f; gone = 0f; state = "ok"; }
        public override void Step(float dt, PlayerMotor p, bool is3D)
        {
            if (state == "gone")
            {
                gone += dt;
                if (gone >= (s.respawn > 0f ? s.respawn : 2.5f)) Reset(false);
                return;
            }
            var b = p.box;
            bool on = p.grounded && b.x + b.w > s.x && b.x < s.x + s.w && Mathf.Abs(b.y - (s.y + s.h)) < 0.12f;
            if (on)
            {
                t += dt;
                state = "cracking";
                if (t >= Delay) { state = "gone"; gone = 0f; }
            }
            else if (state == "cracking")
            {
                // 降りても割れ目は戻らない。踏み直すと続きから割れる
                t = Mathf.Max(0f, t - dt * 0.4f);
                if (t <= 0f) state = "ok";
            }
        }
        public float Crack => Mathf.Min(1f, t / Delay);
        public override Box SolidBox(bool is3D) => state == "gone" ? null : new Box(s.x, s.y, -0.5f, s.w, s.h, 1f, "solid");
    }

    // 紙のバネ。触れたら打ち上げる（足場にはしない。足場にすると横から走り込んだとき壁になる）
    public class Spring : Gimmick
    {
        public readonly LvSpring s;
        public float squash;
        public Spring(LvSpring s) { this.s = s; }
        public override void Reset(bool hard) { squash = 0f; }
        public override void Step(float dt, PlayerMotor p, bool is3D) { if (squash > 0f) squash = Mathf.Max(0f, squash - dt * 5f); }
        float W => s.w > 0f ? s.w : 1.4f;
        float H => s.h > 0f ? s.h : 0.5f;
        public bool TryLaunch(PlayerMotor p)
        {
            var b = p.box;
            if (p.vel.y > 0.5f || squash > 0.5f) return false;   // 上昇中・続けての発火はしない
            if (b.x + b.w <= s.x || b.x >= s.x + W) return false;
            if (b.y > s.y + H + 0.25f || b.y + b.h < s.y) return false;
            squash = 1f;
            return true;
        }
        public float Power => s.power > 0f ? s.power : 1.75f;
    }

    // 出入りする画鋲。紙の裏から部屋の側へ突き出す（3D でだけ刺さる）
    public class TimedPin : Gimmick
    {
        public readonly LvTimedPin s;
        double t;   // 足し算でためる時計なので倍精度
        public TimedPin(LvTimedPin s) { this.s = s; Reset(true); }
        float Period => s.period > 0f ? s.period : 2.2f;
        public override void Reset(bool hard) { t = (double)s.phase * Period; }
        public override void Step(float dt, PlayerMotor p, bool is3D) { t = (t + dt) % Period; }
        // 出ている量 0〜1
        public float Out
        {
            get
            {
                float outT = Period * (s.outRatio > 0f ? s.outRatio : 0.5f);
                const float edge = 0.14f;
                if (t < edge) return (float)(t / edge);
                if (t < outT - edge) return 1f;
                if (t < outT) return (float)((outT - t) / edge);
                return 0f;
            }
        }
        public override Box HazardBox(bool is3D)
        {
            if (!is3D) return null;             // 2D では無害な突起の絵
            float o = Out;
            if (o < 0.35f) return null;
            return new Box(s.x, s.y, -0.5f, 0.45f, 0.45f, 5.5f * o, "pin");
        }
    }

    // 動く棚（部屋の側を往復する）。紙の厚みにかからないので 3D でしか乗れない
    public class Lift : Gimmick
    {
        public readonly LvLift s;
        double u;          // 進み具合 0〜1。足し算でためていくので倍精度（単精度だと折り返す瞬間が HTML 版とずれる）
        float dir = 1f;
        public float dx, dy;
        public Lift(LvLift s) { this.s = s; }
        public override void Reset(bool hard) { u = 0.0; dir = 1f; dx = dy = 0f; }
        public float X => (float)(s.x0 + (double)(s.x1 - s.x0) * u);
        public float Y => (float)(s.y0 + (double)(s.y1 - s.y0) * u);
        public override void Step(float dt, PlayerMotor p, bool is3D)
        {
            float len = new Vector2(s.x1 - s.x0, s.y1 - s.y0).magnitude;
            if (len <= 0f) len = 1f;
            float px = X, py = Y;
            u += dir * (double)(s.speed > 0f ? s.speed : 3f) * dt / len;
            if (u >= 1.0) { u = 1.0; dir = -1f; }
            if (u <= 0.0) { u = 0.0; dir = 1f; }
            dx = X - px; dy = Y - py;
        }
        public Box Box3D => new Box(X, Y, s.z != 0f ? s.z : 1.5f, s.w > 0f ? s.w : 4f, s.h > 0f ? s.h : 0.8f, s.d > 0f ? s.d : 1.5f, "solid");
        public override Box SolidBox(bool is3D) => is3D ? Box3D : null;
    }

    // 出入りする描かれたトゲ。床から伸びたり引っ込んだりする（2D のタイミング勝負）。
    // 高さは跳んでも越えられない 5.2（真上に天井があれば天井まで）
    public class TimedSpike : Gimmick
    {
        public readonly LvTimedSpike s;
        public float h;
        double t;   // 足し算でためる時計なので倍精度
        public TimedSpike(LvTimedSpike s, LevelData level)
        {
            this.s = s;
            h = 5.2f;
            float w = W;
            foreach (var b in level.solids)
            {
                if (b.kind != "solid") continue;
                if (b.x >= s.x + w || b.x + b.w <= s.x) continue;
                if (b.z >= 0.7f || b.z + b.d <= -0.5f) continue;
                if (b.y < s.y + 0.5f) continue;
                h = Mathf.Min(h, b.y - s.y);
            }
            Reset(true);
        }
        public float W => s.w > 0f ? s.w : 1f;
        float Period => s.period > 0f ? s.period : 2f;
        public override void Reset(bool hard) { t = (double)s.phase * Period; }
        public override void Step(float dt, PlayerMotor p, bool is3D) { t = (t + dt) % Period; }
        public float Out
        {
            get
            {
                float outT = Period * (s.outRatio > 0f ? s.outRatio : 0.5f);
                const float edge = 0.12f;
                if (t < edge) return (float)(t / edge);
                if (t < outT - edge) return 1f;
                if (t < outT) return (float)((outT - t) / edge);
                return 0f;
            }
        }
        public override Box HazardBox(bool is3D)
        {
            float o = Out;
            if (o < 0.3f) return null;        // 引っ込んでいる間は踏める
            return new Box(s.x, s.y, -0.5f, W, h * o, 1.2f, "spike");
        }
    }

    // 隠しブロック。見えないが、下から頭で叩くと出てくる。出たあとはただの足場
    public class Hidden : Gimmick
    {
        public readonly Box s;
        public bool shown, found;
        public float pop;
        public Hidden(Box s) { this.s = s; }
        // やられても「もう見つけた」ことは覚えている（覚えた近道を毎回探し直させない）
        public override void Reset(bool hard) { if (hard) found = false; shown = found; pop = 0f; }
        public override void Step(float dt, PlayerMotor p, bool is3D)
        {
            if (pop > 0f) pop = Mathf.Max(0f, pop - dt * 6f);
            if (shown || p.vel.y <= 0f) return;
            var b = p.box;
            float w = s.w > 0f ? s.w : 1f, h = s.h > 0f ? s.h : 1f;
            if (b.x + b.w <= s.x || b.x >= s.x + w) return;
            float z = s.d > 0f ? s.z : -0.5f, d = s.d > 0f ? s.d : 1f;
            if (is3D && (b.z + b.d <= z || b.z >= z + d)) return;
            // 頭が下面の帯に入ったら出す（帯で見るので速く跳んでもすり抜けない）
            float head = b.y + b.h;
            float band = Mathf.Max(0.4f, Mathf.Abs(p.vel.y) * Tune.DT * 2.2f);
            if (head > s.y - band && head < s.y + h * 0.6f)
            {
                shown = true; found = true; pop = 1f;
                p.vel.y = Mathf.Min(p.vel.y, 0f);     // 叩いたら跳ね返る
                if (head > s.y) b.y = s.y - b.h;      // 頭が埋まったまま足場にしない
            }
        }
        public override Box SolidBox(bool is3D)
        {
            if (!shown) return null;
            return new Box(s.x, s.y, s.d > 0f ? s.z : -0.5f, s.w > 0f ? s.w : 1f, s.h > 0f ? s.h : 1f, s.d > 0f ? s.d : 1f, "solid");
        }
    }

    // 鉄球。部屋の実物。
    //   2D … 部屋の鉄球が紙に落とす影。避けるにはジャンプしかない
    //   3D … 鉄球そのもの。奥行きに 1 歩ずれれば当たらない（切り替えそのものが避け方になる）
    // 1 本の砲台から interval 秒おきに撃つので、走り切る時間 ÷ interval 個の玉を、撃つ時刻をずらして用意する
    public class Ball : Gimmick
    {
        public readonly LvBall s;
        public readonly float r, speed, gap, delay;
        public readonly int lead;     // 0 番の玉だけ砲台を持つ
        public double x, wait;   // 足し算でためるので倍精度
        public float spin;
        public Ball(LvBall s, float r, float speed, float gap, float delay, int lead)
        {
            this.s = s; this.r = r; this.speed = speed; this.gap = gap; this.delay = delay; this.lead = lead;
            Reset(true);
        }
        // やられたら必ず始めの位置へ戻す（戻らないと、復帰した瞬間にそのまま轢かれる）
        public override void Reset(bool hard) { x = s.x1; wait = delay; spin = 0f; }
        public bool Active => wait <= 0f;
        public override void Step(float dt, PlayerMotor p, bool is3D)
        {
            if (wait > 0f) { wait -= dt; return; }
            x -= (double)speed * dt;
            spin += speed * dt / r;
            if (x < s.x0 - r) { x = s.x1; wait = gap; }
        }
        // 砲台は部屋に据えた実物で、2D でも 3D でも足場
        public override Box SolidBox(bool is3D)
        {
            if (lead != 0) return null;
            float len = r * 5.2f, hb = r * 0.72f;
            float bx = s.x1 + r, by = s.y - hb;
            return is3D ? new Box(bx, by, s.z - hb, len, hb * 2f, hb * 2f, "solid") : new Box(bx, by, -0.5f, len, hb * 2f, 1f, "solid");
        }
        public override Box HazardBox(bool is3D)
        {
            if (!Active) return null;
            float rr = r * 0.82f;   // 見た目より少し優しく
            float bx = (float)x;
            return is3D ? new Box(bx - rr, s.y - rr, s.z - rr, rr * 2f, rr * 2f, rr * 2f)
                        : new Box(bx - rr, s.y - rr, -0.5f, rr * 2f, rr * 2f, 1f);
        }

        public static IEnumerable<Ball> Expand(LvBall s)
        {
            float speed = s.speed > 0f ? s.speed : 5.5f;
            float r = s.r > 0f ? s.r : 0.55f;
            float travel = ((s.x1 - s.x0) + r * 2f) / speed;
            float interval = s.interval > 0f ? s.interval : travel;
            int n = Mathf.Clamp(Mathf.CeilToInt(travel / Mathf.Max(0.15f, interval)), 1, 24);
            float cycle = n * interval;
            for (int i = 0; i < n; i++)
                yield return new Ball(s, r, speed, Mathf.Max(0f, cycle - travel), s.delay + i * interval, i);
        }
    }

    // 面の仕掛けをまとめて持つ
    public class GimmickSet
    {
        public readonly List<Gimmick> all = new List<Gimmick>();
        public readonly List<Spring> springs = new List<Spring>();
        public readonly List<Lift> lifts = new List<Lift>();

        public GimmickSet(LevelData d)
        {
            if (d.crumbles != null) foreach (var s in d.crumbles) all.Add(new Crumble(s));
            if (d.springs != null) foreach (var s in d.springs) { var g = new Spring(s); springs.Add(g); all.Add(g); }
            if (d.timedPins != null) foreach (var s in d.timedPins) all.Add(new TimedPin(s));
            if (d.lifts != null) foreach (var s in d.lifts) { var g = new Lift(s); lifts.Add(g); all.Add(g); }
            if (d.timedSpikes != null) foreach (var s in d.timedSpikes) all.Add(new TimedSpike(s, d));
            if (d.hiddens != null) foreach (var s in d.hiddens) all.Add(new Hidden(s));
            if (d.balls != null) foreach (var s in d.balls) foreach (var b in Ball.Expand(s)) all.Add(b);
            foreach (var g in all) g.Reset(true);
        }

        public void Reset(bool hard) { foreach (var g in all) g.Reset(hard); }

        public void Step(float dt, PlayerMotor p, bool is3D) { foreach (var g in all) g.Step(dt, p, is3D); }

        // 今の次元で足場になっている仕掛けの箱。2D では紙の厚みにかかる物だけ
        public void Solids(bool is3D, float planeZ, List<Box> into)
        {
            foreach (var g in all)
            {
                var b = g.SolidBox(is3D);
                if (b != null && (is3D || Collide.InSlab(b, planeZ))) into.Add(b);
            }
        }

        public void Hazards(bool is3D, float planeZ, List<Box> into)
        {
            foreach (var g in all)
            {
                var b = g.HazardBox(is3D);
                if (b != null && (is3D || Collide.InSlab(b, planeZ))) into.Add(b);
            }
        }
    }
}
