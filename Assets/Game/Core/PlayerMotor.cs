using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // プレイヤーの動き（HTML 版の src/player.js を移した）。
    // 2D と 3D で同じ箱を使い、ぶつかる地形だけを差し替える。数値は Tune から読む。
    public class PlayerMotor
    {
        public readonly Box box = new Box(0, 0, -Tune.PlayerW / 2f, Tune.PlayerW, Tune.PlayerH, Tune.PlayerW);
        public Vector3 vel;
        public Vector3 prev;          // 1 コマ前の位置（画面の補間用）
        public float facing = 1f;
        public bool grounded;
        public int coyote;            // 足場から落ちたあと、まだジャンプできる残りコマ
        public int jumpBuffer;        // 押したジャンプを覚えておく残りコマ
        public bool jumping;          // 自分で跳んで上昇中（離すと上昇を切る対象）
        public int invuln;            // やられない残りコマ
        public float stamina = Tune.staminaMax;
        public bool sprinting;
        public bool exhausted;        // ばて中。遅くなり、ダッシュできない
        public bool justJumped;

        public float CenterX => box.CenterX;
        public float CenterY => box.CenterY;
        public float CenterZ => box.CenterZ;

        static float Approach(float v, float target, float maxDelta)
        {
            return v > target ? Mathf.Max(target, v - maxDelta) : Mathf.Min(target, v + maxDelta);
        }

        // 3D の入力（右・手前）を、カメラの横回りの角度に合わせた世界の向きに直す
        public static Vector2 InputToWorld(float mx, float mz, float yawDeg)
        {
            float y = yawDeg * Mathf.Deg2Rad;
            float rx = Mathf.Cos(y), rz = -Mathf.Sin(y);
            float fx = -Mathf.Sin(y), fz = -Mathf.Cos(y);
            return new Vector2(mx * rx - mz * fx, mx * rz - mz * fz);
        }

        public void RespawnAt(float x, float y)
        {
            box.x = x - Tune.PlayerW / 2f;
            box.y = y;
            box.z = -Tune.PlayerW / 2f;
            vel = Vector3.zero;
            grounded = false;
            coyote = 0; jumpBuffer = 0; jumping = false; invuln = 0;
            stamina = Tune.staminaMax; sprinting = false; exhausted = false;
            SyncPrev();
        }

        public void SyncPrev() { prev = new Vector3(box.x, box.y, box.z); }

        // 1 コマぶん動かす。solids はその次元でぶつかる地形だけ（呼ぶ側が選ぶ）。
        // yawDeg は 3D のときのカメラの横回り（入力の向きを合わせるため）。
        public void Step(IGameInput input, bool is2D, List<Box> solids, float yawDeg)
        {
            SyncPrev();

            // ---- 先行入力 ----
            if (input.JumpPressed) jumpBuffer = Tune.bufferJump;
            else if (jumpBuffer > 0) jumpBuffer--;

            // ---- 入力の向き ----
            float mx = input.MoveX;
            float mz = is2D ? 0f : input.MoveZ;
            Vector2 dir = is2D ? new Vector2(mx, 0f) : InputToWorld(mx, mz, yawDeg);
            // 向きは長さ 1 にそろえ、速さは「どれだけ倒したか」で決める（斜めが速くならない）
            float raw = dir.magnitude;
            float dirLen = Mathf.Min(1f, raw);
            float nx = raw > 0f ? dir.x / raw : 0f;
            float nz = raw > 0f ? dir.y / raw : 0f;

            float accel = grounded ? Tune.Accel : Tune.Accel * Tune.airControl;
            float decel = grounded ? Tune.Decel : Tune.Decel * Tune.airControl;

            // ---- ダッシュとスタミナ ----
            bool wantSprint = input.DashHeld && dirLen > 0f && !exhausted && stamina > 0f;
            sprinting = wantSprint;
            justJumped = false;
            if (sprinting)
            {
                stamina -= Tune.staminaDrain * Tune.DT;
                if (stamina <= 0f) { stamina = 0f; exhausted = true; sprinting = false; }
            }
            else
            {
                float rec = exhausted ? Tune.staminaTiredRecover : Tune.staminaRecover;
                stamina = Mathf.Min(Tune.staminaMax, stamina + rec * Tune.DT);
                if (exhausted && stamina >= Tune.staminaRecoverTo) exhausted = false;
            }

            float speedMul = sprinting ? Tune.sprintMul : (exhausted ? Tune.tiredMul : 1f);
            float maxSpeed = Tune.runMax * (is2D ? 1f : Tune.run3DMul) * speedMul;

            if (dirLen > 0f)
            {
                float dot = vel.x * nx + vel.z * nz;
                float a = accel * (dot < 0f ? Tune.turnMul : 1f) * Tune.DT;   // 切り返しは速く
                vel.x = Approach(vel.x, nx * maxSpeed * dirLen, a);
                if (!is2D) vel.z = Approach(vel.z, nz * maxSpeed * dirLen, a);
                if (nx != 0f) facing = Mathf.Sign(nx);
            }
            else
            {
                vel.x = Approach(vel.x, 0f, decel * Tune.DT);
                if (!is2D) vel.z = Approach(vel.z, 0f, decel * Tune.DT);
            }
            if (is2D) vel.z = 0f;

            // ダッシュをやめた直後の速すぎる分は、すぐ消さずに少しずつ落とす（勢いを残す）
            float hs = Mathf.Sqrt(vel.x * vel.x + vel.z * vel.z);
            if (hs > maxSpeed)
            {
                float k = Mathf.Max(maxSpeed, hs - Tune.overspeedDecay * Tune.DT) / hs;
                vel.x *= k; vel.z *= k;
            }

            // ---- 重力 ----
            float g = Tune.Gravity;
            if (!grounded && Mathf.Abs(vel.y) < Tune.apexHangSpeed) g *= Tune.apexHangMul;
            if (vel.y < 0f)
            {
                g *= Tune.fallGravityMul;
                if (input.DownHeld && is2D) g *= Tune.fastFallMul;
            }
            vel.y = Mathf.Max(vel.y - g * Tune.DT, -Tune.Terminal);

            // ---- ジャンプ（コヨーテタイム＋先行入力） ----
            if (jumpBuffer > 0 && (grounded || coyote > 0))
            {
                vel.y = Tune.JumpSpeed;
                justJumped = true;
                jumpBuffer = 0;
                coyote = 0;
                grounded = false;
                jumping = true;
            }
            // 押す長さで高さが変わる：離した瞬間に上昇を切る
            if (jumping && vel.y > 0f && !input.JumpHeld)
            {
                vel.y *= Tune.jumpCutMul;
                jumping = false;
            }
            if (vel.y <= 0f) jumping = false;

            // ---- 動かしてぶつける ----
            bool wasGrounded = grounded;
            var res = Collide.MoveAndCollide(box, ref vel, Tune.DT, solids, is2D,
                                             cornerCorrect: true, ledgeSnapDir: vel.y < 0f ? facing : 0f);
            grounded = res.grounded || Collide.IsGrounded(box, solids, is2D);

            // ---- 紙より奥へは行けない（行けると背景の裏へ落ちる） ----
            if (!is2D && box.z < Tune.zBack)
            {
                box.z = Tune.zBack;
                if (vel.z < 0f) vel.z = 0f;
            }

            // ---- 奥行きを格子へ寄せる ----
            // 2D へ戻る位置を読みやすくするため。ただし足場を失う・壁に埋まるなら寄せない
            if (!is2D && grounded && input.MoveZ == 0f && Mathf.Abs(vel.z) < 0.4f)
            {
                float c = CenterZ;
                float diff = Mathf.Round(c) - c;
                if (Mathf.Abs(diff) > 1e-3f)
                {
                    float rate = 1f / Mathf.Max(Tune.zSnapTime, 1e-3f);
                    float delta = Mathf.Clamp(diff * rate * Tune.DT, -Mathf.Abs(diff), Mathf.Abs(diff));
                    float oz = box.z;
                    box.z += delta;
                    if (Collide.FirstHit(box, solids, false) != null || !Collide.IsGrounded(box, solids, false))
                        box.z = oz;
                }
            }

            // ---- コヨーテタイム ----
            if (grounded) coyote = Tune.coyoteFrames;
            else if (wasGrounded) coyote = Tune.coyoteFrames;
            else if (coyote > 0) coyote--;
        }

        // 無敵の残りは、やられる判定の「あと」に減らす（先に減らすと 6 回のはずが 5 回になる）
        public void TickInvuln() { if (invuln > 0) invuln--; }

        // バネなどで打ち上げる。jumping は立てない（立てると離したときに上昇を切られる）
        public void Launch(float speed)
        {
            vel.y = speed;
            jumping = false; grounded = false; coyote = 0; jumpBuffer = 0;
        }
    }
}
