"""町に落ちている物の形。体力が戻る緑のビンと、経験値になる脳みそ。頂点の色で塗るので、画像は使わない。
頂点の色は RGB = 明るさに比例した色、A = ぬれたつや。頂点の3つの数 (UV) は、足元の光だけが使う (Glow.shader)。"""
import numpy as np
import geo, sdf

FLOAT = .24        # 地面から浮かせる高さ (m)。ゆっくり上下させるのは、Item.shader
mix = lambda a, b, t: np.asarray(a)*(1-t)+np.asarray(b)*t
def tonic():
    """丸いフラスコに入った緑の液。回っていると分かるように、少し傾けてある。"""
    body = [(.0,.0),(.10,.0),(.150,.022),(.186,.070),(.200,.125),(.194,.180),(.172,.226),(.134,.264),(.132,.267),(.082,.302),(.060,.330),(.056,.395),(.080,.402),(.084,.424),(.060,.432)]
    P, N, T = geo._join([geo.lathe(body, 20, caps=False), geo.lathe([(.050,.425),(.056,.470),(.058,.505),(.048,.522),(.0,.524)], 12, caps=False)]); y = P[:,1]; cork = np.arange(len(P)) >= len(body)*21
    liquid = mix((.015,.30,.012), (.07,.66,.03), np.clip(y/.24, 0, 1)[:,None]); C = np.where((y < .2655)[:,None], liquid, (.20,.46,.26)); C[(y > .263) & (y < .268)] = (.45,.95,.30); C[y > .39] = (.42,.66,.48); C[cork] = (.40,.22,.10)
    A = np.where(cork, .1, 1.); R = geo.rot(0, 0, 13); return (P*1.5)@R.T, N@R.T, np.c_[C, A], T
def brain():
    """しわの寄った、左右に分かれた脳みそ。しわは、むらの模様が0になる線に沿って彫る。"""
    v, T = geo._ico(4); q = v.astype('f4'); w = np.stack([sdf.noise(q, 2.2, s) for s in (1, 2, 3)], 1); n = sdf.noise(q*[1.25,1,1]+.42*w, 3.1, 5)
    fold = np.exp(-(n/.16)**2); gap = np.exp(-(v[:,0]/.075)**2)*(v[:,1] > -.35); low = np.clip(-v[:,1], 0, 1)
    r = 1+.055*(1-fold)-.12*fold-.22*gap; P = v*r[:,None]*[.245,.205,.300]; P[:,1] = np.where(P[:,1] < 0, P[:,1]*.72, P[:,1]); P[:,1] += .15
    f = np.cross(P[T[:,1]]-P[T[:,0]], P[T[:,2]]-P[T[:,0]]); N = np.zeros_like(P); [np.add.at(N, T[:,i], f) for i in range(3)]; N /= np.linalg.norm(N, axis=1, keepdims=True); N *= np.sign((N*v).sum(1).mean())
    d = np.clip(np.maximum(fold*.95, gap)+.35*low, 0, 1)[:,None]; C = mix((.80,.29,.27), (.07,.003,.006), d**.55); return P*1.2, N, np.c_[C, 1-.6*d], T

def light(color, power, radius=.95, y=.13):
    """足元に広がる丸い光。1枚の四角に、Glow.shaderが描く。"""
    P = np.array([(-radius,y,-radius), (radius,y,-radius), (-radius,y,radius), (radius,y,radius)]); return P, np.tile([0.,1,0], (4,1)), np.tile([*color, power], (4,1)), np.array([(0,2,1), (1,2,3)]), np.array([(-1,-1,0), (1,-1,0), (-1,1,0), (1,1,0)], float)
KINDS = {'Tonic': (tonic, (.25,1,.15), .60), 'Brain': (brain, (1,.72,.18), .55)}
def model(name):
    """(位置, 法線, 色, 光の形, [物の三角形, 光の三角形])"""
    make, color, power = KINDS[name]; P, N, C, T = make(); T = np.asarray(T); p, n, c, t, u = light(color, power); P = P+[0, FLOAT, 0]
    a, b, d = (P[T[:,i]] for i in range(3)); flip = (np.cross(b-a, d-a)*(N[T[:,0]]+N[T[:,1]]+N[T[:,2]])).sum(1) < 0; T[flip] = T[flip][:, ::-1]; ok = np.linalg.norm(np.cross(b-a, d-a), axis=1) > 1e-10
    return np.r_[P, p], np.r_[N, n], np.r_[C, c], np.r_[np.zeros((len(P), 3)), u], [T[ok], t+len(P)]
