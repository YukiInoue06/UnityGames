# 見た目の作り方

`Assets` の `Models`、`Textures`、`Materials`、`Main.unity`、`Human.prefab`、`Zombie.prefab` は、ここにあるスクリプトで作っている。Unityはこのフォルダを読まないので、ゲームを動かすだけなら必要ない。

## 作り直す

```bash
python3.13 -m venv venv && venv/bin/pip install -r requirements.txt
./build.sh            # 全部
./build.sh town unity # 配置だけ変えたとき
```

Blenderは `bpy` としてPythonに入るので、別にインストールしなくてよい。途中のファイルは `work/` にできる (Gitには入れない)。

**`unity.py` は `Main.unity` と、`Human.prefab`、`Zombie.prefab` を丸ごと書き直す。** Unityエディタで変えた内容は消えるので、エディタで手を入れたあとは実行しないこと。

## ファイル

| ファイル | 内容 |
| --- | --- |
| `sdf.py` `paint.py` `bake.py` | 人物。形を彫る、色を塗る、軽いモデルにして色と凹凸を焼き付け、骨の重みを付ける |
| `soft.py` | 車、ソファ、ベッド、岩、ゴミ袋 |
| `geo.py` `models.py` `parts.py` | 箱や筒で組む小物と家具、その素材 (木、塗装、金属、布など) |
| `leaf.py` | 木、茂み、草 |
| `tex.py` | 地面、壁、床の繰り返し模様 |
| `atlas.py` | 小物と家具を1枚の画像にまとめる |
| `layout.py` | **何をどこに置くか。** 当たり判定もここで決める |
| `town.py` | 町を1つに組み立て、空の光と照り返しを焼き付ける |
| `unity.py` | Unityのファイルに書き出す。人間とゾンビの人数、位置、強さもここで決める |

## 物を動かすとき

光は位置ごとに焼き付けてあるので、Unityエディタで物を動かすと、見た目は動かず当たり判定だけが動く。`layout.py` の位置を変えて `./build.sh town unity` を実行する。人物、太陽の光、影は実行時に計算しているので、この制限はない。
