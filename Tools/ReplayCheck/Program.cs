// 確かめの道具：HTML 版の自動操作（uragami/tools/autorun.js の route11〜13）で遊んだときの入力と位置（rec11〜13.json）を、
// Unity 版の GameSim に同じ順で入れ、位置のずれ・やられた回数・ゴールできたかを出す。Unity を開かずに動く。
//   dotnet run -- 1-1 rec11.json   （このフォルダで）
// DUMP=開始-終わり を付けると、その範囲のコマの位置を並べて出す
// HTML 版で記録した入力（1 コマごと）を Unity 版の GameSim に入れ、プレイヤーの位置を比べる
using System;
using System.IO;
using System.Text.Json;
using Uragami;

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

static class Program
{
    static int Main(string[] args)
    {
        string stage = args[0], recPath = args[1];
        var opt = new JsonSerializerOptions { IncludeFields = true };
        var data = JsonSerializer.Deserialize<LevelData>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Assets", "Game", "Resources", "Levels", stage + ".json")), opt);
        if (data.checkpoints == null) data.checkpoints = new LvPoint[0];
        using var doc = JsonDocument.Parse(File.ReadAllText(recPath));
        var bt = doc.RootElement.GetProperty("bt").EnumerateArray();
        var btArr = new System.Collections.Generic.List<string>();
        foreach (var b in bt) btArr.Add(b.GetString());
        var rec = doc.RootElement.GetProperty("rec");
        int n = rec.GetArrayLength();

        var sim = new GameSim(data);
        var inp = new RecInput { bt = btArr.ToArray() };
        float maxErr = 0; int firstBad = -1, worstAt = -1;
        int i = 0;
        float lastLift = 0;
        for (; i < n; i++)
        {
            var r = rec[i];
            float hx = r[3].GetSingle(), hy = r[4].GetSingle(), hz = r[5].GetSingle();
            int hm = r[6].GetInt32(), hd = r[7].GetInt32();
            var b = sim.player.box;
            float err = Math.Max(Math.Abs(b.x - hx), Math.Max(Math.Abs(b.y - hy), Math.Abs(b.z - hz)));
            if (err > maxErr) { maxErr = err; worstAt = i; }
            if (firstBad < 0 && (err > 0.02f || (sim.dim.Is3D ? 1 : 0) != hm && !sim.dim.Transitioning || sim.deaths != hd))
            {
                firstBad = i;
                Console.WriteLine($"最初のずれ コマ{i}: HTML x{hx:0.000} y{hy:0.000} z{hz:0.000} {(hm == 1 ? "3D" : "2D")} 死{hd}  /  Unity x{b.x:0.000} y{b.y:0.000} z{b.z:0.000} {(sim.dim.Is3D ? "3D" : "2D")} 死{sim.deaths} {sim.lastDeath}");
                for (int k = Math.Max(0, i - 3); k <= Math.Min(n - 1, i + 1); k++)
                    Console.WriteLine($"   rec[{k}] = {rec[k]}");
            }
            var dump = Environment.GetEnvironmentVariable("DUMP");
            if (dump != null)
                foreach (var seg in dump.Split(','))
                {
                    var ab = seg.Split('-');
                    if (i >= int.Parse(ab[0]) && i <= int.Parse(ab[1]))
                    {
                        string lifts = "";
                        foreach (var l in sim.gimmicks.lifts) if (Math.Abs(l.X - b.x) < 8) lifts += $" 棚x{l.X:0.000}y{l.Y:0.00}dx{l.dx:0.000}";
                        Console.WriteLine($"  {i}: U x{b.x:0.0000} y{b.y:0.0000} z{b.z:0.0000} g{sim.player.grounded} | H x{hx:0.0000} y{hy:0.0000}{lifts}");
                    }
                }
            if (Environment.GetEnvironmentVariable("FROZEN") != null && sim.gimmicks.lifts.Count > 0 && i < 900)
            {
                float lx = sim.gimmicks.lifts[0].X;
                if (i > 0 && Math.Abs(lx - lastLift) < 1e-6) Console.Write(i + ",");
                lastLift = lx;
            }
            if (sim.goaled) break;
            inp.down = r[0].GetInt32(); inp.pressed = r[1].GetInt32();
            Tune.tpYaw = r[2].GetInt32() == 1 ? -70f : 0f;
            sim.Step(inp);
        }
        Console.WriteLine($"{stage}: {i}/{n} コマ  ゴール={sim.goaled}  タイム={sim.clock:0.00}  やられた={sim.deaths}({sim.lastDeath})  最大のずれ={maxErr:0.0000}(コマ{worstAt})  最後 x{sim.player.box.x:0.00}");
        return sim.goaled ? 0 : 1;
    }
}
