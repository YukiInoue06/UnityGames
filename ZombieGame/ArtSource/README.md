# 見た目の作り方

`Assets` の `Animations`、`Models`、`Textures`、`Materials`、`Main.unity`、`Human.prefab`、`StrongHuman.prefab`、`Gunner.prefab`、`Zombie.prefab` は、ここにあるスクリプトで作っている。Unityはこのフォルダを読まないので、ゲームを動かすだけなら必要ない。

## 作り直す

```bash
python3.13 -m venv venv && venv/bin/pip install -r requirements.txt
./build.sh            # 全部
./build.sh town unity # 配置だけ変えたとき
./build.sh motion unity # 動きだけ変えたとき
```

Blenderは `bpy` としてPythonに入るので、別にインストールしなくてよい。途中のファイルは `work/` にできる (Gitには入れない)。

**`unity.py` は `Main.unity` と、`Human.prefab`、`StrongHuman.prefab`、`Gunner.prefab`、`Zombie.prefab`、`Animations` の中身を丸ごと書き直す。** Unityエディタで変えた内容は消えるので、エディタで手を入れたあとは実行しないこと。

## ファイル

| ファイル | 内容 |
| --- | --- |
| `sdf.py` `paint.py` `bake.py` | 人物。形を彫る、色を塗る、軽いモデルにして色と凹凸を焼き付け、骨の重みを付ける |
| `rig.py` | 人の骨組み (23本) と、骨に合わせて皮膚が動く割合 |
| `mocap.py` | 人の動きの記録を読み、このゲームの体格に移し替える道具 |
| `weapon.py` | 人間が持つ武器 (バットと散弾銃) の形 |
| `fall.py` | 倒れる動き。力の抜けた体を、物理計算 (MuJoCo) で倒す |
| `clips.py` | **どの記録のどこを、どの動きに使うか。** くり返せる形にする、足のすべりを止める、武器を握らせる、もここでする。`Gun` で始まるものは、銃を両手で持った人間の動き |
| `anims.py` | 動きを、Unityのアニメーションクリップと Animator Controller に書き出す |
| `soft.py` | 車、ソファ、ベッド、岩、ゴミ袋 |
| `geo.py` `models.py` `parts.py` | 箱や筒で組む小物と家具、その素材 (木、塗装、金属、布など) |
| `leaf.py` | 木、茂み、草 |
| `tex.py` | 地面、壁、床の繰り返し模様 |
| `atlas.py` | 小物と家具を1枚の画像にまとめる |
| `layout.py` | **何をどこに置くか。** 当たり判定と、人間とゾンビの人数、最初の位置もここで決める。町は柵の内側が80m四方 |
| `town.py` | 町を1つに組み立て、空の光と照り返しを焼き付ける |
| `minimap.py` | 右上に出す地図の絵を、`layout.py` の配置から描く。画面と向きがそろうように、45度回してある |
| `unity.py` | Unityのファイルに書き出す。人間とゾンビの強さ、レベルの上がり方もここで決める |

## 動きを変えるとき

- 動きの切り替えは `Assets/Scripts/BodyAnimator.cs` が決める。`Animator Controller` には状態だけがあり、矢印 (Transition) はない。
- 攻撃の動きは、**ちょうど真ん中で当たる**ように作ってある。当たるまでの時間を `MeleeAttack` で変えても、見た目は自動で合う。
- 銃の動きは、**ちょうど真ん中で撃つ**ように作ってある。構える時間を `GunAttack` で変えても、見た目は自動で合う。
- 飛びつきの動きは、**1/3で飛び出し、2/3で着地する**ように作ってある。かがむ、飛ぶ、立ち直る時間を `LeapAttack` で変えても、見た目は自動で合う。
- 歩きと走りは、左足がいちばん前に出た時を先頭にそろえてある。そろえないと、混ぜたときに足がもつれる。

### 動きの記録の出典

The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.

BVH形式に変換されたもの (github.com/una-dinosauria/cmu-mocap) を使っている。記録そのものはリポジトリに入れず、`build.sh` が `work/cmu` に取ってくる。

## 物を動かすとき

光は位置ごとに焼き付けてあるので、Unityエディタで物を動かすと、見た目は動かず当たり判定だけが動く。`layout.py` の位置を変えて `./build.sh town unity` を実行する。右上の地図も、このとき描き直される。人物、太陽の光、影は実行時に計算しているので、この制限はない。
