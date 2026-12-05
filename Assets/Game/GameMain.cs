using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Uragami
{
    // ゲームの入口。中身の計算は GameSim に任せ、ここは「時間を 1/60 秒ずつ進める」「画面に出す」「面を切り替える」だけ。
    // 場面の名前が "Game" のときだけ、自分を作って動き出す（場面は空でよい）
    public class GameMain : MonoBehaviour
    {
        static readonly string[] Stages = { "1-1", "1-2", "1-3" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name != "Game") return;
            if (FindAnyObjectByType<GameMain>() != null) return;
            new GameObject("ウラガミ").AddComponent<GameMain>();
        }

        int stageIndex;
        GameSim sim;
        LevelView levelView;
        GimmickView gimmickView;
        CameraRig camRig;
        PlayerView playerView;
        readonly GameInput input = new GameInput();
        float acc;              // まだ進めていない時間
        float goalTimer;
        int shownCheckpoint = -2;

        void Start()
        {
            camRig = new CameraRig();
            playerView = new PlayerView();
            LoadStage(0);
        }

        void LoadStage(int index)
        {
            stageIndex = (index % Stages.Length + Stages.Length) % Stages.Length;
            levelView?.Destroy();
            gimmickView?.Destroy();
            var data = LevelData.Load(Stages[stageIndex]);
            if (data == null) { sim = null; return; }
            sim = new GameSim(data);
            levelView = new LevelView(data, sim.fallY);
            gimmickView = new GimmickView(sim.gimmicks, data.planeZ);
            goalTimer = 2.5f;
            shownCheckpoint = -2;
            camRig.Snap();
        }

        void Update()
        {
            if (sim == null) return;
            input.Poll();
            DebugKeys();

            acc = Mathf.Min(acc + Time.deltaTime, 0.25f);   // 止まっていた直後にまとめて進みすぎない
            while (acc >= Tune.DT)
            {
                input.BeginStep();
                sim.Step(input);
                acc -= Tune.DT;
                if (sim.goaled)
                {
                    goalTimer -= Tune.DT;
                    if (goalTimer <= 0f) { LoadStage(stageIndex + 1); return; }
                }
            }

            // 画面：1 コマ前と今の位置の間を補間して出す（画面の更新が 60 回/秒でなくても滑らかに）
            var p = sim.player;
            var pos = Vector3.Lerp(p.prev, new Vector3(p.box.x, p.box.y, p.box.z), acc / Tune.DT);
            float t = sim.dim.T;
            levelView.SetDimension(t);
            if (shownCheckpoint != sim.checkpoint) { shownCheckpoint = sim.checkpoint; levelView.SetCheckpoint(sim.checkpoint); }
            gimmickView.Sync(t);
            playerView.SetVisible(!sim.Dead);
            playerView.Sync(pos, p, t, sim.Solids3DForView(), Time.deltaTime);
            camRig.Follow(p, pos, t, Time.deltaTime);
        }

        // 確認用：1〜3 で面を選ぶ
        void DebugKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.digit1Key.wasPressedThisFrame) LoadStage(0);
            if (k.digit2Key.wasPressedThisFrame) LoadStage(1);
            if (k.digit3Key.wasPressedThisFrame) LoadStage(2);
        }

        GUIStyle style, big, toast;

        void OnGUI()
        {
            if (sim == null) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 22 };
                style.normal.textColor = Paint.Ink;
                big = new GUIStyle(style) { fontSize = 56, alignment = TextAnchor.MiddleCenter };
                toast = new GUIStyle(style) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                toast.normal.textColor = Paint.Pin;
            }
            GUI.Label(new Rect(20, 14, 1200, 34),
                "面 " + Stages[stageIndex] + "　タイム " + sim.clock.ToString("0.00") + " 秒　やられた " + sim.deaths + " 回　" + (sim.dim.Is3D ? "3D" : "2D"), style);
            GUI.Label(new Rect(20, 44, 1400, 34),
                "移動 A/D（3D は W/S も）・ジャンプ Space・ダッシュ Shift・2D⇄3D K　（確認用：1〜3 で面を選ぶ）", style);
            var fb = sim.dim.feedback;
            if (fb != null)
            {
                string msg = fb == "pinned" ? "画鋲で留められている — めくれない"
                           : fb == "snapback" ? "画鋲に引き戻された"
                           : "めくれない";
                GUI.Label(new Rect(0, Screen.height * 0.72f, Screen.width, 50), msg, toast);
            }
            if (sim.goaled)
                GUI.Label(new Rect(0, Screen.height / 2f - 60, Screen.width, 120), "ゴール！　" + sim.clock.ToString("0.00") + " 秒", big);
        }
    }
}
