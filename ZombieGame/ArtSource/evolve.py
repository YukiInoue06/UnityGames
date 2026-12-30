"""レベルが上がったゾンビの体。元の体を太らせ (bulk)、骨のとげ、角、爪、光るこぶを生やす (growth)。
服や顔の絵は元の体のものをそのまま使うので、5人のだれでも、どの色違いでも進化できる。"""
import numpy as np
from rig import IX, J
from sdf import SH, EL, WR, AD, AN, HIP, KN, AK
STAGES = (2, 3); SIZE = {1: 1., 2: 1.08, 3: 1.2}; TEX = 'Growth'        # 段階、体の大きさ、生えた物の絵の名前
A3 = lambda *v: np.array(v, float); SH, EL, WR, HIP, KN, AK = map(lambda v: A3(*v), (SH, EL, WR, HIP, KN, AK)); AD, AN = AD.astype(float), AN.astype(float)
ss = lambda a, b, x: (t := np.clip((x-a)/(b-a), 0, 1))*t*(3-2*t); unit = lambda v: v/np.linalg.norm(v, axis=-1, keepdims=True)
# 段階ごとの太り方 (元の太さに足す割合)。腕は (左, 右)
BULK = {2: dict(arm=(.42,.42), chest=.10, belly=.10, hump=.30, neck=.35, leg=.14), 3: dict(arm=(.62,1.15), chest=.24, belly=.26, hump=.75, neck=.75, leg=.34)}
def bulk(P, stage):
    """立った姿勢の点を、太った体の上の点に移す。"""
    if stage < 2: return P
    k = BULK[stage]; P = np.array(P, float); P = P[None] if (one := P.ndim == 1) else P
    side = np.where(P[:,0] < 0, -1., 1.); Q = P*np.stack([side, side*0+1, side*0+1], 1); d = Q-SH; t = d@AD; r = d-np.outer(t, AD); rad = np.linalg.norm(r, axis=1); arm = ss(-.05,.07,t)*ss(.21,.14,rad)
    y = Q[:,1]; hi = np.interp(y, [.95,1.12,1.28,1.42,1.49,1.56], [0,.45,.9,1,.55,0]); hi = hi+(1-hi)*arm; fat = np.interp(y, [.82,.95,1.08,1.22,1.34], [0,.6,1,.5,0])*(1-arm)
    out = r*(arm*np.where(side < 0, *k['arm'])*np.interp(t, [0,.09,.2,.275,.38,.5,.56,.64,.78], [.75,1,.8,.62,1.05,.55,.6,.85,.55]))[:,None]
    out[:,0] += np.minimum(Q[:,0], .19)*(k['chest']*hi+k['belly']*.6*fat); z = Q[:,2]; out[:,2] += (1-arm)*np.where(z > 0, z*(k['chest']*.8*hi+k['belly']*fat), z*(k['hump']*np.exp(-((y-1.36)/.12)**2)*(y < 1.56)+k['belly']*.5*fat))
    n = np.exp(-((y-1.5)/.045)**2)*ss(.13,.09,np.hypot(Q[:,0], z+.02))*k['neck']; out[:,0] += Q[:,0]*n; out[:,2] += (z+.02)*n
    for a, b, w in ((HIP, KN, 1.), (KN, AK, .8)):
        e = unit(b-a); l = np.linalg.norm(b-a); d = Q-a; s = d@e; rr = d-np.outer(s, e); out += rr*(np.interp(s/l, [-.05,.3,.75,1.02], [0,1,.55,0])*w*k['leg']*(y < .95))[:,None]
    P = (Q+out)*np.stack([side, side*0+1, side*0+1], 1); return P[0] if one else P

class Growth:
    def __init__(s): s.P, s.N, s.U, s.T, s.B, s.W, s.n = [], [], [], [], [], [], 0
    def grid(s, P, U, bones):
        """P: (長さ方向, まわり, 3)。まわりの最後の列は、最初の列と同じ場所。"""
        a, b = P.shape[:2]; i = (np.arange(a-1)[:,None]*b+np.arange(b-1)).ravel(); T = np.concatenate([np.stack([i, i+b, i+b+1], 1), np.stack([i, i+b+1, i+1], 1)]); q = P.reshape(-1,3); w = (np.arange(a)[:,None]*b+np.arange(b) % (b-1)).ravel()          # w: つなぎ目を1つにした番号
        f = np.cross(q[T[:,1]]-q[T[:,0]], q[T[:,2]]-q[T[:,0]]); n = np.zeros_like(q); [np.add.at(n, w[T[:,j]], f) for j in range(3)]; n = n[w]; tip = np.linalg.norm(n, axis=1) < 1e-12; n[tip] = [0,1,0]; T = T[np.linalg.norm(f, axis=1) > 1e-10]
        s.P.append(q); s.N.append(unit(n)); s.U.append(U.reshape(-1,2)); s.T.append(T+s.n); s.n += len(q); idx = [IX[k] for k in bones][:4]; B = np.zeros((len(q),4), int); W = np.zeros((len(q),4)); B[:,:len(idx)] = idx; W[:,:len(idx)] = 1/len(idx); s.B.append(B); s.W.append(W)
    def horn(s, at, to, length, r, bones, bend=(0,0,0), k=7, rings=7, flat=1., root=.35):
        """atから生えて、toの向きへ伸び、bendの方へ曲がる、先のとがった骨。根元は、裂けて盛り上がった肉になっている。"""
        t = np.linspace(0, 1, rings)**.85; to = unit(A3(*to)); s.along(A3(*at)-to*length*.10+length*(np.outer(t, to)+np.outer(t*t, A3(*bend))), t, r, bones, k, flat, root)
    def along(s, c, t, r, bones, k=7, flat=1., root=.35):
        """点の列cに沿って伸びる骨。tは、根元を0、先を1とした長さの割合。"""
        d = unit(np.gradient(c, axis=0)); x = unit(np.cross(d, unit(d[0]+A3(.31,.17,.52)))); y = np.cross(d, x)
        R = r*np.interp(t, [0,.13,.24,.45,.75,1], [1+root,1+root,1,.80,.45,0]); a = np.linspace(0, 2*np.pi, k+1); P = c[:,None]+R[:,None,None]*(np.cos(a)[None,:,None]*x[:,None]+flat*np.sin(a)[None,:,None]*y[:,None]); s.grid(P[:,::-1], np.stack(np.broadcast_arrays(a/(2*np.pi)*.70+.02, .02+.96*t[:,None]), -1), bones)
    def boil(s, at, out, r, bones, rings=6, k=9, tall=1., u=(.76,.98), v=1.):
        """outの向きへふくらんだ、光るこぶ。"""
        out = unit(A3(*out)); x = unit(np.cross(out, A3(.3,.9,.2))); y = np.cross(out, x); h = np.linspace(0, np.pi*.62, rings); a = np.linspace(0, 2*np.pi, k+1); P = A3(*at)+r*(np.cos(h)[:,None,None]*tall*out+np.sin(h)[:,None,None]*(np.cos(a)[None,:,None]*x+np.sin(a)[None,:,None]*y)); s.grid(P, np.stack(np.broadcast_arrays(u[0]+(u[1]-u[0])*a/(2*np.pi), .02+.96*v*h[:,None]/h[-1]), -1), bones)
    def done(s): return dict(P=np.concatenate(s.P), N=np.concatenate(s.N), U=np.concatenate(s.U), T=np.concatenate(s.T), B=np.concatenate(s.B), W=np.concatenate(s.W))

def growth(stage):
    """体から生えている物。体の上の場所は、太る前の体で決める。"""
    g = Growth(); big = stage == 3; at = lambda p: bulk(A3(*p), stage)
    for name, s in (('Left', -1), ('Right', 1)):
        m = A3(s,1,1); up = f'{name} Upper Arm'; low = f'{name} Lower Arm'; fin = f'{name} Fingers'; sh = (f'{name} Shoulder', up); heavy = 1.25 if big and s > 0 else 1.; h = lambda p, d, l, r, b, bend=(0,0,0), **k: g.horn(at(A3(*p)*m), A3(*d)*m, l, r, b, A3(*bend)*m, **k)
        g.boil(at(A3(.032,1.6585,.0755)*m), A3(.12,.02,1)*m, .0185, ('Head',), 4, 8, .85, u=(.76,.98), v=.35)         # 光る目
        o = WR+AD*.035; F = np.stack([AN, -AD, A3(0,0,1)], 1); tip = lambda z, l: (o+F@A3(-.012-.01,-.078-l,z*1.15), o+F@A3(-.022,-.078-l*2.05,z*1.1))          # 指先の爪
        for z, l in zip((.03,.01,-.01,-.03), (.036,.041,.039,.031)): a, b = tip(z, l); h(a+(b-a)*.62, b-a+AN*.004, (.17 if big else .10)*heavy, (.0125 if big else .0105)*heavy, (fin,), -AN*.32, k=5, rings=5, root=.12)
        h(o+F@A3(-.022,-.068,.0595), F@A3(-.35,-1,.1), (.13 if big else .08)*heavy, .0115*heavy, (f'{name} Hand',), -AN*.25, k=5, rings=5, root=.12)
        # 肩
        for d, l, r, b in (((.45,1,-.05), .17, .023, (.12,.0,-.1)), ((1,.62,.15), .13, .020, (.0,.15,0)), ((.75,.7,-.8), .13, .020, (0,.15,-.05))): h(SH+A3(.005,.045,0)+unit(A3(*d))*.03, d, l*(1.75 if big else 1.)*heavy, r*(1.6 if big else 1.)*heavy, sh, b)
        # 背中の2列
        rows = ((1.45,.27,.034),(1.35,.33,.038),(1.24,.27,.034),(1.12,.19,.028)) if big else ((1.43,.17,.021),(1.31,.19,.023),(1.19,.14,.019))
        for y, l, r in rows: h((.078,y,-.105), (.42,.42,-1), l, r, ('Chest',) if y > 1.2 else ('Spine',), (0,.22,.05))
        # ひじから後ろへ
        h(EL+A3(0,.0,-.035), -AD*.55+A3(0,0,-1), (.24 if big else .13)*heavy, (.028 if big else .019)*heavy, (low,), -AD*.15)
        if not big: continue
        for t, l in ((.07,.17),(.13,.20),(.195,.15)): h(EL+AD*t+AN*.035, AN-AD*.45, l*heavy, .024*heavy, (low,), -AD*.22, flat=.55)          # 前腕の刃
        h((.055,1.735,.035), (.75,.75,.15), .40, .034, ('Head',), (.05,.55,-.25), k=8, rings=10)                 # 角
        h((.020,1.562,.078), (.25,1,.75), .075, .0085, ('Head',), (0,.2,-.25), k=5, rings=5)                       # 下あごの牙
        for y in (1.375,1.285,1.20):          # 胸を前から包む、骨のよろい
            q = np.linspace(1.9,.16,9); g.along(np.array([at(A3(.215*np.sin(a), y+.03*np.cos(a*1.6)-.03, .163*np.cos(a))*m) for a in q]), np.linspace(0, 1, 9), .027, ('Chest',), 6, .75)
        h(KN+A3(.0,.01,.055), (.15,.55,1), .13, .024, (f'{name} Lower Leg',), (0,.25,0))
    if big:
        for p, d, r, b in (((0,1.47,-.09), (0,.6,-1), .058, ('Chest',)), ((-.16,1.40,-.085), (-.4,.5,-1), .047, ('Chest',)), ((.12,1.30,-.12), (.4,.1,-1), .050, ('Chest',)), ((.12,1.475,.0), (.3,1,.1), .040, ('Chest',)), ((-.09,1.465,.03), (-.3,1,.5), .034, ('Chest',)), ((.255,1.375,.045), (.5,.3,1), .050, ('Right Upper Arm',)), ((.31,1.29,-.05), (.6,.1,-1), .044, ('Right Upper Arm',)), ((.395,1.155,.045), (.3,.2,1), .044, ('Right Lower Arm',)), ((.44,1.08,-.045), (.4,0,-1), .036, ('Right Lower Arm',)), ((-.275,1.33,-.05), (-.4,.2,-1), .036, ('Left Upper Arm',)), ((-.10,1.03,-.10), (-.3,0,-1), .044, ('Spine',)), ((.115,.78,-.075), (.4,.1,-1), .040, ('Right Upper Leg',))): g.boil(at(p), d, r*1.15, b, tall=.72)
    return g.done()

def textures(n=256):
    """生えた物の絵と、光る所の絵。左側は骨 (下が根元、上が先)、右側はこぶ (下がまん中、上がふち)。"""
    from scipy.ndimage import gaussian_filter; G = np.random.default_rng(12); C = lambda *a: np.array(a, float); no = lambda *s: (q := gaussian_filter(G.standard_normal((n,n)), s, mode='wrap'))/q.std(); mix = lambda a, b, w: a+(b-a)*np.clip(w, 0, 1)[...,None]
    v = 1-(np.arange(n)[:,None]+.5)/n*np.ones(n); u = (np.arange(n)[None]+.5)/n*np.ones((n,1)); streak, blot, fine = no(34,1.6), no(9,6), no(1.2,1.2)
    b = mix(C(232,216,176), C(176,150,104), .35+.30*streak+.18*blot); b = mix(b, C(74,56,44), ss(.72,1.0,v+.03*streak)*.85); b = mix(b, C(126,34,26), ss(.40,.17,v+.035*blot+.03*streak)); b = mix(b, C(74,18,20), ss(.17,.05,v+.02*blot)); b = b*(1+.05*fine)[...,None]
    hot = ss(.52,.16,v+.05*blot); vein = np.clip(1-np.abs(no(7,5))/.16, 0, 1)*ss(.12,.3,v); p = mix(C(84,34,38), C(136,120,52), ss(.80,.42,v+.05*blot)); p = mix(p, C(96,150,40), hot); p = mix(p, C(58,84,24), vein*.7); glow = np.clip(ss(.48,.02,v+.05*blot)*(1-.8*vein), 0, 1)
    c = np.where((u < .74)[...,None], b, p); e = np.where((u < .74)[...,None], 0, glow[...,None]*C(74,214,34)); return [np.clip(a, 0, 255).astype('u1') for a in (c, e)]
if __name__ == '__main__':
    from PIL import Image
    for a, k in zip(textures(), ('', 'Glow')): Image.fromarray(a).save(TEX+k+'.png')
    for s in STAGES: g = growth(s); print('stage', s, 'verts', len(g['P']), 'tris', len(g['T']))
