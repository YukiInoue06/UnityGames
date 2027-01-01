#!/bin/bash
# 町と人物の見た目と効果音を最初から作り直し、../Assets に書き出す。4コアのPCで30分ほどかかる。
#   準備: python3.13 -m venv venv && venv/bin/pip install -r requirements.txt
#   使い方: ./build.sh [people|motion|props|town|sound|music|title|font|unity ...]   (何も書かなければ全部)
set -e
cd "$(dirname "$0")"; mkdir -p work; cd work
py() { "${PYTHON:-../venv/bin/python}" -W ignore "../$1.py" "${@:2}"; }
steps=("$@"); [ $# = 0 ] && steps=(people motion props town sound music title font unity)
for step in "${steps[@]}"; do case $step in
  people)  # 人物: 距離関数で彫る → Blenderで軽くして、色と凹凸を焼き付ける
    people=(man woman zombie_fire zombie_police zombie_office zombie_a zombiew_b)
    for k in "${people[@]}"; do py sdf $k & [ $(jobs -r | wc -l) -lt 4 ] || wait -n; done; wait
    for k in "${people[@]}"; do py bake $k 5000 1024; done ;;
  motion)  # 動き: 人の動きの記録 (CMU) を取ってきて、このゲームの体格に移し替える。倒れる動きは物理計算で作る
    [ -d cmu ] || { git clone -q --depth 1 --filter=blob:none --no-checkout https://github.com/una-dinosauria/cmu-mocap cmu; git -C cmu checkout -q HEAD -- $(grep -oE "'[0-9]{2,3}_[0-9]{2}'" ../clips.py | tr -d "'" | sort -u | while read -r n; do printf 'data/%03d/%s.bvh ' "$((10#${n%_*}))" "$n"; done); }
    py clips cmu/data ;;
  props)   # 小物: 車や家具を彫り、全部の物の色・つや・凹凸を1枚の画像にまとめる
    py soft Car TrashBag & py soft CarWreck Rock1 & py soft Sofa Rock2 & py soft Bed & wait
    py atlas uv; for i in 0 1 2 3; do py atlas paint $i 4 & done; wait; py atlas ao; py atlas pack
    py leaf Foliage.png; mkdir -p tiles; py tex tiles ;;
  town)    # 町: 並べて、空の光と照り返しを焼き付ける
    py town build
    (py town bake props sky 48 2; py town bake props bounce 48 2; py town bake ground bounce 16 2) & py town bake ground sky 16 2; wait
    py town pack ;;
  sound)   # 効果音: CC0の録音集を取ってきて、切り出して重ねる
    [ -d sfx ] || { curl -sSfo sfx.tgz https://registry.npmjs.org/game-sound-effects/-/game-sound-effects-0.2.6.tgz; echo "92ac6b3f6a5920d030edf433f6a0f6b46afc01260b56679ff591ac66a5e46020  sfx.tgz" | sha256sum -c --quiet; mkdir sfx; tar xzf sfx.tgz -C sfx; }
    py sounds sfx/package/public/sounds ../../Assets/Sounds ;;
  music)   # ロビーの曲: CC0の楽器の録音を取ってきて、楽譜のとおりに並べる
    cut -c67- ../music.sha256 | while read -r f; do [ -f "vsco/$f" ] || printf 'url = "https://raw.githubusercontent.com/sgossner/VSCO-2-CE/52ceb8232052f43e60090dbdccc6eff7d0252ac2/%s"\noutput = "vsco/%s"\n' "$(sed 's/ /%20/g; s/#/%23/g' <<< "$f")" "$f"; done > vsco.txt
    [ ! -s vsco.txt ] || curl -sSfZ --parallel-max 6 --create-dirs -K vsco.txt; (cd vsco; sha256sum -c --quiet ../../music.sha256)
    py music vsco ../../Assets/Music/Lobby.ogg ;;
  title)   # タイトルのロゴ: 自由に使える書体の文字に、欠け、爪あと、血を付ける
    [ -f Anton.ttf ] || curl -sSfo Anton.ttf https://raw.githubusercontent.com/google/fonts/main/ofl/anton/Anton-Regular.ttf; echo "a4ba3a92350ebb031da0cb47630ac49eb265082ca1bc0450442f4a83ab947cab  Anton.ttf" | sha256sum -c --quiet
    py title Anton.ttf Title.png ;;
  font)    # 日本語の書体: 自由に使える書体から、画面に出す字だけを抜き出す
    for f in MPLUS1p-ExtraBold.ttf OFL.txt; do [ -f mplus/$f ] || curl -sSfo mplus/$f --create-dirs https://raw.githubusercontent.com/google/fonts/main/ofl/mplus1p/$f; done
    echo "d17f745712668b0dcd95e42b3634a90a76195228d4abf88a0be8e98ddbc441b2  mplus/MPLUS1p-ExtraBold.ttf
da15da6b1496d4de18f97e2ad1b722ef8a1c121149c2c93b2cf7eac6ac27b35c  mplus/OFL.txt" | sha256sum -c --quiet
    py font mplus/MPLUS1p-ExtraBold.ttf ../../Assets/Scripts/Words.cs ../../Assets/Fonts/Japanese.ttf; cp mplus/OFL.txt ../../Assets/Fonts/ ;;
  unity) py unity ../../Assets ;;
esac; done
