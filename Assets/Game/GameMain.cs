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
            if (CaptureRunner.Active) return;   // 撮影のときは CaptureRunner が動かす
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

        // 確認用：1〜3 で面を選ぶ。Esc でゲームを終わる（書き出した版を全画面で遊ぶ時のため）
        void DebugKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame) Application.Quit();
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
            // 操作の案内：パッドがつながっていればパッドの案内を出す
            string help = Gamepad.current != null
                ? "移動 左スティック・ジャンプ A（×）・ダッシュ RT / LT・2D⇄3D RB か B（○）　　Esc で終わる"
                : "移動 A/D（3D は W/S も）・ジャンプ Space・ダッシュ Shift・2D⇄3D K　　Esc で終わる　（1〜3 で面を選ぶ）";
            GUI.Label(new Rect(20, 44, 1600, 34), help, style);
            DrawStamina(sim.player, 20, 84, style);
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

        // スタミナのゲージ（HTML 版と同じ見た目：墨の枠の中を灰色で満たす。ばてると赤くなり「ばて」と出る）
        //   撮影の部品（CaptureRunner）からも呼ぶので static にしてある
        static GUIStyle tiredStyle, smallStyle;
        internal static void DrawStamina(PlayerMotor p, float x, float y, GUIStyle style)
        {
            float ratio = Mathf.Clamp01(p.stamina / Tune.staminaMax);
            bool tired = p.exhausted;
            Color ink = Paint.Ink;
            Color red = new Color(0.784f, 0.208f, 0.165f);       // #c8352a
            Color fill = tired ? red : new Color(0.29f, 0.282f, 0.263f);   // #4a4843
            if (tiredStyle == null)
            {
                tiredStyle = new GUIStyle(style) { fontSize = 18, fontStyle = FontStyle.Bold };
                tiredStyle.normal.textColor = red;
            }
            if (smallStyle == null) smallStyle = new GUIStyle(style) { fontSize = 18 };
            GUI.Label(new Rect(x, y, 120, 26), "スタミナ", smallStyle);
            if (tired) GUI.Label(new Rect(x + 90, y, 80, 26), "ばて", tiredStyle);
            const float w = 260f, h = 16f, border = 2f;
            float by = y + 28;
            var old = GUI.color;
            GUI.color = tired ? red : ink;                                   // 枠
            GUI.DrawTexture(new Rect(x, by, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.992f, 0.988f, 0.969f);                    // 地（#fdfcf7）
            GUI.DrawTexture(new Rect(x + border, by + border, w - border * 2, h - border * 2), Texture2D.whiteTexture);
            GUI.color = fill;                                                 // 残り
            GUI.DrawTexture(new Rect(x + border, by + border, (w - border * 2) * ratio, h - border * 2), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
