"""原型の各点に色を塗る。布の織り、汚れ、すれ、血。"""
import numpy as np
from sdf import *
import roles
C = lambda *a: (np.array(a, F)/255)
BASE = {'skin': C(198,148,118), 'zskin': C(126,130,104), 'eye': C(225,218,205), 'zeye': C(206,196,140), 'jeans': C(62,76,106), 'jacket': C(62,92,120), 'jacket2': C(48,72,96), 'zip': C(150,150,150), 'pack': C(150,104,58), 'pack2': C(102,70,44), 'strap': C(66,48,36), 'roll': C(88,104,62), 'roll2': C(52,40,32), 'boot': C(98,64,40), 'sole': C(34,31,30), 'hat': C(124,54,44), 'hair': C(66,44,30), 'beard': C(72,48,33), 'brow': C(52,34,24), 'teeth': C(196,182,142), **roles.BASE}
def group(P, kind, chunk=400000):
    K = None; out = []
    for s in range(0, len(P), chunk): G = person(P[s:s+chunk], kind); K = list(G); out.append(np.argmin(np.stack(list(G.values())), 0))
    return np.concatenate(out), K
def paint(P, N, kind, **colors):
    g, K = group(P, kind); P = P*V(-1,1,1) if kind.startswith(('zombiew', 'woman')) else P; z = kind.startswith('zombie'); col = np.zeros((len(P),3), F); big = fbm(P, 5, 3, 1); mid = fbm(P, 22, 3, 2); fine = noise(P, 260, 3); y = P[:,1]; Q = mir(P)
    for i, k in enumerate(K):
        m = g == i
        if not m.any(): continue
        b = colors.get(k); b = C(*b) if b is not None else BASE['z'+k if z and k in ('skin','eye') else k]; c = np.tile(b, (m.sum(),1)); p = P[m]; f = fine[m][:,None]; mm = mid[m][:,None]; bb = big[m][:,None]
        if k in roles.BASE: c = roles.pattern(k, p, N[m], c)*(1+(.08*mm+.08*bb+.05*f)*(k not in ('gold','glasses')))
        if k in ('jacket','jacket2','jeans','pack','pack2','roll','hat'): c = c*(1+.10*mm+.10*bb+.07*f)
        if k in ('jeans','denim'): c = c*(1+.35*np.exp(-((p[:,1]-.53)/.09)**2)*(N[m][:,2] > .2)*(.6+mid[m]))[:,None]
        if k in ('boot','strap'): c = c*(1+.25*mm+.1*f); c = c+(C(150,112,78)-c)*np.clip(mm*.8-.25, 0, .5)
        if k in ('hair','beard','brow'): c = c*(1+.35*noise(p, V(150,24,150), 8)[:,None]+.15*mm)
        if k == 'skin':
            h = p[:,1] > 1.5; c = c*(1+.06*mm+.03*f)
            if z:
                c = c*(1+.18*bb); c = c+(C(96,82,98)-c)*np.clip(fbm(p, 16, 3, 12)*1.4-.15, 0, .55)[:,None]; ve = np.abs(noise(p, 26, 14)); c = c+(C(70,86,84)-c)*(np.clip(1-ve/.045, 0, 1)*.45*(noise(p, 8, 15) > -.1))[:,None]
                q = mir(p); eye = np.exp(-(ln((q-V(.033,1.659,.085))*V(1,1.2,1))/.02)**2); c = c+(C(44,30,34)-c)*(eye*.85)[:,None]; mo = np.exp(-(ln((q-V(0,1.578,.09))*V(1,.75,1))/.03)**2); c = c+(C(92,14,12)-c)*np.clip(mo*1.6+.3*mm[:,0]*mo, 0, .95)[:,None]; dr = np.exp(-(np.abs(p[:,0]-.006)/(.02+.012*noise(p, V(60,6,60), 17)))**2)*ss(1.6,1.57,p[:,1])*(p[:,2] > .02)*(p[:,1] > 1.40); c = c+(C(86,10,10)-c)*np.clip(dr, 0, .9)[:,None]
                ex = (g[m] == i) & (p[:,1] < 1.3) & (p[:,1] > .95) & (np.abs(p[:,0]+.09) < .09) & (p[:,2] > .06); c[ex] = c[ex]*.4+C(150,34,28)*.6; r = np.cos((p[:,1]+.25*np.abs(p[:,0]))*190) > .62; c[ex & r] = C(206,188,150)*.95
                hd = np.clip(((mir(p)-V(*WR))@AD)/.05+.4*mid[m]*2, 0, 1)*(p[:,1] > .7)*(p[:,1] < 1.3); c = c+(C(104,16,14)-c)*(hd*np.where(p[:,0] > 0, .85, .12))[:,None]; sh = (p[:,1] < .32)*np.clip(fbm(p, 20, 3, 18)*3, 0, .9); c = c+(C(96,16,14)-c)*sh[:,None]
            else: q = mir(p); red = np.exp(-(ln(p-V(0,1.632,.108))/.02)**2)+.7*np.exp(-(ln(q-V(.045,1.63,.075))/.024)**2)+.5*(p[:,1] < 1.3); c = c*(1-V(.02,.13,.13)*red[:,None]); lip = np.exp(-(ln((p-V(0,1.601,.095))*V(.6,1.6,1))/.013)**2); c = c+(C(168,92,80)-c)*(lip*.7)[:,None]; c = c+(C(120,84,66)-c)*(np.exp(-(ln((q-V(.033,1.659,.085))*V(1,1.2,1))/.019)**2)*.4)[:,None]
        if k == 'eye': q = mir(p); d = ln((q-V(.032,1.657,.09))[:,:2]); c = np.where((d < (.0042 if z else .0068))[:,None], C(24,20,18), c)
        col[m] = c
    cloth = np.isin(g, [K.index(k) for k in K if k not in ('eye','teeth','skin')]); dirt = np.clip(ss(.55,.02,y)*.8+.35*mid+.15, 0, 1)*(.5 if z else .55); dirt = np.where(y > .9, (.32 if z else .1)*np.clip(mid*1.8+.2+big, 0, 1), dirt); col = np.where(cloth[:,None], col+(C(92,74,52)-col)*dirt[:,None]*.75, col)
    if z:       # 血。何を着ているかが分かるように、広げすぎない
        b1 = fbm(P, 11, 4, 21); r = ln((P-V(.03,1.33,.1))*V(1,.75,1)); s = np.clip((b1*.16+.093-r)/.03, 0, 1)*(P[:,2] > 0); r2 = ln((P-V(-.09,1.15,.11))*V(1,.6,1)); s = np.maximum(s, np.clip((b1*.09+.085-r2)/.025, 0, 1)*(P[:,2] > .02)); r3 = ln(P-V(.05,1.28,-.12)); s = np.maximum(s, np.clip((b1*.17+.025-r3)/.03, 0, 1)*(P[:,2] < 0)); s = np.maximum(s, np.clip((fbm(P, 30, 2, 25)-.52)/.05, 0, 1)*.8); s = s*cloth; col = col+((C(84,11,10)*(1-.4*np.clip(b1, 0, 1))[:,None])-col)*(s*.9)[:,None]
    return np.clip(col, 0, 1)
if __name__ == '__main__':
    import sys
    for kind in sys.argv[1:]: d = np.load(kind+'_hi.npz'); np.save(kind+'_col.npy', paint(d['v'], d['n'], kind))
