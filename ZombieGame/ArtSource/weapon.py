"""人間が手に持つ武器の形。握りが原点で、+Zへ伸びる。"""
import numpy as np
import geo

def bat():
    P, N, T = geo.lathe([(.0,-.115),(.026,-.115),(.026,-.095),(.0145,-.085),(.0145,.12),(.032,.38),(.036,.55),(.033,.61),(.018,.635),(.0,.64)], 10); q = lambda a: np.c_[a[:,0], -a[:,2], a[:,1]]
    P, N, _, T = geo.Mesh().raw(q(P), q(N), np.zeros((len(P),2)), T).arrays(); return P, N, [T]

MUZZLE = (0, .034, .70)                              # 銃口の位置
def gun():
    """ポンプ式の散弾銃。上から見下ろしても銃と分かるように、本物より少し太くしてある。木の部分と、鉄の部分に分ける。"""
    def loft(rows, k=10):
        """(z, 高さの中心, 幅, 高さ) の断面を、角の丸い四角でつなぐ。"""
        a = np.linspace(0, 2*np.pi, k+1); sq = lambda v: np.sign(v)*np.abs(v)**.6; ring = np.stack([sq(np.cos(a)), sq(np.sin(a))], 1); P = np.array([[x*w/2, y+v*h/2, z] for z, y, w, h in rows for x, v in ring]); N = np.array([[x*h, v*w, 0] for z, y, w, h in rows for x, v in ring]); N /= np.linalg.norm(N, axis=1, keepdims=True)
        g = geo._grid(P, N, k+1, len(rows)); ends = [(np.r_[[[0, r[1], r[0]]], P[i*(k+1):(i+1)*(k+1)]], np.tile([0., 0, s], (k+2,1)), np.array([(0, j, j+1) for j in range(1, k+1)])) for i, r, s in ((0, rows[0], -1), (len(rows)-1, rows[-1], 1))]; return geo._join([g]+ends)
    def rod(z0, z1, y, r, n=8): P, N, T = geo.cyl(r, z1-z0, n); q = lambda a: np.c_[a[:,0], -a[:,2], a[:,1]]; return q(P)+[0, y, (z0+z1)/2], q(N), T
    def join(parts): m = geo.Mesh(); [m.raw(p, n, np.zeros((len(p),2)), t) for p, n, t in parts]; P, N, _, T = m.arrays(); return P, N, T
    wood = join([loft([(-.33,-.052,.042,.135), (-.30,-.050,.046,.135), (-.16,-.026,.044,.095), (-.05,-.004,.038,.056), (.03,.004,.040,.058)]), loft([(.30,.004,.050,.050), (.32,.004,.058,.058), (.44,.004,.058,.058), (.46,.004,.050,.050)])])
    iron = join([loft([(.02,.016,.044,.076), (.05,.018,.048,.082), (.19,.018,.048,.082), (.23,.018,.040,.066)]), rod(.20, MUZZLE[2], MUZZLE[1], .0155), rod(.20, .60, .004, .0165), loft([(.585,.020,.036,.060), (.605,.020,.036,.060)]), loft([(.055,-.036,.012,.034), (.075,-.038,.012,.038), (.105,-.038,.012,.038), (.125,-.036,.012,.034)]), loft([(-.337,-.052,.044,.137), (-.328,-.052,.044,.137)])])
    return np.r_[wood[0], iron[0]], np.r_[wood[1], iron[1]], [wood[2], iron[2]+len(wood[0])]
