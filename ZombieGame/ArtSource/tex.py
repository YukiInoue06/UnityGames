"""テクスチャを計算で描く。どれも継ぎ目なく並べられる (デカールを除く)。"""
import math, sys
import numpy as np
from PIL import Image, ImageFilter, ImageDraw
from geo import COLORS, NAMES, COLS, ROWS, CW, CH
G = np.random.default_rng(7)

def noise(n, beta, lo=1, hi=None, seed=None):
    """つなぎ目のないノイズ。betaが大きいほどなめらか。0〜1。"""
    g = np.random.default_rng(seed) if seed is not None else G; f = np.fft.fftfreq(n)*n; r = np.hypot(*np.meshgrid(f, f)); r[0,0] = 1; k = r**(-beta/2)*((r >= lo) & (r <= (hi or n))); k[0,0] = 0
    x = np.fft.ifft2(np.fft.fft2(g.normal(size=(n, n)))*k).real; x = (x-x.mean())/x.std(); return np.clip(x*.2+.5, 0, 1)
def mix(a, b, t): return np.asarray(a)*(1-t[...,None])+np.asarray(b)*t[...,None]
def step(x, a, b): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def save(a, p): Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(p, optimize=True)

def palette():
    a = np.zeros((ROWS*CH, COLS*CW, 3))
    for i, n in enumerate(NAMES):
        c, r = i % COLS, i//COLS; t = np.linspace(0, 1, CH)[:,None]; col = np.array(COLORS[n], float); cool = col*np.array([.46,.47,.54]); warm = np.minimum(col*np.array([1.13,1.11,1.05])+6, 255)
        a[r*CH:(r+1)*CH, c*CW:(c+1)*CW] = (cool*(1-t)+warm*t)[:,None]
    return a[::-1]          # 画像は上から、UVは下から数える

def grass(n=1024):
    a = mix((78,90,52), (106,114,66), step(noise(n, 2.2, 1, 24), .3, .7)); a = mix(a, (132,124,82), .6*step(noise(n, 2.4, 2, 30), .58, .8)); im = Image.fromarray(a.astype(np.uint8)); d = ImageDraw.Draw(im)
    for k in range(26000):
        x, y = G.uniform(0, n, 2); l = G.uniform(5, 17); t = G.uniform(-.7, .7)-math.pi/2; c = a[int(y), int(x)]*G.uniform(.68, 1.34); c = tuple(int(v) for v in np.clip(c*np.array([1, 1.02, .9]), 0, 255)); e = (x+math.cos(t)*l, y+math.sin(t)*l)
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                if -20 < x+ox < n+20 and -20 < y+oy < n+20: d.line([(x+ox, y+oy), (e[0]+ox, e[1]+oy)], fill=c, width=1 if k % 3 else 2)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(.5)), float)*(.88+.24*noise(n, 1.8, 2, 60))[...,None]

def asphalt(n=1024):
    a = mix((70,70,74), (94,92,92), noise(n, 1.8, 1, 40)); a *= (.86+.3*noise(n, .2, 60))[...,None]; sp = noise(n, .0, 90); a = mix(a, (142,138,130), .6*(sp > .84)); a = mix(a, (44,44,48), .6*(sp < .16))
    c = np.abs(noise(n, 2.6, 2, 60, 3)-.5); m = step(noise(n, 2.5, 1, 6, 5), .5, .66); return mix(a, (36,35,37), .85*(1-step(c, .002, .009))*m)

def concrete(n=512):
    a = mix((146,142,132), (170,166,154), noise(n, 1.9, 1, 60)); a *= (.92+.16*noise(n, .3, 40))[...,None]; g = np.arange(n); e = np.minimum(g % (n//2), n//2-g % (n//2)); j = 1-step(np.minimum(e[None,:], e[:,None]).astype(float), 1, 5); a = mix(a, (92,88,80), .8*j)
    return mix(a, (104,108,82), .35*step(noise(n, 2.4, 2, 20), .6, .8))

def planks(n, rows, base, var, gap, length=(.35, .7), seed=0, grain=.4):
    g = np.random.default_rng(seed); a = np.zeros((n, n, 3)); h = n/rows; gr = noise(n, 1.4, 1, 200, seed+1); gr = np.asarray(Image.fromarray((gr*255).astype(np.uint8)).resize((n*14, n), 2).crop((0, 0, n, n)), float)/255   # 横に伸びた木目
    for r in range(rows):
        y0, y1 = int(r*h), int((r+1)*h); x = g.uniform(0, n); s = x
        while x < s+n-1:
            w = min(n*g.uniform(*length), s+n-x); w = s+n-x if s+n-x-w < n*.18 else w; col = np.array(base)*g.uniform(1-var, 1+var)*np.array([1, g.uniform(.97, 1.03), g.uniform(.95, 1.04)]); X = np.arange(int(x), int(x+w)) % n; a[y0:y1, X] = col; a[y0:y1, X[:max(1, gap//2)]] *= .5; x += w
        yy = np.arange(y0, y1); e = np.minimum(yy-y0, y1-1-yy); a[y0:y1] *= (.5+.5*np.clip(e/gap, 0, 1))[:,None,None]
    return a*(1-grain/2+grain*gr)[...,None]

def floor(n=1024): return planks(n, 12, (150,108,70), .13, 3, seed=11)
def siding(n=512):
    a = planks(n, 8, (196,190,174), .025, 5, (1, 1), seed=21, grain=.12); y = np.arange(n) % (n//8)/(n//8); a *= (.84+.2*y)[:,None,None]; return mix(a, (120,108,84), .4*step(noise(n, 2.2, 2, 24, 4), .58, .85))
def wallpaper(n=512):
    x = np.arange(n); s = (np.sin(x/n*2*math.pi*8) > 0).astype(float); a = mix((176,170,140), (190,184,154), np.tile(s, (n, 1))); d = np.hypot((x[None,:] % 64)-32, (x[:,None] % 64)-32); a = mix(a, (150,140,104), .5*(d < 5)); return mix(a, (120,106,74), .45*step(noise(n, 2.4, 1, 16, 9), .56, .85))*(.95+.1*noise(n, .5, 20))[...,None]

def decals(n=1024):
    """2×2のデカール: 土、血しぶき、油じみ、落ち葉。"""
    h = n//2; o = np.zeros((n, n, 4)); y, x = np.mgrid[0:h, 0:h]/h-.5; r = np.hypot(x, y)*2
    def put(i, j, rgb, al): o[j*h:(j+1)*h, i*h:(i+1)*h, :3] = rgb; o[j*h:(j+1)*h, i*h:(i+1)*h, 3] = np.clip(al, 0, 1)*255*step(1-r, 0, .06)
    q = noise(h, 2.3, 1, 60, 31); put(0, 0, mix((104,84,58), (136,114,80), noise(h, 1.2, 4, 200, 32)), .85*step(1.05-r-(q-.5)*1.5, .1, .55))
    b = step(.62-r-(noise(h, 2.4, 2, 40, 33)-.5)*1.3, 0, .05); g = np.random.default_rng(5)
    for k in range(70):
        a, d = g.uniform(0, 6.28), g.uniform(.3, .92); s = g.uniform(.006, .035)*(1.2-d); b = np.maximum(b, step(s*2-np.hypot(x-math.cos(a)*d/2, y-math.sin(a)*d/2)*2, 0, .012))
    put(1, 0, mix((86,12,12), (52,8,8), noise(h, 1.8, 2, 60, 34)), b*.88); put(0, 1, np.full((h, h, 3), (22,20,22)), .6*step(.8-r-(noise(h, 2.6, 1, 20, 35)-.5)*1.4, 0, .4))
    im = Image.new('RGBA', (h, h), (0,0,0,0)); d = ImageDraw.Draw(im)
    for k in range(150):
        a, e = g.uniform(0, 6.28), .46*math.sqrt(g.uniform()); cx, cy = h*(.5+math.cos(a)*e), h*(.5+math.sin(a)*e); t, l = g.uniform(0, 6.28), g.uniform(7, 14); c = [(150,104,44),(128,78,36),(168,134,58),(104,70,38)][k % 4]; u, v = np.array([math.cos(t), math.sin(t)]), np.array([-math.sin(t), math.cos(t)]); p = np.array([cx, cy]); d.polygon([tuple(p+u*l), tuple(p+v*l*.45), tuple(p-u*l), tuple(p-v*l*.45)], fill=c+(255,)); d.line([tuple(p-u*l), tuple(p+u*l)], fill=tuple(int(z*.7) for z in c)+(255,))
    L = np.asarray(im, float); rgb = np.where(L[...,3:] > 0, L[...,:3], (130,92,44)); o[h:, h:, :3] = rgb; o[h:, h:, 3] = L[...,3]
    return o

def call(name): return {'Palette': palette, 'Grass': grass, 'Asphalt': asphalt, 'Concrete': concrete, 'WoodFloor': floor, 'Siding': siding, 'Wallpaper': wallpaper, 'Decals': decals}[name]()

if __name__ == '__main__':
    from pathlib import Path; from concurrent.futures import ProcessPoolExecutor
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); fs = ['Palette', 'Grass', 'Asphalt', 'Concrete', 'WoodFloor', 'Siding', 'Wallpaper', 'Decals']
    with ProcessPoolExecutor(4) as ex:
        for n, a in zip(fs, ex.map(call, fs)): save(a, out/f'{n}.png'); print(n, a.shape, (out/f'{n}.png').stat().st_size//1024, 'KB')
