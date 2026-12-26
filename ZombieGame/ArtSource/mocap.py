"""人の動きの記録 (BVH) を読み、このゲームの骨組みに移し替える道具。

動きは Motion(q, hips) で表す。q[コマ, 骨] は親から見た回転 (x,y,z,w)、hips[コマ] は腰の位置。1秒60コマ。
"""
import numpy as np, copy
from rig import NAMES, PARENT, J, IX, AD, KNU, SIDES
FPS = 60; UNIT = .056444; FLIP = np.diag([-1., 1, 1]); OFF = np.array([J[i]-(J[p] if p >= 0 else 0) for i, p in enumerate(PARENT)])
SOURCE = {'Hips': 'Hips', 'Spine': 'LowerBack', 'Chest': 'Spine1', 'Neck': 'Neck1', 'Head': 'Head', **{f'{s} {k}': s+v for s, _ in SIDES for k, v in (('Shoulder','Shoulder'),('Upper Arm','Arm'),('Lower Arm','ForeArm'),('Hand','Hand'),('Upper Leg','UpLeg'),('Lower Leg','Leg'),('Foot','Foot'),('Toes','ToeBase'))}}
unit = lambda v: v/np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)

# ---- 回転 ----
def euler(order, a):
    a = np.radians(np.asarray(a, float)); R = np.broadcast_to(np.eye(3), a.shape[:-1]+(3,3))
    for k, ax in enumerate(order):
        c, s = np.cos(a[...,k]), np.sin(a[...,k]); i = 'XYZ'.index(ax); j, l = (i+1) % 3, (i+2) % 3; r = np.zeros(a.shape[:-1]+(3,3)); r[...,i,i] = 1; r[...,j,j] = r[...,l,l] = c; r[...,j,l] = -s; r[...,l,j] = s; R = R@r
    return R
def rot(x=0, y=0, z=0): return euler('YXZ', [y, x, z])          # Unityの Quaternion.Euler と同じ
def mat(q):
    x, y, z, w = np.moveaxis(q, -1, 0); return np.stack([1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w), 2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w), 2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)], -1).reshape(q.shape[:-1]+(3,3))
def quat(R):
    m = R.reshape(-1,3,3); t = np.trace(m, axis1=1, axis2=2); K = np.stack([m[:,0,0]-m[:,1,1]-m[:,2,2], m[:,1,1]-m[:,0,0]-m[:,2,2], m[:,2,2]-m[:,0,0]-m[:,1,1], t], 1); i = K.argmax(1); q = np.zeros((len(m),4)); n = np.arange(len(m)); s = np.sqrt(np.maximum(K[n,i]+1, 1e-12))*2; q[n,i] = s/4
    for a in range(3):
        k = i == a; b, c = (a+1) % 3, (a+2) % 3; q[k,b] = (m[k,b,a]+m[k,a,b])/s[k]; q[k,c] = (m[k,c,a]+m[k,a,c])/s[k]; q[k,3] = (m[k,c,b]-m[k,b,c])/s[k]
        q[i == 3, a] = (m[i == 3, c, b]-m[i == 3, b, c])/s[i == 3]
    return q.reshape(R.shape[:-2]+(4,))
def mul(a, b): return quat(mat(a)@mat(b))
def slerp(a, b, t):
    t = np.asarray(t, float); t = t.reshape(t.shape+(1,)*(a.ndim-t.ndim)); d = (a*b).sum(-1, keepdims=True); b = np.where(d < 0, -b, b); d = np.clip(np.abs(d), 0, 1); th = np.arccos(d); s = np.sin(th); near = s < 1e-4; s = np.where(near, 1, s)
    return unit(np.where(near, a*(1-t)+b*t, (np.sin((1-t)*th)*a+np.sin(t*th)*b)/s))
def between(a, b):
    """向きaを向きbに重ねる、いちばん小さい回転。"""
    a, b = np.broadcast_arrays(unit(a), unit(b)); v = np.cross(a, b); c = (a*b).sum(-1); K = np.zeros(a.shape[:-1]+(3,3)); K[...,0,1], K[...,0,2], K[...,1,0], K[...,1,2], K[...,2,0], K[...,2,1] = -v[...,2], v[...,1], v[...,2], -v[...,0], -v[...,1], v[...,0]; return np.eye(3)+K+K@K/np.maximum(1+c, 1e-6)[...,None,None]

# ---- 記録を読む ----
class Bvh:
    """すべての関節の、部屋から見た位置 p と回転 R。最初のコマは両腕を横に広げた基準の姿勢。"""
    def __init__(s, path):
        t = open(path).read().split(); s.names, s.par, off, ch, st, i, cur = [], [], [], [], [], 0, -1
        while t[i] != 'MOTION':
            k = t[i]
            if k in ('ROOT','JOINT','End'): s.names.append(t[i+1] if k != 'End' else s.names[cur]+'End'); s.par.append(st[-1] if st else -1); off.append(None); ch.append([]); cur = len(s.names)-1; i += 2; continue
            if k == '{': st.append(cur)
            if k == '}': st.pop()
            if k == 'OFFSET': off[cur] = [float(x) for x in t[i+1:i+4]]; i += 4; continue
            if k == 'CHANNELS': ch[cur] = t[i+2:i+2+int(t[i+1])]; i += 2+int(t[i+1]); continue
            i += 1
        s.n = n = int(t[i+2]); s.dt = float(t[i+5]); D = np.array(t[i+6:], float).reshape(n, -1); c = 0; s.R = np.zeros((n,len(s.names),3,3)); s.p = np.zeros((n,len(s.names),3))
        for j, h in enumerate(ch):
            v = D[:,c:c+len(h)]; c += len(h); o = np.tile(np.array(off[j], float), (n,1)); r = [k for k, x in enumerate(h) if 'rot' in x]; p = s.par[j]
            for k, x in enumerate(h):
                if 'pos' in x: o[:,'XYZ'.index(x[0])] += v[:,k]
            R = euler([h[k][0] for k in r], v[:,r]) if r else np.broadcast_to(np.eye(3), (n,3,3)); s.R[:,j] = R if p < 0 else s.R[:,p]@R; s.p[:,j] = o if p < 0 else s.p[:,p]+np.einsum('nij,nj->ni', s.R[:,p], o)
        s.p = s.p@FLIP*UNIT; s.R = FLIP@s.R@FLIP; s.ix = {k: i for i, k in enumerate(s.names)}          # 右手系 → 左手系
    def __getitem__(s, k): return s.p[:,s.ix[k]]

# ---- 動き ----
class Motion:
    def __init__(s, q, hips): s.q, s.hips = np.array(q, float), np.array(hips, float)
    def __len__(s): return len(s.q)
    def copy(s): return copy.deepcopy(s)
    def world(s):
        """骨ごとの、体の根元から見た回転と位置。"""
        L = mat(s.q); R = np.zeros_like(L); p = np.zeros(L.shape[:2]+(3,))
        for i, a in enumerate(PARENT): R[:,i] = L[:,i] if a < 0 else R[:,a]@L[:,i]; p[:,i] = s.hips if a < 0 else p[:,a]+np.einsum('nij,j->ni', R[:,a], OFF[i])
        return R, p
    def set_world(s, R): s.q = quat(np.stack([R[:,i] if a < 0 else np.swapaxes(R[:,a], 1, 2)@R[:,i] for i, a in enumerate(PARENT)], 1)); return s
    def cut(s, a, b): return Motion(s.q[a:b], s.hips[a:b])
    def resample(s, n, loop=False):
        """コマ数を変える。loopなら、最後のコマの次は最初のコマに戻る。"""
        t = np.linspace(0, len(s) if loop else len(s)-1, n, endpoint=not loop); i = np.floor(t).astype(int); f = t-i; j = (i+1) % len(s) if loop else np.minimum(i+1, len(s)-1); return Motion(slerp(s.q[i], s.q[j], f), s.hips[i]+(s.hips[j]-s.hips[i])*f[:,None])
    def at(s, frames):
        """小数のコマ番号の列で取り出す。速さに緩急を付けるときに使う。"""
        t = np.clip(frames, 0, len(s)-1.0001); i = t.astype(int); f = t-i; return Motion(slerp(s.q[i], s.q[i+1], f), s.hips[i]+(s.hips[i+1]-s.hips[i])*f[:,None])
    def mirror(s):
        """左右を入れ替える。"""
        o = [IX[k.replace('Left','@').replace('Right','Left').replace('@','Right')] for k in NAMES]; return Motion(s.q[:,o]*[1,-1,-1,1], s.hips*[-1,1,1])
    def turn(s, deg): s.q[:,0] = quat(rot(y=deg)@mat(s.q[:,0])); s.hips = s.hips@rot(y=deg).T; return s
    def add(s, bone, x=0, y=0, z=0, w=1.):
        """骨を、親の向きを基準に余分に回す。数でも、コマごとの列でもよい。"""
        a = np.stack(np.broadcast_arrays(*[np.asarray(v, float)*w for v in (y, x, z)], np.zeros(len(s)))[:3], -1); i = IX[bone]; s.q[:,i] = quat(euler('YXZ', a)@mat(s.q[:,i])); return s
    def smooth(s, sigma, bones=None, loop=False):
        from scipy.ndimage import gaussian_filter1d as g; ix = range(len(NAMES)) if bones is None else [IX[b] for b in bones]; m = 'wrap' if loop else 'nearest'
        for i in ix: q = s.q[:,i].copy(); d = (q[1:]*q[:-1]).sum(1) < 0; q[1:][np.cumsum(d) % 2 == 1] *= -1; s.q[:,i] = unit(g(q, sigma, axis=0, mode=m))
        return s
def blend(a, b, w, bones=None):
    """aにbを割合wで混ぜる。bonesを指定すると、その骨だけ。"""
    m = a.copy(); w = np.broadcast_to(np.asarray(w, float), (len(a),)); ix = list(range(len(NAMES))) if bones is None else [IX[k] for k in bones]; m.q[:,ix] = slerp(a.q[:,ix], b.q[:,ix], w)
    if bones is None: m.hips = a.hips+(b.hips-a.hips)*w[:,None]
    return m
def reach(m, side, chain, goal, w=1.):
    """手首か足首がgoalに届くように、肩と肘 (股と膝) の角度を直す。"""
    a, b, c = [IX[f'{side} {k}'] for k in chain]; R, p = m.world(); H, K, E = p[:,a], p[:,b], p[:,c]; l1, l2 = np.linalg.norm(OFF[b]), np.linalg.norm(OFF[c]); g = E+(goal-E)*np.broadcast_to(w, (len(m),))[:,None]; d = g-H; n = np.clip(np.linalg.norm(d, axis=1), .12, l1+l2-.0015); u = unit(d); g = H+u*n[:,None]
    v = K-H; v = v-(v*u).sum(1, keepdims=True)*u; f = R[:,a]@np.array([0,0,1. if 'Leg' in chain[0] else -1.]); v = unit(v+(.08 if 'Leg' in chain[0] else .03)*(f-(f*u).sum(1, keepdims=True)*u)); x = (l1*l1-l2*l2+n*n)/(2*n); k = H+u*x[:,None]+v*np.sqrt(np.maximum(l1*l1-x*x, 0))[:,None]
    keep = R[:,c].copy(); D1 = between(K-H, k-H); D2 = between(np.einsum('nij,nj->ni', D1, E-K), g-k); W = R.copy(); W[:,a] = D1@R[:,a]; W[:,b] = D2@D1@R[:,b]; L = lambda i: np.swapaxes(W[:,PARENT[i]], 1, 2)@W[:,i]; m.q[:,a] = quat(L(a)); m.q[:,b] = quat(L(b)); W[:,c] = keep; m.q[:,c] = quat(L(c)); return m
LEG = ('Upper Leg','Lower Leg','Foot'); ARM = ('Upper Arm','Lower Arm','Hand')
def retarget(path, t0, t1, face=None):
    """記録の t0〜t1秒を、このゲームの骨組みの動きにする。faceは正面にする向き (度)。なければ進む方向。"""
    b = Bvh(path); f = np.arange(int(t0/b.dt)+1, min(int(t1/b.dt)+1, b.n), round(1/FPS/b.dt)); n = len(f); src = lambda k: b[k][f]; W = np.zeros((n,len(NAMES),3,3)); T = lambda k: b[k][0]
    child = {'Upper Arm': 'ForeArm', 'Lower Arm': 'Hand', 'Upper Leg': 'Leg', 'Lower Leg': 'Foot'}
    for i, k in enumerate(NAMES):
        if k not in SOURCE: W[:,i] = W[:,PARENT[i]]; continue
        j = b.ix[SOURCE[k]]; D = b.R[f,j]@b.R[0,j].T; s, _, part = k.partition(' '); A = np.eye(3); part = 'Lower Arm' if part == 'Hand' else part
        if part in child: e = IX[f'{s} '+{'Upper Arm': 'Lower Arm', 'Lower Arm': 'Hand', 'Upper Leg': 'Lower Leg', 'Lower Leg': 'Foot'}[part]]; A = between(OFF[e], T(s+child[part])-T(SOURCE[f'{s} {part}']))
        W[:,i] = D@A
    leg = lambda s: np.linalg.norm(T(s+'Leg')-T(s+'UpLeg'))+np.linalg.norm(T(s+'Foot')-T(s+'Leg')); own = sum(np.linalg.norm(OFF[IX['Left '+k]]) for k in ('Lower Leg','Foot')); k = own/((leg('Left')+leg('Right'))/2)
    every = slice(1, None); ank = np.minimum(b['LeftFoot'][every,1], b['RightFoot'][every,1]); h0 = np.percentile(ank[ank > np.percentile(ank, .5)-.02], 6); fix = lambda p: p*k+[0, J[IX['Left Foot']][1]-h0*k, 0]
    c = fix((src('LeftUpLeg')+src('RightUpLeg'))/2); m = Motion(np.zeros((n,len(NAMES),4)), c-np.einsum('nij,j->ni', W[:,0], (OFF[IX['Left Upper Leg']]+OFF[IX['Right Upper Leg']])/2)); m.set_world(W); m.ankles = {s: fix(src(s+'Foot')) for s, _ in SIDES}
    for s, _ in SIDES: reach(m, s, LEG, m.ankles[s])
    for k in ('Left Foot','Right Foot'):          # 記録が乱れて足首が裏返っている所は、前後の向きから補う
        i = IX[k]; bad = np.abs(m.q[:,i,3]) < np.cos(np.radians(33)); bad = np.convolve(bad, np.ones(7), 'same') > 0; ok = np.flatnonzero(~bad)
        if bad.any() and len(ok): t = np.arange(n); j = np.clip(np.searchsorted(ok, t, 'right')-1, 0, len(ok)-1); u, v = ok[j], ok[np.minimum(j+1, len(ok)-1)]; m.q[:,i] = np.where(bad[:,None], slerp(m.q[u,i], m.q[v,i], np.clip((t-u)/np.maximum(v-u, 1), 0, 1)), m.q[:,i])
    if face is None: d = m.hips[-1]-m.hips[0]; face = np.degrees(np.arctan2(d[0], d[2]))
    m.turn(-face); m.hips[:,[0,2]] -= m.hips[0,[0,2]]; return m
def loop(m, lo, hi):
    """いちばんなめらかにつながる区間 (長さlo〜hi秒) を探し、最初と最後のずれを全体に散らして輪にする。"""
    R, p = m.world(); X = p-m.hips[:,None]*[1,0,1]; V = np.gradient(X, axis=0)*FPS*.12; F = np.concatenate([X, V], 2).reshape(len(m), -1); best = None
    for n in range(int(lo*FPS), min(int(hi*FPS), len(m)-2)+1):
        e = np.sqrt(((F[n:]-F[:-n])**2).mean(1)); i = int(e.argmin()); best = min(best or (9,), (e[i], i, n))
    err, i, n = best; a = m.cut(i, i+n+1); d = a.hips[-1]-a.hips[0]
    if np.hypot(d[0], d[2]) > .3: a.turn(-np.degrees(np.arctan2(d[0], d[2])))
    w = np.linspace(-.5, .5, n+1); one = np.zeros(4); one[3] = 1; inv = lambda q: q*[-1,-1,-1,1]; fwd, back = mul(inv(a.q[0]), a.q[-1]), mul(inv(a.q[-1]), a.q[0]); r = a.copy()
    for t in range(n+1): r.q[t] = mul(a.q[t], slerp(np.tile(one, (len(NAMES),1)), fwd if w[t] < 0 else back, abs(w[t])))          # 前半は終わりの姿勢へ、後半は始まりの姿勢へ寄せる
    move = a.hips[-1]-a.hips[0]; r.hips = a.hips-np.outer(w+.5, move); r = r.cut(0, n); r.hips[:,[0,2]] -= r.hips[:,[0,2]].mean(0); r.speed = np.hypot(move[0], move[2])*FPS/n; r.seam = err; return r
def phase(m, side='Left'):
    """その足がいちばん前に出た瞬間を、くり返しの始まりにそろえる。"""
    _, p = m.world(); i = int((p[:,IX[side+' Foot'],2]-m.hips[:,2]).argmax()); r = m.copy(); r.q, r.hips = np.roll(m.q, -i, 0), np.roll(m.hips, -i, 0); return r
