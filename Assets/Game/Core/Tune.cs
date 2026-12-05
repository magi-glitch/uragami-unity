namespace Uragami
{
    // 調整の数値。HTML 版の src/config.js の P と D をそのまま移した。
    // 単位：長さはタイル（1 タイル = キャラの身長の半分）、時間は秒、F はコマ（1/60 秒）。
    public static class Tune
    {
        public const float FPS = 60f;
        public const float DT = 1f / FPS;
        public const float PX = 1f / 32f;          // 企画書が「px」で語る補正量の基準。当たり判定はこの刻みで進める

        public const float PlayerW = 0.8f;
        public const float PlayerH = 2.0f;

        // --- 走り ---
        public static float runMax = 9f;           // タイル/秒
        public static float accelFrames = 6f;     // 0→最高速にかかるコマ
        public static float stopFrames = 3f;       // 最高速→0 にかかるコマ
        public static float turnMul = 1.6f;        // 反対へ入れたときの加速の倍率
        public static float airControl = 0.8f;     // 空中の加速 = 地上の加速 × これ

        // --- ジャンプ ---
        public static float jumpHeight = 3.5f;     // タイル
        public static float apexTime = 0.3f;      // 頂点までの秒数
        public static float jumpCutMul = 0.4f;     // ボタンを離した瞬間に上昇の速さをこの割合へ
        public static float apexHangSpeed = 1.5f;  // 上下の速さがこれ未満なら「頂点付近」
        public static float apexHangMul = 0.55f;   // 頂点付近の重力の倍率（ふわっと止まる）
        public static float fallGravityMul = 1.0f;
        public static float fastFallMul = 1.3f;    // 下を入れて落ちるときの重力の倍率
        public static float terminalMul = 1.6f;    // 落ちる速さの上限 = ジャンプの初速 × これ

        // --- ダッシュとスタミナ ---
        public static float sprintMul = 1.60f;
        public static float tiredMul = 0.62f;
        public static float staminaMax = 100f;
        public static float staminaDrain = 32f;
        public static float staminaRecover = 20f;
        public static float staminaTiredRecover = 13f;
        public static float staminaRecoverTo = 38f;
        public static float overspeedDecay = 26f;  // ダッシュをやめたあと最高速まで落ちる勢い（タイル/秒^2）

        // --- 猶予と先行入力（コマ） ---
        public static int coyoteFrames = 6;
        public static int bufferJump = 8;
        public static int bufferSwitch = 4;

        // --- 補正（px） ---
        public static int cornerNudgePx = 4;       // 頭が天井の角に当たったとき横へずらして通す上限
        public static int ledgeSnapPx = 2;         // 足場の縁をかすめて落ちるのを救う

        // --- 3D ---
        public static float run3DMul = 0.8f;
        public static float zBack = -0.5f;         // 紙より奥へは行けない
        public static float zSnapTime = 0.1f;

        // --- 切り替え（コマ） ---
        public static int switchFrames = 24;
        public static int switchCooldown = 12;
        public static int invulnFrames = 6;
        public static int switchCoyote = 6;

        // --- 判定 ---
        public static float hitboxScale = 0.7f;    // やられる判定は見た目の 70%

        // --- カメラ ---
        public static float fov2D = 4f;
        public static float fov3D = 50f;
        public static float viewHeight = 15f;      // 2D の画面に収める高さ（タイル）
        public static float camLerp = 0.14f;
        public static float camLookAhead = 2.6f;
        public static float tpYaw = -70f;          // 3D の横回り（-90 で真後ろ）。3D の入力の向きもこれに合わせる
        public static float tpPitch = 40f;         // 3D の見下ろし

        // --- 演出 ---
        public static float respawnSeconds = 0.6f;

        // ---- 上の数から決まる値 ----
        public static float Accel => runMax / (accelFrames / FPS);
        public static float Decel => runMax / (stopFrames / FPS);
        public static float JumpSpeed => (2f * jumpHeight) / apexTime;
        public static float Gravity => (2f * jumpHeight) / (apexTime * apexTime);
        public static float Terminal => JumpSpeed * terminalMul;
    }
}
