using UnityEngine;

namespace Uragami
{
    // カメラ（HTML 版の src/camera.js を移した）。
    // 2D は画角 4°のとても望遠のカメラを遠くに置き、ほぼ真横から見た平らな絵にする。
    // 3D へ切り替えるときは、画角を 4°→50°へ広げながら、写る高さが変わらない距離
    //   距離 = 写す高さ ÷ (2 × tan(画角 ÷ 2))
    // へ毎コマ寄せる。プレイヤーの大きさは変わらないまま、奥行きだけが立ち上がって見える。
    // 同時に、真横から「斜め後ろの上」へ回り込む（三人称）。
    public class CameraRig
    {
        public readonly Camera cam;
        Vector3 focus;          // 画面の真ん中に来る点（シミュレーションの座標）
        float lead;             // 進む向きへの先読み
        float groundY;          // 最後に立っていた高さ（跳ぶたびに画面を上下に揺らさない）
        float height;           // 写す高さ
        bool first = true;

        public CameraRig()
        {
            var go = new GameObject("カメラ");
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Paint.PaperBg;
            go.tag = "MainCamera";
        }

        // t：0 = 2D、1 = 3D。drawPos は補間したプレイヤーの角の位置
        public void Follow(PlayerMotor p, Vector3 drawPos, float t, float dt)
        {
            float px = drawPos.x + p.box.w / 2f;
            float py = drawPos.y + p.box.h / 2f;
            float pz = drawPos.z + p.box.d / 2f;
            dt = Mathf.Max(dt, 1e-4f);

            // 進む向きへ先読みする。向きを変えたときに画面が左右に振れないよう、ゆっくり寄せる
            float vx = p.vel.x / Mathf.Max(Tune.runMax, 0.001f);
            float wantLead = Tune.camLookAhead * Mathf.Clamp(vx, -1.4f, 1.4f);
            if (first) lead = wantLead; else lead += (wantLead - lead) * Mathf.Min(1f, dt * 1.6f);

            // 高さ：立っている間はその高さを見て、宙にいる間は最後に立った高さを見続ける。
            // ふつうのジャンプより上へ行った分と、立っていた所より下へ落ちた分だけ追う
            float standY = py + 0.6f;
            if (first || p.grounded) groundY = standY;
            float fy = p.grounded ? standY : Mathf.Min(Mathf.Max(groundY, standY - 3.8f), standY + 0.8f);
            var want = new Vector3(px + lead, fy, t > 0.001f ? pz : 0f);

            // 速いほど少し広く写す（速さが体に伝わる）
            float spd = Mathf.Min(1.4f, new Vector2(p.vel.x, p.vel.z).magnitude / Mathf.Max(Tune.runMax, 0.001f));
            float wantH = Tune.viewHeight * (1f + 0.10f * spd);
            if (first) height = wantH; else height += (wantH - height) * Mathf.Min(1f, dt * 1.2f);

            if (first) { focus = want; first = false; }
            // 1/60 秒あたり camLerp だけ寄せる（画面の更新の速さが変わっても同じ寄り方になるよう指数で直す）。縦は少し緩く
            float k = 1f - Mathf.Pow(1f - Tune.camLerp, dt * 60f);
            float ky = 1f - Mathf.Pow(1f - Tune.camLerp * 0.6f, dt * 60f);
            focus.x += (want.x - focus.x) * k;
            focus.z += (want.z - focus.z) * k;
            focus.y += (want.y - focus.y) * ky;

            float fov = Mathf.Lerp(Tune.fov2D, Tune.fov3D, t);
            float yaw = Mathf.Lerp(0f, Tune.tpYaw, t) * Mathf.Deg2Rad;
            float pitch = Mathf.Lerp(0f, Tune.tpPitch, t) * Mathf.Deg2Rad;
            float dist = height / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));

            // カメラの置き場所 = 見る点 + 向き × 距離（向きはシミュレーションの座標。手前の部屋の側が +z）
            var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            var pos = focus + dir * dist;

            cam.fieldOfView = fov;
            // 画角が狭いときは、写す前後の範囲を見る点のまわりに絞らないと、奥行きの精度が足りなくなる
            cam.nearClipPlane = Mathf.Max(0.1f, dist - 60f);
            cam.farClipPlane = dist + 120f;
            cam.transform.position = Paint.ToWorld(pos.x, pos.y, pos.z);
            cam.transform.LookAt(Paint.ToWorld(focus.x, focus.y, focus.z));
        }

        public void Snap() { first = true; }
    }
}
