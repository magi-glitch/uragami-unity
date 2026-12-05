using System;

namespace Uragami
{
    // 当たり判定の箱。「いちばん小さい角 (x, y, z) ＋ 大きさ (w, h, d)」で表す（HTML 版と同じ）。
    // 座標は HTML 版のまま：y が上、z は紙が 0 で手前（部屋の側）が +。
    [Serializable]
    public class Box
    {
        public float x, y, z, w, h, d;
        public string kind;   // "solid"（地形）・"spike"（描かれたトゲ）・"pin"（裏から刺さった画鋲）

        public Box() { }

        public Box(float x, float y, float z, float w, float h, float d, string kind = "solid")
        {
            this.x = x; this.y = y; this.z = z;
            this.w = w; this.h = h; this.d = d;
            this.kind = kind;
        }

        public float CenterX => x + w / 2f;
        public float CenterY => y + h / 2f;
        public float CenterZ => z + d / 2f;

        public Box Clone() => new Box(x, y, z, w, h, d, kind);
    }
}
