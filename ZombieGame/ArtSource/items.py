"""町に落ちている物の形。体力が戻る緑のビン、経験値になる脳みそ、攻撃力が上がる注射器、防御力が上がる盾。頂点の色で塗るので、画像は使わない。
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

def syringe():
    """赤い薬の入った、太い注射器。回っても、押し子がカメラの正面を向いてただの丸に見えないように、ほとんど寝かせてある。"""
    glass, drug, steel, dark = (.55,.42,.42), (.72,.012,.010), (.50,.52,.56), (.05,.05,.06); K = []
    def part(profile, colors, wet, n=20, smooth=True, caps=False): P, N, T = geo.lathe(profile, n, smooth, caps); K.append((P, N, T, np.c_[np.array([colors(p[1]) for p in P]), np.full(len(P), wet)]))
    part([(.004,-.33),(.009,-.30),(.009,-.13)], lambda y: steel, 1., 8); part([(.009,-.13),(.030,-.125),(.036,-.07),(.060,-.055),(.096,-.035)], lambda y: steel, .6)
    part([(.096,-.035),(.100,-.02),(.100,.0),*[(.100, y) for y in (.216,.222)],(.100,.36)], lambda y: drug if y < .219 else glass, 1.)
    for y in (.05,.10,.15): part([(.1012,y-.004),(.1012,y+.004)], lambda y: (.85,.80,.78), .3)       # 目盛り
    part([(.100,.355),(.150,.355),(.150,.380),(.030,.380)], lambda y: steel, .6, smooth=False); part([(.028,.38),(.028,.50)], lambda y: dark, .4, 10); part([(.028,.50),(.095,.50),(.095,.528)], lambda y: steel, .6, smooth=False, caps=True)
    P, N, T = geo._join([k[:3] for k in K]); R = geo.rot(0, 0, -76); return (P*1.15)@R.T+[-.10,.38,0], N@R.T, np.concatenate([k[3] for k in K]), T
def shield():
    """青い盾。縁と、まん中の十字は鋼。回っていても盾に見えるように、裏も表と同じにして、両側へふくらませる。"""
    blue, steel = (.018,.12,.62), (.50,.54,.60); rows = np.r_[np.linspace(0, .045, 2), .055, np.linspace(.10, .55, 12), .56, .655, .665, np.linspace(.70, .93, 6), .94, 1]; half = [0,.10,.11,.3,.5,.7,.855,.87,1]; u = np.r_[-np.array(half[:0:-1]), half]
    wide = lambda v: .31*(1-np.clip((.62-v)/.62, 0, 1)**2.3)+.0015; U, V = np.meshgrid(u, rows); W = wide(V); X, Y = U*W, V*.74; Z = .03+.085*(1-np.abs(U)**2.2)*np.sin(np.pi*(.12+.76*V)); front = np.stack([X, Y, Z], -1); m, n = front.shape[:2]
    inner = (np.abs(U) < .862) & (V > .05) & (V < .935); cross = (np.abs(U) < .105) | ((V > .555) & (V < .66)); C = np.where((inner & ~cross)[...,None], blue, steel)
    du, dv = np.gradient(front, axis=1), np.gradient(front, axis=0); N = np.cross(du, dv); N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9); N *= np.sign(N[...,2:]+1e-9); k = np.arange(m*n).reshape(m, n); quads = lambda k: np.concatenate([np.stack([k[:-1,:-1], k[1:,:-1], k[1:,1:]], -1).reshape(-1,3), np.stack([k[:-1,:-1], k[1:,1:], k[:-1,1:]], -1).reshape(-1,3)])
    loop = np.r_[k[:,0], k[-1,1:], k[::-1,-1][1:], k[0,::-1][1:]]; F = front.reshape(-1,3); edge = F[loop]; out = edge-[0,.45,0]; out[:,2] = 0; out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9); flip = np.array([1,1,-1]); q = np.arange(2*len(loop)).reshape(2, -1)
    P = np.r_[F, F*flip, edge, edge*flip]; T = np.concatenate([quads(k), quads(k)+m*n, quads(q)+2*m*n]); C = C.reshape(-1,3); N = N.reshape(-1,3)
    return P*1.1, np.r_[N, N*flip, out, out], np.c_[np.r_[C, C, np.tile(steel, (2*len(loop),1))], np.full(len(P), .8)], T

def light(color, power, radius=.95, y=.13):
    """足元に広がる丸い光。1枚の四角に、Glow.shaderが描く。"""
    P = np.array([(-radius,y,-radius), (radius,y,-radius), (-radius,y,radius), (radius,y,radius)]); return P, np.tile([0.,1,0], (4,1)), np.tile([*color, power], (4,1)), np.array([(0,2,1), (1,2,3)]), np.array([(-1,-1,0), (1,-1,0), (-1,1,0), (1,1,0)], float)
KINDS = {'Tonic': (tonic, (.25,1,.15), .60), 'Brain': (brain, (1,.72,.18), .55), 'Syringe': (syringe, (1,.10,.03), .6), 'Shield': (shield, (.10,.42,1), .6)}
def model(name):
    """(位置, 法線, 色, 光の形, [物の三角形, 光の三角形])"""
    make, color, power = KINDS[name]; P, N, C, T = make(); T = np.asarray(T); p, n, c, t, u = light(color, power); P = P+[0, FLOAT, 0]
    a, b, d = (P[T[:,i]] for i in range(3)); flip = (np.cross(b-a, d-a)*(N[T[:,0]]+N[T[:,1]]+N[T[:,2]])).sum(1) < 0; T[flip] = T[flip][:, ::-1]; ok = np.linalg.norm(np.cross(b-a, d-a), axis=1) > 1e-10
    return np.r_[P, p], np.r_[N, n], np.r_[C, c], np.r_[np.zeros((len(P), 3)), u], [T[ok], t+len(P)]
