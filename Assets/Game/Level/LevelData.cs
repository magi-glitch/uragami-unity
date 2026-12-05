using System;
using UnityEngine;

namespace Uragami
{
    // 面のデータ。HTML 版の levels/*.json をそのまま読む（Resources/Levels/ に写してある）。
    // 項目の名前は JSON と同じにしてある（JsonUtility は名前で読むため）。
    [Serializable] public class LvPoint { public float x, y; }
    [Serializable] public class LvRect { public float x, y, w, h; }
    [Serializable] public class LvZone { public float x; public string name; }
    [Serializable] public class LvNote { public float x, y, size; public string text; }
    [Serializable] public class LvTear { public float x0, x1; }                       // 紙の破れ目（2D では越えられない）
    [Serializable] public class LvTimedSpike { public float x, y, w, h, period, phase, outRatio; }   // 時間で出る描かれたトゲ
    [Serializable] public class LvTimedPin { public float x, y, period, phase, outRatio; }          // 時間で出る裏の画鋲
    [Serializable] public class LvLift { public float x0, x1, y0, y1, w, h, z, d, speed; }          // 往復する足場（部屋の側）
    [Serializable] public class LvCrumble { public float x, y, w, h, delay, respawn; }              // 乗ると破れる紙
    [Serializable] public class LvSpring { public float x, y, w, h, power, z; }                    // 紙のバネ
    [Serializable] public class LvBall { public float x0, x1, y, z, r, speed, interval, delay; }    // 転がる鉄球

    [Serializable]
    public class LevelData
    {
        public float planeZ;
        public LvPoint spawn;
        public LvRect goal;
        public Box[] solids;
        public LvZone[] zones;
        public LvNote[] notes;
        public LvPoint[] checkpoints;
        public LvTear[] tears;
        public LvRect[] pinnedSheets;    // 四隅を画鋲で留めた紙（2D から動けない）
        public Box[] hiddens;            // 隠れたブロック
        public LvTimedSpike[] timedSpikes;
        public LvTimedPin[] timedPins;
        public LvLift[] lifts;
        public LvCrumble[] crumbles;
        public LvSpring[] springs;
        public LvBall[] balls;

        public static LevelData Load(string stage)
        {
            var text = Resources.Load<TextAsset>("Levels/" + stage);
            if (text == null)
            {
                Debug.LogError("[ウラガミ] 面のデータが見つかりません: Resources/Levels/" + stage + ".json");
                return null;
            }
            var data = JsonUtility.FromJson<LevelData>(text.text);
            if (data.solids == null) data.solids = new Box[0];
            if (data.checkpoints == null) data.checkpoints = new LvPoint[0];
            return data;
        }
    }
}
