"""箱や筒を組んだモデルに、部品ごとの素材 (木・塗装・金属・布など) を持たせる。geo.py の Mesh を拡張する。"""
import math, numpy as np
import geo; from geo import *
from sdf import noise, fbm, ridge, ss, V, F
PART = []            # 部品の番号 → 向き・大きさ・色の名前
def _raw(s, p, n, u, t, a=None):
    p, n, u, t = np.asarray(p, float), np.asarray(n, float), np.asarray(u, float), np.asarray(t, int).reshape(-1, 3); b, c, d = p[t[:,0]], p[t[:,1]], p[t[:,2]]; f = np.cross(c-b, d-b); ok = np.linalg.norm(f, axis=1) > 1e-10; t, f = t[ok], f[ok]
    flip = (f*(n[t[:,0]]+n[t[:,1]]+n[t[:,2]])).sum(1) < 0; t = t.copy(); t[flip] = t[flip][:, ::-1]; a = np.c_[np.full(len(p), -1.), np.zeros((len(p),3))] if a is None else a
    s.p.append(p); s.n.append(n); s.u.append(u); s.t.append(t+s.k); s.at = getattr(s, 'at', [])+[a]; s.k += len(p); return s
def _add(s, prim, color, pos=(0,0,0), r=(0,0,0), scale=(1,1,1), shade=None, up=0.):
    p, n, t = prim; R = rot(*r); sc = np.array(scale, float); q = p*sc; c = (q.max(0)+q.min(0))/2; H = np.maximum(np.ptp(q, axis=0)/2, 1e-4); m = (n/sc)@R.T; m /= np.linalg.norm(m, axis=1, keepdims=True)
    PART.append(dict(R=R, H=H, color=color, boxy=len(p) == 24)); return s.raw(q@R.T+np.array(pos, float), m, np.zeros((len(p),2)), t, np.c_[np.full(len(p), len(PART)-1.), q-c])
def _merge(s, o, pos=(0,0,0), ry=0, scale=1., rx=0, rz=0):
    p, n, u, t = o.arrays(); a = np.concatenate(o.at).copy(); R = rot(rx, ry, rz)
    for i in np.unique(a[:,0]):
        if i >= 0: PART.append(dict(PART[int(i)], R=R@PART[int(i)]['R'])); a[a[:,0] == i, 0] = -1000-len(PART)+1
    a[a[:,0] <= -1000, 0] = -1000-a[a[:,0] <= -1000, 0]; return s.raw(p*scale@R.T+np.array(pos, float), n@R.T, u, t, a)
Mesh.raw, Mesh.add, Mesh.merge = _raw, _add, _merge

KIND = {}
for k, v in {'wood': 'wood wood2 wood3 bark door counter2', 'paint': 'barrel bin mail cone fridge car car2 bus lampred white cut trim', 'metal': 'metal metal2 chrome', 'rust': 'rust', 'cloth': 'fabric1 fabric2 sheet pillow blanket rug1 rug2', 'stone': 'stone curb plaster counter rock rock2', 'plain': 'black tire glass glass2 lampwarm book1 book2 book3 leaf1 leaf2 flower1 flower2 line'}.items():
    for c in v.split(): KIND[c] = k
RGB = {**{k: np.array(v, F)/255 for k, v in COLORS.items()}, 'wood': V(.50,.36,.23), 'wood2': V(.36,.255,.165), 'wood3': V(.58,.44,.29), 'barrel': V(.20,.36,.40), 'chrome': V(.62,.63,.64), 'cut': V(.24,.20,.17), 'cone': V(.80,.34,.12), 'lampred': V(.60,.12,.09), 'fridge': V(.76,.77,.73), 'bin': V(.22,.32,.24)}
RUST = V(.36,.19,.10); RUST2 = V(.24,.12,.07); DUST = V(.40,.34,.26)
lerp = lambda a, b, t: a+(b-a)*np.clip(t, 0, 1)[:,None]
def paint_parts(P, N, L, pid, base_y=0.):
    """点ごとの 色・つや・凹凸の高さ(m)・丸めた法線。"""
    n = len(P); col = np.zeros((n,3), F); gl = np.full(n, .12, F); ht = np.zeros(n, F); No = N.copy(); big, mid, fine = fbm(P, 3, 3, 1), fbm(P, 14, 3, 2), noise(P, 55, 3)
    for i in np.unique(pid):
        m = pid == i; q = PART[i]; R, H, c = q['R'], q['H'], q['color']; k = KIND[c]; l = L[m].astype(F); nl = N[m]@R; ax = np.abs(nl).argmax(1); g = np.random.default_rng(i*7+3); sd = int(g.integers(40)); r = min(.012, H.min()*.6); e = H[None]-np.abs(l); fe = np.where(np.arange(3)[None] == ax[:,None], 9., e); ed = fe.min(1)
        if q['boxy']: b = nl+np.sign(l)*np.clip(1-fe/r, 0, 1)**1.5*.9; b /= np.linalg.norm(b, axis=1, keepdims=True); No[m] = b@R.T
        C = np.tile(RGB[c], (m.sum(),1)); M, B, f = mid[m], big[m], fine[m]; wear = np.clip(1-ed/.011, 0, 1)*(q['boxy'])*np.clip(.55+1.1*M, 0, 1); y = P[m,1]-base_y; low = ss(.45,.0,y)
        if k == 'wood':
            o = np.argsort(-H); s = np.stack([l[:,o[0]]*2.2, l[:,o[1]]*24, l[:,o[2]]*24], 1)+g.uniform(0, 50, 3).astype(F); w = noise(s, 1., sd); s2 = s*V(3.5,2.6,2.6); fib = noise(s2, 1., sd+1); C = C*(g.uniform(.84,1.14)*(1+.34*w+.16*fib))[:,None]*(1+V(.03,0,-.04)*g.uniform(-1,1)); kn = np.exp(-(noise(s*V(.8,.12,.12), 1., sd+2)-.93)**2/.004); C = C*(1-.45*kn)[:,None]
            C[ax == o[0]] *= .72; C = lerp(C, V(.60,.50,.38), wear*.75); C = lerp(C, V(.20,.16,.11), low*(.35+.5*M)); C = lerp(C, V(.36,.36,.31), np.clip(B*.9-.1, 0, .35)); ht[m] = .0012*w+.0007*fib-.0012*kn; gl[m] = .14
        elif k in ('paint','rust'):
            z = (1. if k == 'rust' else 0)+np.clip(fbm(P[m], V(9,5,9), 4, 9)*1.5-.42+.5*low+.55*wear, 0, 1)*{'white': .4, 'fridge': .5, 'cut': 0, 'trim': 0, 'cone': 0}.get(c, 1.); z = ss(.25,.55,z); dr = np.clip(noise(P[m], V(38,2.2,38), 12)*1.6-.75, 0, 1)*.5*(np.abs(N[m,1]) < .5); C = C*(1+.10*B+.07*M)[:,None]
            if c in ('cut','trim'): C = lerp(C*(1+.1*f)[:,None], V(.35,.29,.22), np.clip(M*.9-.05, 0, .5)+.25*wear); gl[m] = .1
            else: C = lerp(C, DUST, np.clip(low*.7*(.5+M)+.35*np.clip(N[m,1], 0, 1)*(.4+M), 0, .7)); C = lerp(C, RUST2*1.1, dr*(c not in ('cone','white'))); C = lerp(C, RUST*(1+.35*fbm(P[m], 30, 2, 5))[:,None], z); ht[m] = -.0012*z+.0006*z*f; gl[m] = np.where(z > .4, .08, .42)
        elif k == 'metal': C = C*(1+.12*M+.06*f)[:,None]; z = ss(.35,.7,np.clip(fbm(P[m], 12, 3, 4)*1.3+.35*low, 0, 1))*(c != 'chrome'); C = lerp(C, RUST, z*.85); C = lerp(C, V(.7,.7,.7), wear*.5); gl[m] = np.where(z > .5, .1, .75 if c == 'chrome' else .5)
        elif k == 'cloth': wv = np.sin(l[:,0]*260)*np.sin(l[:,2]*260); C = C*(1+.10*M+.12*B+.05*f+.03*wv)[:,None]; C = lerp(C, V(.30,.24,.18), np.clip(M*1.1-.25, 0, .45)); ht[m] = .0015*M; gl[m] = .05
        elif k == 'stone': C = C*(1+.13*M+.10*B+.10*f)[:,None]; C = lerp(C, V(.24,.25,.20), np.clip(M*1.3-.25+.3*low, 0, .5)); C = lerp(C, V(.72,.70,.64), wear*.4); ht[m] = .002*M+.0012*f; gl[m] = .1
        else: C = C*(1+.12*M+.08*f)[:,None]*(g.uniform(.85,1.12) if 'book' in c else 1); gl[m] = {'glass': .9, 'glass2': .85, 'lampwarm': .5}.get(c, .2); C = lerp(C, DUST, np.clip(low*.5*(.4+M), 0, .5)*(c in ('tire','black'))); C = lerp(C, V(.55,.52,.46), wear*.35*('book' in c))
        col[m] = C
    return np.clip(col, 0, 1), gl, ht, No
