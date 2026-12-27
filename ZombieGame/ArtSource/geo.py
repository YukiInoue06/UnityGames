"""モデルの部品。Unityと同じ左手系・Y上で作る。色はパレット画像の列(u)、明暗は行(v)で表す。"""
import math
import numpy as np

COLORS = {
    # 人
    'skin': (222,172,138), 'hair': (62,42,30), 'jacket': (56,96,138), 'jacket2': (40,70,104), 'jeans': (58,66,86), 'boot': (72,50,36),
    'pack': (176,112,46), 'pack2': (128,78,34), 'strap': (70,52,38), 'shirt': (196,190,176), 'white': (226,224,214), 'black': (30,30,34),
    # ゾンビ (服はマテリアルを替えて色違いにする)
    'zskin': (128,146,104), 'zskin2': (98,116,82), 'ztop': (150,142,126), 'ztop2': (112,104,92), 'zpants': (74,70,72), 'zhair': (48,42,36),
    'blood': (112,18,16), 'blood2': (74,12,12), 'eye': (232,222,160), 'bone': (206,196,170), 'zshoe': (44,38,36),
    # 町
    'wood': (138,98,60), 'wood2': (104,72,44), 'wood3': (166,124,80), 'bark': (92,70,52), 'leaf1': (94,118,60), 'leaf2': (74,100,54), 'leaf3': (122,134,70),
    'pine': (52,84,56), 'grass1': (104,128,58), 'grass2': (84,110,50), 'grass3': (134,146,78), 'dry': (164,150,92), 'flower1': (226,208,96), 'flower2': (214,214,224),
    'rock': (128,126,118), 'rock2': (100,99,94), 'metal': (122,130,136), 'metal2': (84,90,96), 'rust': (138,78,44), 'barrel': (66,98,104),
    'car': (138,58,46), 'car2': (74,98,118), 'glass': (58,78,90), 'glass2': (120,150,160), 'tire': (34,34,36), 'chrome': (178,182,184), 'lampred': (170,34,28), 'lampwarm': (250,224,160),
    'plaster': (206,196,176), 'cut': (66,58,52), 'trim': (232,226,210), 'door': (116,62,42), 'fabric1': (96,112,96), 'fabric2': (128,142,120), 'sheet': (206,206,200), 'pillow': (232,230,222),
    'blanket': (122,62,58), 'fridge': (214,218,214), 'counter': (180,168,146), 'counter2': (120,92,66), 'rug1': (132,58,50), 'rug2': (196,168,120), 'book1': (150,60,48), 'book2': (60,92,110), 'book3': (190,158,84),
    'stone': (156,152,142), 'curb': (164,160,150), 'cone': (222,104,34), 'mail': (54,78,120), 'bin': (60,82,62), 'line': (206,196,150), 'bus': (206,150,44),
}
NAMES = list(COLORS)
COLS = 16; ROWS = math.ceil(len(NAMES)/COLS); CW, CH = 8, 32   # 1色 = 横8 × 縦32ドット (下が暗く、上が明るい)

def uv(color, t):
    i = NAMES.index(color); c, r = i % COLS, i//COLS
    t = np.clip(t, 0, 1)
    return np.full_like(t, (c+.5)/COLS), (r + (.75+t*(CH-1.5))/CH)/ROWS

def rot(x=0, y=0, z=0):
    """Unityの Quaternion.Euler と同じ順 (Z→X→Y)。"""
    x, y, z = map(math.radians, (x, y, z)); c, s = math.cos, math.sin
    X = np.array([[1,0,0],[0,c(x),-s(x)],[0,s(x),c(x)]]); Y = np.array([[c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]]); Z = np.array([[c(z),-s(z),0],[s(z),c(z),0],[0,0,1]])
    return Y@X@Z

class Mesh:
    def __init__(s): s.p, s.n, s.u, s.t, s.k = [], [], [], [], 0
    def raw(s, p, n, u, t):
        p, n, u, t = np.asarray(p, float), np.asarray(n, float), np.asarray(u, float), np.asarray(t, int).reshape(-1, 3)
        a, b, c = p[t[:,0]], p[t[:,1]], p[t[:,2]]; f = np.cross(b-a, c-a); ok = np.linalg.norm(f, axis=1) > 1e-10; t, f = t[ok], f[ok]
        flip = (f*(n[t[:,0]]+n[t[:,1]]+n[t[:,2]])).sum(1) < 0; t = t.copy(); t[flip] = t[flip][:, ::-1]
        s.p.append(p); s.n.append(n); s.u.append(u); s.t.append(t+s.k); s.k += len(p); return s
    def add(s, prim, color, pos=(0,0,0), r=(0,0,0), scale=(1,1,1), shade=(.35,.85), up=0.):
        """shade: 部品の下端と上端の明るさ (0〜1)。up: 法線を上に寄せる割合 (草や葉を柔らかく見せる)。"""
        p, n, t = prim; R = rot(*r); sc = np.array(scale, float)
        q = (p*sc)@R.T; m = (n/sc)@R.T
        if up: m = m*(1-up)+np.array([0, 1, 0])*up
        m = m/np.linalg.norm(m, axis=1, keepdims=True); y = q[:,1]; h = np.ptp(y)
        k = (y-y.min())/h if h > 1e-6 else np.ones_like(y); U, V = uv(color, shade[0]+(shade[1]-shade[0])*k)
        return s.raw(q+np.array(pos, float), m, np.stack([U, V], 1), t)
    def merge(s, o, pos=(0,0,0), ry=0, scale=1., rx=0, rz=0):
        p, n, u, t = o.arrays(); R = rot(rx, ry, rz); return s.raw(p*scale@R.T+np.array(pos, float), n@R.T, u, t)
    def arrays(s): return np.concatenate(s.p), np.concatenate(s.n), np.concatenate(s.u), np.concatenate(s.t)

def _grid(P, N, w, h, wrap=False):
    t = []
    for j in range(h-1):
        for i in range(w-1): a = j*w+i; t += [(a, a+1, a+w+1), (a, a+w+1, a+w)]
    return P, N, np.array(t)

def _join(parts):
    P, N, T, k = [], [], [], 0
    for p, n, t in parts: P.append(p); N.append(n); T.append(t+k); k += len(p)
    return np.concatenate(P), np.concatenate(N), np.concatenate(T)

def box(x, y, z):
    """角のある箱。原点が中心。"""
    parts = []
    for ax in range(3):
        for sg in (-1, 1):
            a, b = [(1,2),(2,0),(0,1)][ax]; P = np.zeros((4,3)); P[:,ax] = sg*.5; P[:,a] = (-.5,.5,.5,-.5); P[:,b] = (-.5,-.5,.5,.5); N = np.zeros((4,3)); N[:,ax] = sg
            parts.append((P*np.array([x,y,z]), N, np.array([(0,1,2),(0,2,3)])))
    return _join(parts)

def rbox(x, y, z, r=.03, k=1):
    """角を丸めた箱。kは丸みの細かさ。"""
    h = np.array([x, y, z])/2; r = min(r, h.min()*.999); a = np.tan(np.linspace(0, math.pi/4, k+1)); g = np.concatenate([-a[::-1], a]); sg = np.concatenate([-np.ones(k+1), np.ones(k+1)]); w = len(g); parts = []
    for ax in range(3):
        for s in (-1, 1):
            b, c = (ax+1) % 3, (ax+2) % 3; D = np.zeros((w*w, 3)); S = np.zeros((w*w, 3)); gb, gc = np.meshgrid(g, g); sb, sc = np.meshgrid(sg, sg)
            D[:,ax] = s; D[:,b] = gb.ravel(); D[:,c] = gc.ravel(); S[:,ax] = s; S[:,b] = sb.ravel(); S[:,c] = sc.ravel(); D /= np.linalg.norm(D, axis=1, keepdims=True)
            parts.append(_grid(S*(h-r)+D*r, D, w, w))
    return _join(parts)

def lathe(profile, n=12, smooth=True, caps=True):
    """(半径, 高さ) の列をY軸で回した形。"""
    pr = np.array(profile, float); a = np.linspace(0, 2*math.pi, n+1); parts = []
    def ring(r, y): return np.stack([np.cos(a)*r, np.full_like(a, y), np.sin(a)*r], 1)
    d = np.diff(pr, axis=0); sn = np.stack([d[:,1], -d[:,0]], 1); sn /= np.maximum(np.linalg.norm(sn, axis=1, keepdims=True), 1e-9)
    if smooth:
        vn = np.zeros_like(pr); vn[:-1] += sn; vn[1:] += sn; vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-9)
        P = np.concatenate([ring(r, y) for r, y in pr]); N = np.concatenate([np.stack([np.cos(a)*q[0], np.full_like(a, q[1]), np.sin(a)*q[0]], 1) for q in vn]); parts.append(_grid(P, N, n+1, len(pr)))
    else:
        for i in range(len(pr)-1): q = sn[i]; N = np.stack([np.cos(a)*q[0], np.full_like(a, q[1]), np.sin(a)*q[0]], 1); parts.append(_grid(np.concatenate([ring(*pr[i]), ring(*pr[i+1])]), np.concatenate([N, N]), n+1, 2))
    if caps:
        for (r, y), s in ((pr[0], -1), (pr[-1], 1)):
            if r > 1e-6: P = np.concatenate([[[0, y, 0]], ring(r, y)]); parts.append((P, np.tile([0., s, 0], (len(P), 1)), np.array([(0, i, i+1) for i in range(1, n+1)])))
    return _join(parts)

def cyl(r, h, n=12, r2=None): return lathe([(r, -h/2), (r if r2 is None else r2, h/2)], n)

def limb(r1, r2, l, n=8):
    """上端(原点)から下へ伸びる、先の丸い筒。"""
    c = [(math.cos(t), math.sin(t)) for t in np.linspace(math.pi/2, 0, 3)]
    return lathe([(max(r2*x, 1e-4), -l+r2-r2*y) for x, y in c]+[(max(r1*x, 1e-4), -r1+r1*y) for x, y in c[::-1]], n, caps=False)

def ball(n=10, m=6):
    return lathe([(max(math.sin(t), 1e-4), -math.cos(t)) for t in np.linspace(0, math.pi, m+1)], n, caps=False)

def _ico(sub):
    f = (1+5**.5)/2; v = [(-1,f,0),(1,f,0),(-1,-f,0),(1,-f,0),(0,-1,f),(0,1,f),(0,-1,-f),(0,1,-f),(f,0,-1),(f,0,1),(-f,0,-1),(-f,0,1)]
    v = [np.array(x)/np.linalg.norm(x) for x in v]; t = [(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    for _ in range(sub):
        c, q = {}, []
        def mid(a, b):
            k = (min(a, b), max(a, b))
            if k not in c: m = v[a]+v[b]; v.append(m/np.linalg.norm(m)); c[k] = len(v)-1
            return c[k]
        for a, b, d in t: x, y, z = mid(a, b), mid(b, d), mid(d, a); q += [(a, x, z), (b, y, x), (d, z, y), (x, y, z)]
        t = q
    return np.array(v), np.array(t)

def blob(seed, rough=.18, sub=1, soft=.0):
    """でこぼこした塊 (葉の茂みや岩)。面ごとに平らに塗る。softで法線を球に寄せる。"""
    v, t = _ico(sub); g = np.random.default_rng(seed); v = v*(1+g.uniform(-rough, rough, (len(v), 1))); P = v[t].reshape(-1, 3)
    f = np.cross(v[t[:,1]]-v[t[:,0]], v[t[:,2]]-v[t[:,0]]); f /= np.linalg.norm(f, axis=1, keepdims=True); f *= np.sign((f*v[t].mean(1)).sum(1, keepdims=True)); N = np.repeat(f, 3, 0)*(1-soft)+P*soft
    return P, N/np.linalg.norm(N, axis=1, keepdims=True), np.arange(len(P)).reshape(-1, 3)

def blades(seed, count, height, spread, width=.035, lean=.35):
    """草の株。1本につき三角形1枚 (質感の側で両面を描く)。"""
    g = np.random.default_rng(seed); P, N, T = [], [], []
    for i in range(count):
        a, d = g.uniform(0, 2*math.pi), spread*math.sqrt(g.uniform()); x, z = math.cos(a)*d, math.sin(a)*d; h = height*g.uniform(.6, 1.1); b = g.uniform(0, 2*math.pi); w = np.array([math.cos(b), 0, math.sin(b)])*width/2; l = np.array([math.cos(a), 0, math.sin(a)])*lean*h*g.uniform(.3, 1.2)
        q = [np.array([x, 0, z])-w, np.array([x, 0, z])+w, np.array([x, h, z])+l]; nn = np.cross(q[1]-q[0], q[2]-q[0]); nn /= np.linalg.norm(nn)
        k = len(P); P += q; N += [nn*(1 if nn[1] >= 0 else -1)]*3; T.append((k, k+1, k+2))
    return np.array(P), np.array(N), np.array(T)
