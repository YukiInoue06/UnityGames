"""画面に出す日本語の書体。大きな書体のファイルから、使う字だけを抜き出す。
使い方: font.py <書体.ttf> <Words.cs> <出力.ttf>
かな、英数字、記号は全部入れておき、漢字は、Words.cs とキャラクターの名前 (unity.py の CHARACTERS) に出てくるものだけを入れる"""
import ast, re, sys
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont

def names():
    tree = ast.parse((Path(__file__).parent/'unity.py').read_text(encoding='utf-8'))
    return ''.join(c[-1] for n in tree.body if isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') == 'CHARACTERS' for c in ast.literal_eval(n.value))

def main(source, words, out):
    texts = ''.join(re.findall(r'"([^"\n]*)"', Path(words).read_text(encoding='utf-8')))+names()
    span = lambda a, b: {chr(i) for i in range(ord(a), ord(b)+1)}
    letters = set(texts) | span(' ', '~') | span('ぁ', 'ん') | span('ァ', 'ヶ') | set('、。・ー！？「」『』（）…～％')
    font = TTFont(source); missing = letters-{chr(c) for c in font.getBestCmap()}; assert not missing, f'書体にない字: {missing}'
    o = subset.Options(hinting=False, layout_features=[], name_IDs=[0, 1, 2, 3, 4, 5, 6, 13, 14], notdef_outline=True); s = subset.Subsetter(o); s.populate(text=''.join(letters)); s.subset(font)
    # 字の上下のすき間をそろえて、漢字のまん中が、行のまん中に来るようにする
    up, down = 980, 220; k = font['head'].unitsPerEm/1000; up, down = round(up*k), round(down*k)
    h, w = font['hhea'], font['OS/2']; h.ascent = w.sTypoAscender = w.usWinAscent = up; h.descent = w.sTypoDescender = -down; w.usWinDescent = down; h.lineGap = w.sTypoLineGap = 0
    font['head'].modified = font['head'].created; font.recalcTimestamp = False        # 同じ字なら、いつ作っても同じファイルにする
    Path(out).parent.mkdir(exist_ok=True); font.save(out); print('font', len(letters), 'letters', Path(out).stat().st_size, 'bytes')

main(*sys.argv[1:])
