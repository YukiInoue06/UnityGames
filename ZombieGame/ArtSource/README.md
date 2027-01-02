# 見た目と音の作り方

`Assets` の `Animations`、`Sounds`、`Music`、`Models`、`Textures`、`Materials`、`Main.unity`、`Human.prefab`、`StrongHuman.prefab`、`Gunner.prefab`、`Zombie.prefab`、`ZombieCharacters.asset` は、ここにあるスクリプトで作っている。Unityはこのフォルダを読まないので、ゲームを動かすだけなら必要ない。

## 作り直す

```bash
python3.13 -m venv venv && venv/bin/pip install -r requirements.txt
./build.sh            # 全部
./build.sh town unity # 配置だけ変えたとき
./build.sh motion unity # 動きだけ変えたとき
./build.sh sound unity # 効果音だけ変えたとき
./build.sh music unity # ロビーの曲だけ変えたとき
./build.sh title unity # タイトルのロゴだけ変えたとき
./build.sh font unity # 画面の言葉を変えたとき
```

Blenderは `bpy` としてPythonに入るので、別にインストールしなくてよい。効果音と曲を作るには `ffmpeg` も必要。途中のファイルは `work/` にできる (Gitには入れない)。

**`unity.py` は `Main.unity` と、`Human.prefab`、`StrongHuman.prefab`、`Gunner.prefab`、`Zombie.prefab`、`ZombieCharacters.asset`、`Animations` の中身を丸ごと書き直す。** Unityエディタで変えた内容は消えるので、エディタで手を入れたあとは実行しないこと。

## ファイル

| ファイル | 内容 |
| --- | --- |
| `sdf.py` `paint.py` `bake.py` | 人物。形を彫る、色を塗る、軽いモデルにして色と凹凸を焼き付け、骨の重みを付ける |
| `roles.py` | **ロビーで選べる5人のゾンビ** (消防士、警察官、サラリーマン、一般人A、一般人B) の、服と小物の形、色違い、模様 |
| `evolve.py` | **レベル3と6でのゾンビの進化。** 体を太らせ、骨、爪、角、光るこぶを生やす。5人に同じ物が生え、模様は1枚の画像を使い回す |
| `rig.py` | 人の骨組み (23本) と、骨に合わせて皮膚が動く割合 |
| `mocap.py` | 人の動きの記録を読み、このゲームの体格に移し替える道具 |
| `weapon.py` | 人間とゾンビが持つ武器 (バット、散弾銃、斧、拳銃) の形 |
| `items.py` | 町に落ちている物 (体力が戻る緑のビン、経験値になる脳みそ、攻撃力が上がる注射器、防御力が上がる盾) の形と、足元の光 |
| `fall.py` | 倒れる動き。力の抜けた体を、物理計算 (MuJoCo) で倒す |
| `clips.py` | **どの記録のどこを、どの動きに使うか。** くり返せる形にする、足のすべりを止める、武器を握らせる、もここでする。`Gun` で始まるものは、銃を両手で持った人間の動き |
| `anims.py` | 動きを、Unityのアニメーションクリップと Animator Controller に書き出す |
| `soft.py` | 車、ソファ、ベッド、岩、ゴミ袋 |
| `geo.py` `models.py` `parts.py` | 箱や筒で組む小物と家具、その素材 (木、塗装、金属、布など) |
| `leaf.py` | 木、茂み、草 |
| `tex.py` | 地面、壁、床の繰り返し模様 |
| `atlas.py` | 小物と家具を1枚の画像にまとめる |
| `layout.py` | **何をどこに置くか。** 当たり判定と、人間とゾンビの人数、最初の位置もここで決める。**家の中から始めた人間は、その家に立てこもり、外の人間は町を歩き回る。** 家の中で立つ場所は家具をよけて自動で選び、外の行き先は `WALKS` に並べ、道のまわりは自動で足す。町は柵の内側が160m四方で、`CORE` より内側が最初からある町、外側が後から広げた所 |
| `town.py` | 町を1つに組み立て、空の光と照り返しを焼き付ける |
| `minimap.py` | 右上に出す地図の絵を、`layout.py` の配置から描く。画面と向きがそろうように、45度回してある |
| `sounds.py` | 効果音。録音された素材を切り出して重ね、ない音は計算で作る。**どの音をどれだけの大きさで鳴らすか**もここで決める |
| `music.py` | ロビーの曲の楽譜と、録音された楽器の並べ方、響き。`music.sha256` は、使う録音の一覧 |
| `title.py` | タイトル画面と、ページの読み込み中に出すロゴ「Zombest」。書体は [Anton](https://github.com/googlefonts/AntonFont) (SIL Open Font License 1.1) |
| `font.py` | 画面に出す日本語の書体。[M PLUS 1p](https://github.com/google/fonts/tree/main/ofl/mplus1p) ExtraBold (SIL Open Font License 1.1) から、使う字だけを抜き出す |
| `unity.py` | Unityのファイルに書き出す。人間とゾンビの強さ、レベルの上がり方もここで決める。5人の名前、強さ、スキルは `CHARACTERS`、スキルの数値は `skillset`、ガスの予定は `GAS` |

## 画面の言葉を変えるとき

- 言葉は、全部 `Assets/Scripts/Words.cs` にある。1行に、英語と日本語を並べて書く。キャラクターの名前だけは、`unity.py` の `CHARACTERS` にある (英語が最初、日本語が最後)。
- 日本語の書体には、この2か所に出てくる漢字だけを入れて、ページを軽くしている。**言葉を変えたら `./build.sh font unity` を実行する。** 忘れると、新しい漢字が画面に出ない。
- 言語は、オプション画面で切り替える。まだ選んでいない人には、端末の言語が日本語なら日本語、それ以外なら英語で出る。
- オンラインの部屋に入れなかったわけは、英語の文で送り、受け取った側が自分の言語に直して出す。英語の文を変えると、古いページを開いている人とは通じなくなる。

## 体力と経験値のバーを変えるとき

- 絵は `Assets/Shaders/Bars.hlsl` が計算で描く。画像は使わない。体力は、縁の欠けた入れ物にたまった血、経験値は注射器。
- 動き (減った分が残る時間、レベルが上がったときに押し出す速さ、脈を打ち始める体力など) は `Assets/Scripts/StatusBars.cs` にある。

## キャラクターを変えるとき

- 強さは `unity.py` の `CHARACTERS` にある。プレイヤーも、ほかのゾンビも、同じ数字を使う。
- 倒すのに必要な攻撃の回数が1回変わるだけで、同じ腕前の1対1は、ほとんど必ず片方が勝つようになる。少しだけ変えるときも、釣り合いを確かめること。
- 増やすときは、`roles.py` に服と `LOOKS` (色違い。最初の1つは遊ぶ人が使い、残りはほかのゾンビが使うので、2つ以上)、`build.sh` の `people`、`unity.py` の `CHARACTERS` に足す。ロビーの画面は、人数に合わせて変わる。

## スキルを変えるとき

ゾンビは、キャラクターごとに違うスキルを1つ使える (Qキーか、スマホの小さいボタン)。ほかのゾンビも、同じものを使う。

| キャラクター | スキル | 内容 |
| --- | --- | --- |
| 消防士 | `Axe` 斧の暴走 | 5秒間、少し速く走りながら、ひとりでに斧を振り続ける。1振りで前にいる全員に当たる。その間は、受けるダメージが4割減る |
| 警察官 | `Pistol` 拳銃 | 遠くの1人を撃つ。弾は3発までたまり、1発ずつ戻る。壁は貫通しない |
| サラリーマン | `Cards` 名刺投げ | 5枚を扇の形に投げる。近いほど何枚も当たる |
| 一般人A | `Spit` 緑の弾 | 離れた1人に当たる |
| 一般人B | `Scream` 悲鳴 | まわりの全員が傷つき、1秒あまり動けなくなる。壁の裏には届かない |

- ロビーでスキルの行を押すと出る説明は、`Assets/Scripts/Words.cs` の `SpitDetail` など。威力、届く距離、待ち時間、秒数は、スキルの部品の値をそのまま出すので、文は直さなくてよい。
- だれがどれを使うかは `unity.py` の `CHARACTERS` の最後の列、威力や待ち時間は `skillset` にある。`p(a, b)` は、aがプレイヤー、bがほかのゾンビの数値。1発の威力は同じにして、ほかのゾンビだけ、よける時間ができるように、放つまで (`windup`) を長くしてある。
- どのスキルの動きも、`Assets/Scripts` の `Skill.cs` を受け継いで作る。種類を増やすときは、`SkillKind`、`SkillLook.cs` (名前、説明、ボタンの絵)、`clips.py` と `anims.py` の動き、`BodySounds.cs` の音、`unity.py` の `SKILLS` と `skillset` に足す。
- 手に持つ道具は、使っている間だけ手に出て、終わると体に掛けてある所へ戻る。掛ける場所は `unity.py` の `BACK` と `HOLSTER`。
- 気絶すると、その前に始めた攻撃やスキルは途切れる。続けて何度も気絶しないように、覚めてから3秒は効かない (`Health.cs`)。

## レベル、人間の強さ、進化を変えるとき

- 次のレベルに必要な経験値は `unity.py` の `LEVEL` の `goals` に、レベル1から順に並べてある。全部上がると最大レベル (今は6) になり、そこからは強くならない。人間を吸い取ると、経験値の代わりに体力が少し戻る (もらえるはずだった経験値の `Absorber` の `healRate` 倍)。
- 体力は、ひとりでには戻らない。戻るのは、レベルが上がったときに増える分と、緑のビンと、最大レベルで人間を吸い取ったときだけ。
- 人間の強さは `unity.py` の `PRE` の `Human`、`StrongHuman`、`Gunner`。どのゾンビ (レベル1) よりも体力が多い。
- 進化するレベルは `unity.py` の `EVOLVE`、体の大きさと形は `evolve.py` にある。変わるのは見た目だけで、強さはレベルで決まる。
- 形を変えたら `./build.sh unity` を実行する。5人の体から作るので、人物を作り直しても、進化した体は自動で合う。

## 敵ゾンビの手ごわさを変えるとき

- 体力と1発の強さは、プレイヤーと同じ (`CHARACTERS`)。手ごわさは、`unity.py` の `PRE` の `Zombie` にある、追う速さ (`chaseSpeed`)、殴る間隔 (`windup` と `duration`)、飛びつきとスキルの間隔 (`cooldown`) で決める。
- `huntDistance` より近くに見えたプレイヤーには、試合の進み具合にかかわらず向かってくる。敵ゾンビどうしは、`MatchPace` が決める距離まで近づかないと戦わない。
- 構えている時間 (`windup`、`crouch`) は、見てからよけられる長さを残しておく。追う速さは、プレイヤーが走る速さ (1秒に5m) より遅くしておく。全力で走れば振り切れる。

## 落ちている物を変えるとき

- 戻る体力、もらえる経験値、効いている秒数、1試合に置く数は `unity.py` の `ITEMS` にある。置く数は、町のどこかに置く数と、人間が守っている建物の中に置く数に分かれている。プレイヤーも、ほかのゾンビも、触れるだけで手に入る。人間は拾わない。
- 置いてよい場所は、`layout.py` の最後で自動で選ぶ (`ITEMS`)。歩いて行ける所だけで、どの家の中にも2か所ある。試合の始めに人間が立てこもっている家には4か所あり、別の表 (`GUARDED`) に入る。試合のたびに、この中からくじで選ぶ。守られた家には、どこにも同じ数だけ置く。オンラインの試合では、部屋の主が送る番号 (`MatchPlan.ItemSeed`) で、全員が同じ所に置く。
- 注射器と盾が効いている間に、攻撃力と、受けるダメージに掛ける値は `unity.py` の `PowerUp` の `attackRate` と `damageRate`。もう効いているときに拾うと、残り時間に足す。ガスのダメージは減らない。
- 上下に動きながら回るのは `Assets/Shaders/Item.shader` が描く。当たり判定は付いていない。

## 試合の長さとガスを変えるとき

- ガスがせまくなる予定は `unity.py` の `GAS` にある。1行が1回ぶんで、動き出すまでの秒数、せまくなる秒数、終わったときの安全な範囲の半径、中で1秒に減る体力の順。最後の半径を0にすると、必ず決着がつく。
- `GAS` の秒数を全部足した時間 (今は345秒) に、必ず決着がつく。たいていは、それより1分ほど早く終わるので、1試合は5分くらいになる。敵ゾンビどうしの戦い方 (`MatchPace`) も、この長さに合わせて変わるので、直すのは `GAS` だけでよい。
- 安全な範囲の中心は、試合のたびに変わる。最後の場所は、`WALKS` の中から選ばれる。
- 走る速さは1秒に5m (人間は3.6m)。縁の動く速さがこれより速いと、逃げ切れない。

## 動きを変えるとき

- 動きの切り替えは `Assets/Scripts/BodyAnimator.cs` が決める。`Animator Controller` には状態だけがあり、矢印 (Transition) はない。
- 攻撃の動きは、**ちょうど真ん中で当たる**ように作ってある。当たるまでの時間を `MeleeAttack` で変えても、見た目は自動で合う。
- 銃の動きは、**ちょうど真ん中で撃つ**ように作ってある。構える時間を `GunAttack` で変えても、見た目は自動で合う。
- 銃から斧に持ち替える動き (`GunSwitch`) は、**ちょうど真ん中で、手の中の物が入れ替わる**ように作ってある。斧をしまうときは、逆向きに再生する。持ち替えにかかる時間は `WeaponSwitch`、持ち替える距離は `Human` にある。
- スキルの動きも、**ちょうど真ん中で放つ**ように作ってある。放つまでの時間を変えても、見た目は自動で合う。斧の暴走だけは、左右に1回ずつ振る動きのくり返しで、1/4と3/4で当たる。
- 飛びつきの動きは、**1/3で飛び出し、2/3で着地する**ように作ってある。かがむ、飛ぶ、立ち直る時間を `LeapAttack` で変えても、見た目は自動で合う。
- 歩きと走りは、左足がいちばん前に出た時を先頭にそろえてある。そろえないと、混ぜたときに足がもつれる。

### 動きの記録の出典

The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.

BVH形式に変換されたもの (github.com/una-dinosauria/cmu-mocap) を使っている。記録そのものはリポジトリに入れず、`build.sh` が `work/cmu` に取ってくる。

## 効果音を変えるとき

- 音の種類は `Assets/Scripts/SoundPlayer.cs` の `SoundKind` と、`sounds.py` の `LOUD` に、同じ名前で並べる。同じ種類の録音は何本あってもよく、鳴らすたびに別のものが選ばれる。
- 大きさは `LOUD` で決める。乱闘で重なっても割れないように、大きい音ほど少し控えめに鳴らす (`played`)。録音そのものの大きさとの差は、`unity.py` が計算して `Main.unity` に書き込む。スマホの小さなスピーカーで聞こえる大きさを基準にしているので、低い音だけの効果音は、足音でも聞こえなくなる。
- いつ鳴らすかは `Assets/Scripts/BodySounds.cs` が決める。足音は、歩く動きの中で足が地面に着く時に鳴り、草、道路、家の床で変わる。

### 録音の出典

どれもCC0 (著作権を放棄したもの) で、npmの [game-sound-effects](https://www.npmjs.com/package/game-sound-effects) にまとめられたものを、切り出したり重ねたりして使っている。空を切る音、吸い取る音、勝ち負けの音楽などは、計算で作った。

| 作者 | 録音 | 使った所 |
| --- | --- | --- |
| [Kenney](https://kenney.nl) | Impact Sounds、RPG Audio、Sci-Fi Sounds | 足音、殴る音、着地、倒れる音、落とした武器、銃声、名刺 |
| [artisticdude](https://opengameart.org/content/zombies-sound-pack) | Zombies Sound Pack | ゾンビの声 |
| [ianzazz](https://opengameart.org/content/zombie-noises-and-moans) | Zombie noises and moans | ゾンビのうなり声 |
| [rubberduck](https://opengameart.org/users/rubberduck) | 80 CC0 creature SFX #2、80 CC0 RPG SFX、100 CC0 SFX | ゾンビの声、爪や斧が当たる音、緑の弾、着地、倒れる音 |
| [OwlishMedia](https://opengameart.org/content/sound-effects-pack) | Sound Effects Pack | 悲鳴、拳が当たる音 |
| [OwlishMedia](https://opengameart.org/content/202-more-sound-effects) | 202 More Sound Effects | 緑のビンを飲む音 |
| [cogitollc](https://opengameart.org/content/crunch-sounds-cucumber) | Crunch sounds (cucumber) | 脳みそを食べる音 |
| [zer0_sol](https://opengameart.org/content/shotgun-reload-sound-effects)、[SpringySpringo](https://opengameart.org/content/gun-reload-sounds) | Shotgun Reload Sound effects、Gun reload sounds | 銃を構える音、次の弾を込める音 |
| [JaggedStone](https://opengameart.org/content/magic-spell-sfx) | Magic Spell SFX | レベルアップ |
| [GentlemanWalrus](https://freesound.org/s/180005/)、[thatkellytrna](https://freesound.org/s/425782/) | Freesoundの息をのむ声 | 人間のうめき声と悲鳴 (高さを変えて、男と女の声にした) |

## ロビーの曲を変えるとき

`music.py` の楽譜を書き換えて、`./build.sh music unity` を実行する。72拍/分、ニ短調の16小節で、前半は古いピアノと低い弦だけ、後半で弦が加わる。

- ファイルには、16小節 (53.3秒) と、そのあとに残る響きが入る。ゲームでは、響きに重ねて次の回を始めるので、つなぎ目がない (`Assets/Scripts/LobbyMusic.cs`)。ブラウザ用の圧縮では曲の前後に短い無音が入るので、ふつうの繰り返し再生では途切れてしまう。
- 大きさは `LOUD` で決める。測り方は効果音の `LOUD` と同じ。
- 使う録音を増やすときは、ファイル名とSHA-256を `music.sha256` に足す。`build.sh` は、この一覧の録音を取ってくる。
- 続けて聞いて確かめるには、`python music.py work/vsco 曲.ogg 試聴.mp3` のように、3つ目の名前を付ける。2回繰り返した曲が書き出される。

楽器の音は、CC0の録音集 [VSCO 2: Community Edition](https://github.com/sgossner/VSCO-2-CE) (Versilian Studios。Sam Gossner、Simon Dalzellほか) から使った。曲はこのゲームのために作ったもの。

## 家の壁

南と西の壁と部屋の仕切りは、中が見えるように低く切って描く。当たり判定は、ほかの壁と同じ高さにしてあるので、視線も、弾も、攻撃も、壁を越えない。画面では相手を隠さないので、レイヤーを `Cut Wall` にして見分ける。

## 物を動かすとき

光は位置ごとに焼き付けてあるので、Unityエディタで物を動かすと、見た目は動かず当たり判定だけが動く。`layout.py` の位置を変えて `./build.sh town unity` を実行する。右上の地図も、このとき描き直される。人物、太陽の光、影は実行時に計算しているので、この制限はない。
