using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Uragami
{
    // 撮影用（Claude と作成）：HTML 版で記録した入力（Tools/ReplayCheck/rec11〜13.json）で 1 面を自動で遊び、
    // 1 コマずつ画面を JPG で保存する。動画と写真はここで保存した絵から作る。
    // 使い方：Uragami.exe -capture 1-1 -rec rec11.json -out 出力のフォルダ [-every 2] [-nohud]
    //   -nohud なら上の文字（面・タイム・ゴール）を出さない（動画の編集で文字を後から入れる時）
    //   -every 2 なら 2 コマに 1 枚だけ保存する（30 コマ/秒の動画になる）
    // ふだんの起動（-capture が無い時）は何もしない
    public class CaptureRunner : MonoBehaviour
    {
        public static bool Active => Arg("-capture") != null;

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Active) return;
            new GameObject("撮影").AddComponent<CaptureRunner>();
        }

        // 記録の 1 コマぶんの入力（ReplayCheck の RecInput と同じ読み方）
        class RecInput : IGameInput
        {
            public int down, pressed;
            public string[] bt;
            bool D(string b) => (down & (1 << Array.IndexOf(bt, b))) != 0;
            bool Pr(string b) => (pressed & (1 << Array.IndexOf(bt, b))) != 0;
            public bool JumpPressed => Pr("jump");
            public bool SwitchPressed => Pr("switch");
            public bool HammerPressed => Pr("hammer");
            public float MoveX => (D("right") ? 1 : 0) - (D("left") ? 1 : 0);
            public float MoveZ => (D("down") ? 1 : 0) - (D("up") ? 1 : 0);
            public bool JumpHeld => D("jump");
            public bool DashHeld => D("dash");
            public bool DownHeld => D("down");
        }

        struct RecFrame { public int down, pressed, yaw; }

        string stage, outDir;
        int every = 1;
        readonly List<RecFrame> rec = new List<RecFrame>();
        readonly RecInput input = new RecInput();
        GameSim sim;
        LevelView levelView;
        GimmickView gimmickView;
        CameraRig camRig;
        PlayerView playerView;
        StreamWriter log;
        int step, frame, tail, shownCheckpoint = -2;

        void Start()
        {
            Application.runInBackground = true;     // 窓の裏に回っても止めない
            QualitySettings.vSyncCount = 0;
            Time.captureFramerate = 60;            // 1 回の Update をちょうど 1/60 秒として進める

            stage = Arg("-capture");
            outDir = Arg("-out") ?? "capture_" + stage;
            int.TryParse(Arg("-every") ?? "1", out every);
            every = Mathf.Max(1, every);
            Directory.CreateDirectory(outDir);
            ReadRec(Arg("-rec"));

            camRig = new CameraRig();
            playerView = new PlayerView();
            var data = LevelData.Load(stage);
            sim = new GameSim(data);
            levelView = new LevelView(data, sim.fallY);
            gimmickView = new GimmickView(sim.gimmicks, data.planeZ);
            camRig.Snap();

            log = new StreamWriter(Path.Combine(outDir, "state.csv"));
            log.WriteLine("frame,saved,step,is3D,t,x,y,z,deaths,dead,goaled,clock");
        }

        // {"bt":[名前...],"rec":[[押している,押した瞬間,視点,x,y,z,3D,やられた回数], ...]}
        void ReadRec(string path)
        {
            string text = File.ReadAllText(path);
            var bt = new List<string>();
            var btPart = Regex.Match(text, "\"bt\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline).Groups[1].Value;
            foreach (Match m in Regex.Matches(btPart, "\"([^\"]*)\"")) bt.Add(m.Groups[1].Value);
            input.bt = bt.ToArray();
            int start = text.IndexOf("\"rec\"", StringComparison.Ordinal);
            foreach (Match m in Regex.Matches(text.Substring(start), "\\[([^\\[\\]]*)\\]"))
            {
                var v = m.Groups[1].Value.Split(',');
                rec.Add(new RecFrame
                {
                    down = int.Parse(v[0], CultureInfo.InvariantCulture),
                    pressed = int.Parse(v[1], CultureInfo.InvariantCulture),
                    yaw = int.Parse(v[2], CultureInfo.InvariantCulture),
                });
            }
        }

        void Update()
        {
            if (sim == null) return;
            if (step < rec.Count && !sim.goaled)
            {
                var r = rec[step];
                input.down = r.down; input.pressed = r.pressed;
                Tune.tpYaw = r.yaw == 1 ? -70f : 0f;
                sim.Step(input);
                step++;
            }
            else tail++;

            // 画面：記録どおりに 1 コマずつ進めるので、補間はせず今の位置で出す
            var p = sim.player;
            var pos = new Vector3(p.box.x, p.box.y, p.box.z);
            float t = sim.dim.T;
            levelView.SetDimension(t);
            if (shownCheckpoint != sim.checkpoint) { shownCheckpoint = sim.checkpoint; levelView.SetCheckpoint(sim.checkpoint); }
            gimmickView.Sync(t);
            playerView.SetVisible(!sim.Dead);
            playerView.Sync(pos, p, t, sim.Solids3DForView(), Tune.DT);
            // 記録には HTML 版の視点の切り替え（真横の 3D）も入っている。動きはそのまま再現し、
            // 写すカメラだけは Unity 版の普段の向き（斜め後ろの上）にそろえる
            float keepYaw = Tune.tpYaw;
            Tune.tpYaw = -70f;
            camRig.Follow(p, pos, t, Tune.DT);
            Tune.tpYaw = keepYaw;

            bool save = frame % every == 0;
            log.WriteLine(string.Join(",", frame, save ? 1 : 0, step, sim.dim.Is3D ? 1 : 0, t.ToString("0.000", CultureInfo.InvariantCulture),
                p.box.x.ToString("0.000", CultureInfo.InvariantCulture), p.box.y.ToString("0.000", CultureInfo.InvariantCulture),
                p.box.z.ToString("0.000", CultureInfo.InvariantCulture), sim.deaths, sim.Dead ? 1 : 0, sim.goaled ? 1 : 0,
                sim.clock.ToString("0.00", CultureInfo.InvariantCulture)));
            if (save) StartCoroutine(Grab(frame / every));
            frame++;

            if (tail > 150)   // ゴールしてから 2.5 秒で終わる
            {
                log.Close();
                Application.Quit();
            }
        }

        IEnumerator Grab(int index)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, index.ToString("00000") + ".jpg"), tex.EncodeToJPG(92));
            Destroy(tex);
        }

        GUIStyle style, big;

        void OnGUI()
        {
            if (sim == null || Array.IndexOf(Environment.GetCommandLineArgs(), "-nohud") >= 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 30 };
                style.normal.textColor = Paint.Ink;
                big = new GUIStyle(style) { fontSize = Screen.height / 12, alignment = TextAnchor.MiddleCenter };
            }
            GUI.Label(new Rect(Screen.height * 0.03f, Screen.height * 0.02f, Screen.width, Screen.height * 0.06f),
                "面 " + stage + "　タイム " + sim.clock.ToString("0.00") + " 秒　" + (sim.dim.Is3D ? "3D" : "2D"), style);
            GameMain.DrawStamina(sim.player, Screen.height * 0.03f, Screen.height * 0.09f, style);   // スタミナのゲージ（遊ぶ版と同じ物）
            if (sim.goaled)
                GUI.Label(new Rect(0, Screen.height / 2f - Screen.height * 0.08f, Screen.width, Screen.height * 0.16f),
                    "ゴール！　" + sim.clock.ToString("0.00") + " 秒", big);
        }
    }
}
