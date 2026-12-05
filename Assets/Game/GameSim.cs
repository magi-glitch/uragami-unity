using System.Collections.Generic;
using UnityEngine;

namespace Uragami
{
    // ゲームの中身の計算（HTML 版の src/main.js の step の順番を移した）。画面には何も出さない。
    // 画面から切り離してあるので、Unity を開かなくても、決めた入力で動かして確かめられる。
    // 1 コマの順番：切り替えの演出 → 切り替えの受付 → 仕掛け → 棚で運ぶ → プレイヤー → バネ → 旗 → やられる・ゴール
    public class GameSim
    {
        public readonly LevelData data;
        public readonly GimmickSet gimmicks;
        public readonly PlayerMotor player = new PlayerMotor();
        public readonly Dimension dim = new Dimension();

        // 地形の仕分け（面を読んだときに 1 回だけ作る）
        public readonly List<Box> static2D = new List<Box>();    // 2D でぶつかる地形（紙の厚みにかかる物）
        public readonly List<Box> static3D = new List<Box>();    // 3D でぶつかる地形（全部）
        readonly List<Box> hazard2D = new List<Box>();           // 2D でやられる物（描かれたトゲ）
        readonly List<Box> hazard3D = new List<Box>();           // 3D でやられる物（画鋲と、手前へ突き出したトゲ）
        readonly List<Box> blockers3D = new List<Box>();         // 3D に出る位置を埋めていてはいけない物

        // 毎コマ作り直す一覧
        readonly List<Box> solidsNow = new List<Box>();
        readonly List<Box> hazardsNow = new List<Box>();
        readonly List<Box> land2D = new List<Box>();
        readonly List<Box> hard3D = new List<Box>();
        readonly List<Box> scratch = new List<Box>();

        public readonly float fallY;           // これより下へ落ちたらやられる
        public float clock;                    // 面を始めてからの時間（タイム）
        public int checkpoint = -1;            // 最後に取った旗
        public Vector2 spawnPoint;
        public int deaths;
        public bool goaled;
        public float deadTimer;                // やられてから戻るまでの残り
        public string lastDeath;               // 最後にやられた理由（確かめ用）
        int switchBuffer;                      // 切り替えの先行入力

        public bool Dead => deadTimer > 0f;

        public GameSim(LevelData data)
        {
            this.data = data;
            float lowest = float.MaxValue;
            foreach (var s in data.solids)
            {
                lowest = Mathf.Min(lowest, s.y);
                bool slab = Collide.InSlab(s, data.planeZ);
                if (s.kind == "solid") { static3D.Add(s); if (slab) static2D.Add(s); }
                else if (s.kind == "spike") { hazard3D.Add(s); if (slab) hazard2D.Add(s); }
                else if (s.kind == "pin") hazard3D.Add(s);
                if (s.kind == "solid" || s.kind == "spike" || s.kind == "pin") blockers3D.Add(s);
            }
            fallY = Mathf.Min(-24f, lowest - 8f);
            gimmicks = new GimmickSet(data);
            spawnPoint = new Vector2(data.spawn.x, data.spawn.y);
            gimmicks.Reset(true);
            Respawn();
        }

        void Respawn()
        {
            dim.Reset();
            gimmicks.Reset(false);
            switchBuffer = 0;
            player.RespawnAt(spawnPoint.x, spawnPoint.y);
        }

        // 1 コマ（1/60 秒）進める
        public void Step(IGameInput input)
        {
            if (goaled) return;
            if (deadTimer > 0f)
            {
                deadTimer -= Tune.DT;
                if (deadTimer <= 0f) Respawn();
                return;
            }
            clock += Tune.DT;

            // 演出中も先行入力は受け付け、演出が明けたちょうどに動く
            if (input.JumpPressed) player.jumpBuffer = Tune.bufferJump;
            if (input.SwitchPressed) switchBuffer = Tune.bufferSwitch;

            // ---- 切り替えの演出中は、ほかを全部止める ----
            BuildSwitchLists();
            if (dim.Step(player, data, land2D, hard3D)) return;

            if (switchBuffer > 0)
            {
                switchBuffer--;
                if (dim.Request(player, data, blockers3D, land2D, hard3D) == "ok") { switchBuffer = 0; return; }
            }

            bool is3D = dim.Is3D;

            // ---- 仕掛け ----
            gimmicks.Step(Tune.DT, player, is3D);

            // ---- 動く棚に乗っていたら一緒に運ぶ（運ばないと足もとだけ滑っていく） ----
            if (is3D) CarryOnLifts();

            // ---- プレイヤー ----
            solidsNow.Clear();
            solidsNow.AddRange(is3D ? static3D : static2D);
            gimmicks.Solids(is3D, data.planeZ, solidsNow);
            player.Step(input, !is3D, solidsNow, Tune.tpYaw);

            // ---- 紙のバネ ----
            foreach (var s in gimmicks.springs)
                if (s.TryLaunch(player)) player.Launch(Tune.JumpSpeed * s.Power);

            // ---- 旗（チェックポイント） ----
            TakeFlags();

            // ---- やられる・ゴール ----
            hazardsNow.Clear();
            hazardsNow.AddRange(is3D ? hazard3D : hazard2D);
            gimmicks.Hazards(is3D, data.planeZ, hazardsNow);
            if (player.invuln <= 0)
            {
                var hb = Collide.Hitbox(player.box, Tune.hitboxScale);
                foreach (var h in hazardsNow)
                    if (is3D ? Collide.Overlaps3(hb, h) : Collide.Overlaps2(hb, h)) { Die("触れた:" + h.kind + "@" + h.x.ToString("0.0")); return; }
            }
            player.TickInvuln();
            if (player.box.y < fallY) { Die("落ちた"); return; }

            var g = data.goal;
            if (g != null && Collide.Overlaps2(player.box, new Box(g.x, g.y, 0, g.w, g.h, 1))) goaled = true;
        }

        // 切り替えで使う一覧：紙へ戻る場所を決める物（地形・トゲ・画鋲と紙の上の仕掛け）と、
        // 紙へ寄せる道すじで通り抜けてはいけない固い物
        void BuildSwitchLists()
        {
            land2D.Clear();
            land2D.AddRange(data.solids);
            gimmicks.Solids(false, data.planeZ, land2D);
            hard3D.Clear();
            hard3D.AddRange(static3D);
            gimmicks.Solids(false, data.planeZ, hard3D);
            gimmicks.Solids(true, data.planeZ, hard3D);
        }

        void CarryOnLifts()
        {
            var p = player.box;
            foreach (var l in gimmicks.lifts)
            {
                if (l.dx == 0f && l.dy == 0f) continue;
                var b = l.Box3D;
                bool onTop = Mathf.Abs(p.y - (b.y + b.h)) < 0.14f &&
                             p.x + p.w > b.x && p.x < b.x + b.w && p.z + p.d > b.z && p.z < b.z + b.d;
                if (!onTop) continue;
                if (l.dx != 0f)
                {
                    scratch.Clear(); scratch.AddRange(static3D);
                    Collide.SweepAxis(p, 0, l.dx, scratch, false);   // 運ぶ先が壁なら手前で止める
                }
                p.y += l.dy;
            }
        }

        // 旗の棒に体が重なったら取る。棒の上を越えたときも取る。並びより前の旗は取らない
        void TakeFlags()
        {
            var pb = player.box;
            float cx0 = player.prev.x + pb.w / 2f, cx1 = pb.x + pb.w / 2f;
            for (int i = checkpoint + 1; i < data.checkpoints.Length; i++)
            {
                var c = data.checkpoints[i];
                bool touch = !(pb.x + pb.w < c.x - 0.25f || pb.x > c.x + 0.25f || pb.y > c.y + 2.6f || pb.y + pb.h < c.y);
                bool over = Mathf.Abs(cx1 - cx0) < 1.5f && (cx0 - c.x) * (cx1 - c.x) <= 0f && cx0 != cx1 &&
                            Mathf.Min(player.prev.y, pb.y) >= c.y - 0.05f;
                if (!touch && !over) continue;
                checkpoint = i;
                spawnPoint = new Vector2(c.x, c.y);
            }
        }

        void Die(string why)
        {
            deaths++;
            lastDeath = why;
            deadTimer = Tune.respawnSeconds;
        }

        // 画面の影を落とす先を探すための、今の 3D の足場（地形＋仕掛け）
        public List<Box> Solids3DForView()
        {
            scratch.Clear();
            scratch.AddRange(static3D);
            gimmicks.Solids(true, data.planeZ, scratch);
            return scratch;
        }
    }
}
