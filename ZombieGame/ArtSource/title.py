"""タイトルのロゴ「Zombest」と、その下の副題。太い書体の文字を欠けさせ、爪で引き裂いて、血を垂らす。
使い方: title.py <書体.ttf> <出力.png>"""
import sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
TEXT, UNDER = 'Zombest', 'ZOMBIE BATTLE ROYALE'
W, H, FINE = 1024, 512, 2                       # 画像の大きさと、縁をなめらかにするための倍率
BASE = 340                                      # 文字の下の縁の高さ
N = (H*FINE, W*FINE); rng = np.random.default_rng(11)
def noise(size, octaves=4):
    """ゆるやかなむら (おおよそ-1〜1)。sizeは、いちばん大きいむらの大きさ (画素)。"""
    out = np.zeros(N)
    for o in range(octaves):
        s = max(size/2**o, 1); g = rng.standard_normal((int(N[0]/s)+4, int(N[1]/s)+4)); y, x = np.mgrid[0:N[0], 0:N[1]]; out += nd.map_coordinates(g, (y/s+1, x/s+1), order=3, mode='nearest')/2**o
    return out/1.4
smooth = lambda x, a, b: np.clip((x-a)/(b-a), 0, 1)**2*(3-2*np.clip((x-a)/(b-a), 0, 1))
mix = lambda a, b, t: a+(b-a)*t[..., None]
def letters(font):
    """1文字ずつ、少し傾けて上下にずらして並べる。最初のZは大きく。"""
    f = lambda s: ImageFont.truetype(font, int(s*FINE)); sizes = [340]+[284]*(len(TEXT)-1); tilt = (-3, 2.5, -1.5, 1.5, -2.5, 3, -2.5); drop = (8, 0, 5, -5, 4, -4, 3)
    ws = [f(s).getlength(c)-4*FINE for c, s in zip(TEXT, sizes)]; x = (N[1]-sum(ws))/2; base = BASE*FINE; out = np.zeros(N)
    for c, s, w, a, dy in zip(TEXT, sizes, ws, tilt, drop):
        im = Image.new('L', N[::-1]); ImageDraw.Draw(im).text((x, base+dy*FINE), c, font=f(s), fill=255, anchor='ls'); out = np.maximum(out, np.asarray(im.rotate(a, Image.BICUBIC, center=(x+w/2, base-100*FINE)), float)/255); x += w
    return out
def subtitle(font):
    """字の間を広く空けた、小さな副題。両側に、先の細くなる線を引く。"""
    im = Image.new('L', N[::-1]); d = ImageDraw.Draw(im); f = ImageFont.truetype(font, 46*FINE); gap = 9*FINE; w = sum(f.getlength(c)+gap for c in UNDER)-gap; x = (N[1]-w)/2; y = 484*FINE
    for s in (-1, 1): a, b = N[1]/2+s*(w/2+26*FINE), N[1]/2+s*(w/2+165*FINE); d.polygon([(a, y-23*FINE), (a, y-18*FINE), (b, y-20.5*FINE)], fill=255)
    for c in UNDER: d.text((x, y), c, font=f, fill=255, anchor='ls'); x += f.getlength(c)+gap
    return nd.gaussian_filter(np.asarray(im, float)/255, .9*FINE)+.09*noise(9*FINE, 3) > .5
def claws():
    """右上から左下へ引き裂いた、3本の爪あと。まん中が太く、両端は細くとがる。0より大きい所が裂け目。"""
    y, x = np.mgrid[0:N[0], 0:N[1]]/FINE; best = np.full(N, -99.); wob = noise(70*FINE, 2)*5; torn = noise(9*FINE, 3)*1.6
    for (x0, y0), (x1, y1), w in (((594, 56), (440, 344), 8), ((660, 30), (480, 404), 12.5), ((712, 72), (562, 368), 8)):
        d = np.array((x1-x0, y1-y0), float); L = math.hypot(*d); d /= L; t = ((x-x0)*d[0]+(y-y0)*d[1])/L; k = np.clip(t, 0, 1); side = (x-x0)*-d[1]+(y-y0)*d[0]+16*np.sin(k*3.1)+wob
        best = np.maximum(best, np.where((t > 0) & (t < 1), w*np.sin(k**.75*math.pi)**.8-np.abs(side)+torn*np.sin(k*math.pi), -99))
    return best
def drips(mask):
    """文字の下の縁から垂れる血。太さと長さはまちまちで、先が丸くふくらむ。"""
    y, x = np.mgrid[0:N[0], 0:N[1]]/FINE; out = np.full(N, -99.); cols = np.where(mask.any(0))[0]; used = []
    for _ in range(600):
        c = int(rng.choice(cols)); e = np.where(mask[:, c])[0].max()
        if e < (BASE-27)*FINE or any(abs(c-u) < 13*FINE for u in used) or len(used) >= 22: continue
        used.append(c); L = rng.choice((10, 18, 30, 46, 66), p=(.3, .28, .22, .13, .07))*rng.uniform(.8, 1.2); r = rng.uniform(2.4, 3.8)+L*.026; cx, cy = c/FINE, e/FINE-3; t = np.clip((y-cy)/L, 0, 1)
        thick = r*(2.6*np.exp(-t*L/5)+.6+.45*smooth(t, .55, 1)); out = np.maximum(out, np.where(y < cy, -99, thick-np.hypot(x-cx-np.sin(t*3+c)*1.2, np.maximum(y-cy-L, 0))))
    return out
def draw(font):
    solid = letters(font); rough = nd.gaussian_filter(solid, 2.*FINE)+.10*noise(34*FINE, 3)+.075*noise(8*FINE, 3); whole = nd.binary_opening(rough > .5, iterations=FINE); depth = nd.distance_transform_edt(whole)/FINE; cut = claws(); y, x = np.mgrid[0:N[0], 0:N[1]]/FINE
    # 縁の近くほど、はがれて欠けている
    chips = noise(15*FINE, 4)-.055*np.minimum(depth, 16) > .95; keep = nd.binary_opening(whole & ~chips & (cut < 0), iterations=FINE); dr = drips(whole); wet = (dr > 0) & ~keep
    # 骨のような緑がかった白。縁と裂け目を少し丸くして、左上から光を当てる
    inner = nd.distance_transform_edt(keep)/FINE; h = 1.1*np.minimum(inner, 4.5)+.55*noise(16*FINE, 5); gy, gx = np.gradient(nd.gaussian_filter(h, .7*FINE)*FINE); light = np.clip(-gx*.55-gy*.75, -1, 1)
    grime = smooth(noise(60*FINE, 6), -.1, 1.5); scratch = smooth(noise(22*FINE, 6), .75, 1.5); col = mix(np.full((*N, 3), (221, 224, 186.)), np.array((134, 148, 92.)), .75*grime); col = mix(col, np.array((74, 74, 44.)), .6*scratch); col = col*(1+.34*light+.05*noise(3*FINE, 1))[..., None]; col = mix(col, np.array((50, 52, 30.)), .75*(1-smooth(inner, 0, 2.4)))
    # 下へ行くほど血で染まり、裂け目からもにじむ。色を混ぜると桃色になるので、かけ合わせて濃くする
    flow = noise(24*FINE, 4)*20+noise(120*FINE, 2)*16; stain = smooth(y+flow, BASE-80, BASE); torn = np.exp(np.minimum(cut+noise(14*FINE)*3, 0)/5.5); s = np.clip(np.maximum(stain, torn*.9), 0, 1); tint = mix(np.ones((*N, 3)), np.array((.80, .06, .045)), smooth(s, .0, .75)); red = np.array((172, 11, 9.))*(1+.55*light)[..., None]; col = mix(col*tint, red*(.72+.28*(1-s))[..., None], smooth(s, .35, 1)*.8)
    # しずくと、その付け根。左上につやを入れる
    wd = np.sqrt(np.clip(dr, 0, None)); gy, gx = np.gradient(nd.gaussian_filter(wd, FINE)*FINE); shine = np.clip(-gx*.75-gy*.65, -1, 1); drop = np.array((150, 9, 8.))*(1+.75*shine)[..., None]+np.array((255, 170, 160.))*(smooth(shine, .32, .6)*.5)[..., None]; col = np.where(wet[..., None], drop, col)
    sub = subtitle(font); col = np.where(sub[..., None], np.array((206, 44, 30.))*(1+.12*noise(30*FINE))[..., None], col); wet = wet | sub; whole = whole | sub
    # 裂け目の奥は暗い赤。全体のまわりに黒い影を敷いて、明るい地面の上でも読めるようにする
    a = nd.gaussian_filter((keep | wet).astype(float), .5*FINE); gash = (whole & ~keep & ~wet).astype(float); body = whole | wet; edge = nd.gaussian_filter(nd.binary_dilation(body, iterations=2*FINE).astype(float), .7*FINE); back = np.maximum(np.clip(nd.gaussian_filter(body.astype(float), 9*FINE)*1.5, 0, .75), edge*.95)
    base = mix(np.zeros((*N, 3)), np.array((44, 3, 3.)), gash*smooth(cut, -3, 5)); alpha = np.maximum(a, np.maximum(back, gash)); rgb = mix(base, np.clip(col, 0, 255), a)
    im = Image.fromarray(np.dstack((rgb*alpha[..., None], alpha*255)).astype('u1')); p = np.asarray(im.resize((W, H), Image.LANCZOS), float); al = p[..., 3:]/255     # 透けた所の色がにじまないように、色に濃さをかけてから縮める
    return Image.fromarray(np.dstack((np.clip(p[..., :3]/np.maximum(al, 1/255), 0, 255), p[..., 3])).astype('u1'))
if __name__ == '__main__': draw(sys.argv[1]).save(sys.argv[2])
