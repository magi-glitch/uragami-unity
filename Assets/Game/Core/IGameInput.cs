namespace Uragami
{
    // ゲームが読む入力。キーボードとパッドからは GameInput が作る。
    // 確かめのテストでは、決めた順に押す偽の入力を差し込める
    public interface IGameInput
    {
        bool JumpPressed { get; }     // その 1 コマで押した瞬間
        bool SwitchPressed { get; }
        bool HammerPressed { get; }
        float MoveX { get; }          // 右が +1
        float MoveZ { get; }          // 手前（部屋の側）が +1、奥が -1
        bool JumpHeld { get; }
        bool DashHeld { get; }
        bool DownHeld { get; }
    }
}
