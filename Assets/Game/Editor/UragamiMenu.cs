using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Uragami.EditorTools
{
    // Unity の上のメニューに「ウラガミ」を足す。
    // ゲームの場面（Assets/Scenes/Game.unity）は空でよい。無ければ作り、書き出しの一覧にも入れる。
    public static class UragamiMenu
    {
        const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("ウラガミ/ゲームの場面を開く")]
        static void OpenGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!System.IO.File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else
            {
                EditorSceneManager.OpenScene(ScenePath);
            }
            AddToBuild();
        }

        // 書き出し（Web 版・Windows 版）の最初の場面にする
        static void AddToBuild()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
