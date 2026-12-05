# Assets/Game（保険の版・Claude と作成）

2026-11-23 の方針（折衷案）で、Claude が先に組む Unity 版。1-1〜1-3 を遊べるところまで作る。
本人の練習は `Assets/Scripts/` に分けて置く。

## 開き方

Unity の上のメニュー **ウラガミ → ゲームの場面を開く** → ▶。
（`Assets/Scenes/Game.unity` が無ければ作る。場面は空で、起動時にコードがすべて組み立てる）

## 操作

| 操作 | キーボード | パッド |
|---|---|---|
| 移動 | A / D（←→）。3D では W / S（↑↓）で奥と手前も | 左スティック・十字 |
| ジャンプ | Space（押す長さで高さが変わる） | A（下のボタン） |
| ダッシュ | Shift か L を押している間 | RT / LT |
| 2D⇄3D | K | RB / B |
| 面を選ぶ（確認用） | 1 / 2 / 3 | |

## 中身

| ファイル | 役目 | 本人が書き直す順 |
|---|---|---|
| `Core/Tune.cs` | 調整の数値（HTML 版の config.js と同じ） | |
| `Core/Box.cs`・`Core/Collide.cs` | 自作の箱の当たり判定 | ② |
| `Core/PlayerMotor.cs` | プレイヤーの動き | ① |
| `Core/Dimension.cs` | 2D⇄3D の切り替え（3D から紙へ戻る場所の決め方） | ③ |
| `Core/IGameInput.cs`・`Core/GameInput.cs` | キーボードとパッドを 1 つの入力にまとめる | |
| `Level/LevelData.cs` | 面のデータ（HTML 版の levels/*.json をそのまま読む） | |
| `Level/Gimmicks.cs` | 仕掛け（破れる紙・バネ・出入りする画鋲とトゲ・動く棚・隠しブロック・鉄球） | |
| `GameSim.cs` | ゲームの中身の計算（1 コマの順番）。画面には出さない | |
| `GameMain.cs` | 入口（時間を 1/60 秒ずつ進める・画面に出す・面を切り替える） | |
| `View/CameraRig.cs` | カメラ（2D は真横、3D は斜め後ろの上。切り替えは画角と距離を一緒に変える） | ④ |
| `View/Paint.cs`・`LevelView.cs`・`GimmickView.cs`・`PlayerView.cs` | 画面に出す（地形と仕掛けは仮の箱の絵） | |
| `View/Stickman.cs` | 棒人間（HTML 版の pose.js・stickman.js。手描きの参照動画から起こしたポーズ・足を滑らせない IK・ダッシュの残像） | |
| `Editor/UragamiMenu.cs` | 上のメニュー | |

**書き直す部品（①〜④）は、書き直しが終わるまで中を開かない。** 穴埋めの骨組みから書く。

## 座標

シミュレーションは HTML 版と同じ座標（1 = 1 タイル = 身長の半分、y が上、z は紙が 0 で手前の部屋が +）のまま動かす。
Unity の画面に出すときだけ `(x, y, -z)` に直す（Unity のカメラは +z を向くため）。

## 確かめ方（Unity を開かずに）

`Tools/ReplayCheck/`：HTML 版の自動操作で 1-1〜1-3 をゴールまで遊んだときの入力を、`GameSim` に同じ順で入れる。
2026-11-23 の結果：3 面ともやられずにゴール。HTML 版との位置のずれは最大 0.2 タイル（1-2 で壁に当たって止まる瞬間）。

```
cd Tools/ReplayCheck
dotnet run -- 1-2 rec12.json
```

## まだ無いもの

手ほどきの紙・タイトル・音・演出（切り替えの紙がめくれる絵・やられたときの絵）。
