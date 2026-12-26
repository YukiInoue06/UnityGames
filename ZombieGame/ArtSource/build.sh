#!/bin/bash
# 町と人物の見た目を最初から作り直し、../Assets に書き出す。4コアのPCで10分ほどかかる。
#   準備: python3.13 -m venv venv && venv/bin/pip install -r requirements.txt
#   使い方: ./build.sh [people|props|town|unity ...]   (何も書かなければ全部)
set -e
cd "$(dirname "$0")"; mkdir -p work; cd work
py() { "${PYTHON:-../venv/bin/python}" -W ignore "../$1.py" "${@:2}"; }
steps=("$@"); [ $# = 0 ] && steps=(people props town unity)
for step in "${steps[@]}"; do case $step in
  people)  # 人物: 距離関数で彫る → Blenderで軽くして、色と凹凸を焼き付ける
    py sdf player & py sdf zombie & py sdf zombiew & wait
    py bake player 6000 1024; py bake zombie 5000 1024; py bake zombiew 5000 1024 ;;
  props)   # 小物: 車や家具を彫り、全部の物の色・つや・凹凸を1枚の画像にまとめる
    py soft Car TrashBag & py soft CarWreck Rock1 & py soft Sofa Rock2 & py soft Bed & wait
    py atlas uv; for i in 0 1 2 3; do py atlas paint $i 4 & done; wait; py atlas ao; py atlas pack
    py leaf Foliage.png; mkdir -p tiles; py tex tiles ;;
  town)    # 町: 並べて、空の光と照り返しを焼き付ける
    py town build
    (py town bake props sky 48 2; py town bake props bounce 48 2; py town bake ground bounce 16 2) & py town bake ground sky 16 2; wait
    py town pack ;;
  unity) py unity ../../Assets ;;
esac; done
