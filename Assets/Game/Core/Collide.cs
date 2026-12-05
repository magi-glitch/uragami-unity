using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // 自作の箱の当たり判定（HTML 版の src/physics.js を移した）。
    // Unity の物理エンジンは使わない。精密なアクションでは、コヨーテタイムなどの猶予の処理と
    // 物理エンジンの押し戻しがかみ合わないため（企画書の技術方針）。
    // 動かすときは x → z → y の順に 1 軸ずつ、1px（1/32 タイル）刻みで進める。すり抜けが起きない。
    public static class Collide
    {
        public static bool Overlaps3(Box a, Box b)
        {
            return a.x < b.x + b.w && a.x + a.w > b.x &&
                   a.y < b.y + b.h && a.y + a.h > b.y &&
                   a.z < b.z + b.d && a.z + a.d > b.z;
        }

        // 2D は奥行き（z）を見ない
        public static bool Overlaps2(Box a, Box b)
        {
            return a.x < b.x + b.w && a.x + a.w > b.x &&
                   a.y < b.y + b.h && a.y + a.h > b.y;
        }

        // 2D で判定に参加するのは、紙（z = planeZ）の前後 0.5 の厚みにかかる箱だけ（企画書の Z 軸の規則）
        public static bool InSlab(Box b, float planeZ, float half = 0.5f)
        {
            return b.z < planeZ + half && b.z + b.d > planeZ - half;
        }

        public static Box FirstHit(Box box, List<Box> solids, bool is2D)
        {
            for (int i = 0; i < solids.Count; i++)
            {
                var s = solids[i];
                if (is2D ? Overlaps2(box, s) : Overlaps3(box, s)) return s;
            }
            return null;
        }

        public struct SweepHit
        {
            public bool hit;
            public float sign;
            public float remaining;
        }

        // 1 軸を 1px 刻みで進める。ぶつかったら直前で止め、進み残した距離を返す。
        public static SweepHit SweepAxis(Box box, int axis, float delta, List<Box> solids, bool is2D)
        {
            var r = new SweepHit();
            if (delta == 0f) return r;
            float sign = Mathf.Sign(delta);
            float remaining = Mathf.Abs(delta);
            int guard = 0;
            while (remaining > 1e-6f && guard++ < 4096)
            {
                float step = Mathf.Min(Tune.PX, remaining);
                Add(box, axis, step * sign);
                if (FirstHit(box, solids, is2D) != null)
                {
                    Add(box, axis, -step * sign);
                    r.hit = true; r.sign = sign; r.remaining = remaining;
                    return r;
                }
                remaining -= step;
            }
            return r;
        }

        static void Add(Box b, int axis, float v)
        {
            if (axis == 0) b.x += v; else if (axis == 1) b.y += v; else b.z += v;
        }

        // 上へ跳んで天井の角に頭が当たったとき、横へ少しずらせば通れるなら通す。
        // これが無いと「頭が引っかかって落ちる」理不尽な体験になる。
        static bool TryCornerNudge(Box box, List<Box> solids, bool is2D)
        {
            int maxPx = Tune.cornerNudgePx;
            if (maxPx <= 0) return false;
            float ox = box.x;
            for (int i = 1; i <= maxPx; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    float dir = k == 0 ? 1f : -1f;
                    box.x = ox + dir * i * Tune.PX;
                    if (FirstHit(box, solids, is2D) != null) continue;
                    box.y += Tune.PX;
                    bool blocked = FirstHit(box, solids, is2D) != null;
                    box.y -= Tune.PX;
                    if (!blocked) return true;   // ずらした位置で上昇を続ける
                }
            }
            box.x = ox;
            return false;
        }

        // 落ちているとき、あと数 px で足場に乗れたのに縁をかすめて落ちる、を救う
        static bool TryLedgeSnap(Box box, List<Box> solids, bool is2D, float moveDirX)
        {
            int maxPx = Tune.ledgeSnapPx;
            if (maxPx <= 0 || moveDirX == 0f) return false;
            float ox = box.x;
            for (int i = 1; i <= maxPx; i++)
            {
                box.x = ox + moveDirX * i * Tune.PX;
                if (FirstHit(box, solids, is2D) != null) { box.x = ox; return false; }
                box.y -= Tune.PX;
                bool landed = FirstHit(box, solids, is2D) != null;
                box.y += Tune.PX;
                if (landed) return true;
            }
            box.x = ox;
            return false;
        }

        public struct MoveResult
        {
            public bool hitX, hitY, hitZ, grounded, ceiling;
        }

        // 位置と速さ（タイル/秒）を持つ箱を 1 コマぶん動かす
        public static MoveResult MoveAndCollide(Box box, ref Vector3 vel, float dt, List<Box> solids,
                                                bool is2D, bool cornerCorrect, float ledgeSnapDir)
        {
            var res = new MoveResult();

            if (SweepAxis(box, 0, vel.x * dt, solids, is2D).hit) { res.hitX = true; vel.x = 0f; }

            if (!is2D && SweepAxis(box, 2, vel.z * dt, solids, is2D).hit) { res.hitZ = true; vel.z = 0f; }

            // 上下。天井に当たったら角の補正を試し、通れたら残りの上昇を続ける
            float dy = vel.y * dt;
            int attempts = 0;
            while (attempts++ < 3)
            {
                var hy = SweepAxis(box, 1, dy, solids, is2D);
                if (!hy.hit)
                {
                    if (dy < 0f && ledgeSnapDir != 0f && TryLedgeSnap(box, solids, is2D, ledgeSnapDir))
                    {
                        res.grounded = true; vel.y = 0f;
                    }
                    break;
                }
                if (hy.sign > 0f)
                {
                    if (cornerCorrect && TryCornerNudge(box, solids, is2D))
                    {
                        dy = hy.remaining;
                        continue;
                    }
                    res.hitY = true; res.ceiling = true; vel.y = 0f;
                }
                else
                {
                    res.hitY = true; res.grounded = true; vel.y = 0f;
                }
                break;
            }
            return res;
        }

        // 足もと 1px 下を探って、立っているかを調べる
        public static bool IsGrounded(Box box, List<Box> solids, bool is2D)
        {
            box.y -= Tune.PX;
            bool hit = FirstHit(box, solids, is2D) != null;
            box.y += Tune.PX;
            return hit;
        }

        // やられる判定は見た目の 70%（企画書「見た目より優しい」）
        public static Box Hitbox(Box b, float scale)
        {
            float w = b.w * scale, h = b.h * scale, d = b.d * scale;
            return new Box(b.x + (b.w - w) / 2f, b.y + (b.h - h) / 2f, b.z + (b.d - d) / 2f, w, h, d);
        }
    }
}
