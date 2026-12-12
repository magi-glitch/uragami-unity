using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Uragami
{
    // Windows 版の書き出し（Claude と作成）。撮影（CaptureRunner）にも使う。
    // 上のメニュー「ウラガミ → Windows 版を書き出す」か、batchmode の -executeMethod Uragami.CaptureBuild.Build で動く
    public static class CaptureBuild
    {
        const string MatDir = "Assets/Game/Resources/Materials";

        [MenuItem("ウラガミ/Windows 版を書き出す")]
        public static void Build()
        {
            KeepShaders();
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = "Builds/Windows/Uragami.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var r = BuildPipeline.BuildPlayer(opt);
            Debug.Log("書き出しの結果: " + r.summary.result + "  大きさ " + r.summary.totalSize);
            if (r.summary.result != BuildResult.Succeeded) throw new System.Exception("書き出しに失敗しました");
        }

        // 色の材質はゲームの中で Shader.Find で作るため、書き出しのときにシェーダーが外されてしまう。
        // 同じシェーダーを使う材質を Resources に 1 つずつ置いて、書き出しに必ず入るようにする（不透明と半透明）
        static void KeepShaders()
        {
            Directory.CreateDirectory(MatDir);
            Save("UnlitOpaque", Paint.Get(Color.white));
            Save("UnlitTransparent", Paint.Get(new Color(1f, 1f, 1f, 0.5f), transparent: true));
            AssetDatabase.SaveAssets();
        }

        static void Save(string name, Material source)
        {
            string path = MatDir + "/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            AssetDatabase.CreateAsset(new Material(source), path);
        }
    }
}
