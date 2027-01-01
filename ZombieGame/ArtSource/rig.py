"""人の骨組みと、骨に合わせて皮膚が動く割合。Unityと同じ向き (Y上、+Zが正面)。右がx>0。"""
import numpy as np, sys
from scipy.sparse import coo_matrix, diags
from sdf import SH, EL, WR, AD, HIP, KN, AK, V, cone
import paint as pt
SIDES = (('Left', -1), ('Right', 1)); KNU = tuple(V(*WR)+AD*.108); TOE = (AK[0]+.008, .035, .075)
_mid = {'Hips': (None, (0,.94,0)), 'Spine': ('Hips', (0,1.03,-.005)), 'Chest': ('Spine', (0,1.21,-.01)), 'Neck': ('Chest', (0,1.475,-.02)), 'Head': ('Neck', (0,1.585,.0))}
_side = (('Shoulder','Chest',(.04,1.42,-.01)), ('Upper Arm','Shoulder',SH), ('Lower Arm','Upper Arm',EL), ('Hand','Lower Arm',WR), ('Fingers','Hand',KNU), ('Upper Leg','Hips',HIP), ('Lower Leg','Upper Leg',KN), ('Foot','Lower Leg',AK), ('Toes','Foot',TOE))
JOINTS = {**_mid, **{f'{n} {k}': (p if p in _mid else f'{n} {p}', (s*q[0], q[1], q[2])) for n, s in SIDES for k, p, q in _side}}      # 名前: (親, 立った姿勢での位置)
NAMES = list(JOINTS); PARENT = [NAMES.index(JOINTS[k][0]) if JOINTS[k][0] else -1 for k in NAMES]; J = np.array([JOINTS[k][1] for k in NAMES], float); IX = {k: i for i, k in enumerate(NAMES)}
BAT = ((.012, -.088, .012), (24, 0, 0))             # 右手から見た、バットの位置と向き (度)。バットは手元から+Zへ伸びる
GUN = ((.008, -.086, .014), (48, 0, 0))              # 右手から見た、銃の位置と向き (度)。銃口は+Zの先
PISTOL = ((.010, -.080, .020), (80, 0, 0))          # 右手から見た、拳銃の位置と向き (度)。腕をまっすぐ伸ばすと、銃口がその先を向く
def segments():
    """骨ごとの芯: (始点, 終点, 太さ)。"""
    s = {'Hips': ((0,.86,0), (0,.98,0), .135), 'Spine': ((0,1.05,0), (0,1.15,0), .135), 'Chest': ((0,1.24,0), (0,1.4,-.01), .14), 'Neck': ((0,1.48,-.02), (0,1.55,-.01), .055), 'Head': ((0,1.63,0), (0,1.76,0), .085)}
    for n, x in SIDES:
        m = V(x,1,1); a = lambda p, q, r: (tuple(np.asarray(p)*m), tuple(np.asarray(q)*m), r)
        s[n+' Shoulder'] = a((.07,1.41,-.01), (.15,1.42,-.008), .055); s[n+' Upper Arm'] = a(V(*SH)+AD*.03, EL, .06); s[n+' Lower Arm'] = a(EL, V(*WR)-AD*.01, .048); s[n+' Hand'] = a(V(*WR)+AD*.02, V(*WR)+AD*.09, .03); s[n+' Fingers'] = a(V(*WR)+AD*.125, V(*WR)+AD*.19, .025)
        s[n+' Upper Leg'] = a(V(*HIP)-V(0,.05,0), KN, .08); s[n+' Lower Leg'] = a(KN, V(*AK)+V(0,.03,0), .055); s[n+' Foot'] = a((AK[0],.05,-.05), (AK[0]+.006,.04,.055), .045); s[n+' Toes'] = a((AK[0]+.01,.03,.095), (AK[0]+.012,.03,.13), .042)
    return s
def weights(P, T, kind):
    """頂点ごとに、動きの元になる骨を4本まで選ぶ。関節では、となり合う骨の間でなめらかに移り変わる。"""
    sg = segments(); D = np.stack([cone(P.astype('f4'), sg[k][0], sg[k][1], sg[k][2], sg[k][2]) for k in NAMES], 1); gi, K = pt.group(P.astype('f4'), kind); on = lambda *g: np.isin(gi, [K.index(k) for k in K if k in g])
    for i, k in enumerate(NAMES):
        if k.startswith('Left'): D[P[:,0] > .02, i] = 9
        if k.startswith('Right'): D[P[:,0] < -.02, i] = 9
    arm = np.array([any(q in k for q in ('Arm','Hand','Fingers')) for k in NAMES]); leg = np.array(['Leg' in k or 'Foot' in k or 'Toes' in k for k in NAMES]); D[np.ix_(P[:,1] < .8, ~leg)] += .5; D[np.ix_((P[:,1] > .97) & (np.abs(P[:,0]) < .15), leg)] += .3
    W = np.exp(-(D-D.min(1, keepdims=True))/.022); W /= W.sum(1, keepdims=True)
    _, w = np.unique(P.round(4), axis=0, return_inverse=True); w = w.ravel(); n = w.max()+1; e = np.r_[T[:,[0,1]], T[:,[1,2]], T[:,[2,0]]]; A = coo_matrix((np.ones(len(e)), (w[e[:,0]], w[e[:,1]])), shape=(n,n)).tocsr(); A = A+A.T; A.data[:] = 1; A = diags(1/np.maximum(np.asarray(A.sum(1)).ravel(), 1))@A
    M = np.zeros((n, len(NAMES))); np.add.at(M, w, W); M /= M.sum(1, keepdims=True)
    for _ in range(6): M = .5*M+.5*(A@M)
    W = M[w]; one = lambda k: np.eye(len(NAMES))[IX[k]]
    W[on('hat','hair','beard','brow','eye','teeth','helmet','shield','cap','visor','glasses','band') | (P[:,1] > 1.6)] = one('Head'); W[on('pack','pack2','roll','roll2','tank','harness') & (P[:,2] < -.1)] = one('Chest'); W[on('gear') & (P[:,1] < 1.2)] = one('Hips')
    o = np.argsort(-W, 1)[:,:4]; q = np.take_along_axis(W, o, 1); return o, q/q.sum(1, keepdims=True)
if __name__ == '__main__':          # 焼き付けた後のモデル (*_lo.npz) に、骨の重みだけを付け直す
    for kind in sys.argv[1:]:
        d = dict(np.load(kind+'_lo.npz')); B, W = weights(d['P'], d['T'], kind); d.update(B=B, W=W, names=NAMES, J=J, parent=PARENT); np.savez(kind+'_lo.npz', **d); print(kind, len(d['P']), 'verts', len(NAMES), 'bones')
