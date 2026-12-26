"""人の原型を距離関数で彫る。Unityと同じ向き (Y上、+Zが正面)。腕は斜め下に開いた姿勢。"""
import numpy as np, math
from skimage.measure import marching_cubes
F = np.float32
_L = np.random.default_rng(7).random((64,64,64)).astype(F)*2-1
def noise(P, f, seed=0):
    q = P*np.asarray(f, F)+np.array([13.7,7.1,29.3], F)*(seed+1); i = np.floor(q).astype(np.int32); t = q-i; t = t*t*(3-2*t); i &= 63; j = (i+1) & 63; r = 0
    for a in (0,1):
        for b in (0,1):
            for c in (0,1): r = r+_L[(j if a else i)[:,0],(j if b else i)[:,1],(j if c else i)[:,2]]*(t[:,0] if a else 1-t[:,0])*(t[:,1] if b else 1-t[:,1])*(t[:,2] if c else 1-t[:,2])
    return r
def fbm(P, f, n=3, seed=0): return sum(noise(P, np.asarray(f, F)*2**k, seed+k*3)*.5**k for k in range(n))/1.6
V = lambda *a: np.array(a, F); ln = lambda v: np.sqrt((v*v).sum(1)); ss = lambda a, b, x: (lambda t: t*t*(3-2*t))(np.clip((x-a)/(b-a), 0, 1))
def cone(P, a, b, r1, r2):
    a, b = V(*a), V(*b); d = b-a; h = np.clip((P-a)@d/(d@d), 0, 1); return ln(P-a-h[:,None]*d)-(r1+(r2-r1)*h)
def ell(P, c, r, R=None):
    q = P-V(*c); q = q if R is None else q@R; r = V(*r); k = ln(q/r); return k*(k-1)/np.maximum(ln(q/r/r), 1e-6)
def rbox(P, c, s, r=.01, R=None): q = P-V(*c); q = q if R is None else q@R; q = np.abs(q)-V(*s)/2+r; return ln(np.maximum(q, 0))+np.minimum(q.max(1), 0)-r
def torus(P, c, R, r, sq=1.): q = P-V(*c); return np.hypot(np.hypot(q[:,0], q[:,2]/sq)-R, q[:,1])-r
def smin(a, b, k): h = np.maximum(k-np.abs(a-b), 0)/k; return np.minimum(a, b)-h*h*k*.25
def smax(a, b, k): return -smin(-a, -b, k)
def su(k, *d):
    r = d[0]
    for x in d[1:]: r = smin(r, x, k)
    return r
def rot(x=0, y=0, z=0):
    x, y, z = map(math.radians, (x,y,z)); c, s = math.cos, math.sin
    return (np.array([[c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]])@np.array([[1,0,0],[0,c(x),-s(x)],[0,s(x),c(x)]])@np.array([[c(z),-s(z),0],[s(z),c(z),0],[0,0,1]])).astype(F)

A = math.radians(38); SH = (.19,1.425,-.005); EL = (SH[0]+.275*math.sin(A), SH[1]-.275*math.cos(A), -.005); WR = (EL[0]+.255*math.sin(A), EL[1]-.255*math.cos(A), .005); AD = V(math.sin(A), -math.cos(A), 0); AN = V(math.cos(A), math.sin(A), 0)
HIP = (.098,.9,0); KN = (.108,.48,.012); AK = (.112,.09,-.02)
JOINTS = {'Hips': (None,(0,.94,0)), 'Torso': ('Hips',(0,1.0,0)), 'Head': ('Torso',(0,1.5,.01)), **{f'{n} {k}': (p and (p if p in ('Torso','Hips') else f'{n} {p}'), (s*q[0],q[1],q[2])) for n, s in (('Left',-1),('Right',1)) for k, p, q in (('Upper Arm','Torso',SH),('Lower Arm','Upper Arm',EL),('Upper Leg','Hips',HIP),('Lower Leg','Upper Leg',KN))}}
def mir(P): Q = P.copy(); Q[:,0] = np.abs(Q[:,0]); return Q
def ridge(n): return 1-np.abs(n)*2
def limbfold(P, seed, along=26., around=9., side=1):
    """腕の軸に直交するしわ。"""
    t = P@AD; u = P@AN; return ridge(noise(np.stack([t*along+u*7, u*around, P[:,2]*around], 1), 1., seed))
def hand(Q, claw=0.):
    o = V(*WR)+AD*.035; B = np.stack([AN, -AD, V(0,0,1)], 1)            # 列: 手の甲の幅ではなく 厚み・上・前
    def g(x, y, z): return tuple(o+B@V(x, y, z))
    d = rbox(Q, g(0,-.035,0), (.032,.09,.078), .015, B)
    for k in range(4):
        z = .03-.02*k; l = (.036,.041,.039,.031)[k]; c = .25+.5*claw; p = g(.002,-.078,z*1.05); m = g(-.012-.01*claw,-.078-l,z*1.15); e = g(-.034+.012*claw,-.078-l*(1.55+.5*claw),z*1.1)
        d = smin(d, smin(cone(Q, p, m, .0105,.0095), cone(Q, m, e, .0095,.0065 if claw else .008), .004), .008)
    return smin(d, smin(cone(Q, g(-.004,-.015,.034), g(-.016,-.05,.056), .013,.0115), cone(Q, g(-.016,-.05,.056), g(-.026,-.082,.06), .011,.008), .005), .014)
def legs(Q, P, loose=0., seed=0):
    d = su(.05, ell(Q, (0,.935,-.005), (.158,.12,.117)), smin(cone(Q, HIP, KN, .092+loose*.6,.068+loose), cone(Q, KN, (AK[0],AK[1]+.03,AK[2]), .07+loose,.056+loose*1.3), .03))
    w = np.stack([P[:,0]*9, P[:,1]*30+P[:,2]*10*np.sign(P[:,0]), P[:,2]*9], 1); k = .25+1.1*np.exp(-((P[:,1]-.48)/.07)**2)+1.5*ss(.26,.1,P[:,1])+1.0*np.exp(-((P[:,1]-.84)/.05)**2)
    return d-.0055*k*(ridge(noise(w, 1., seed+20))-.45)+.0016*np.exp(-((Q[:,2]+.0)/.002)**2)*(Q[:,0] > .13)
def boot(Q, tall=.17):
    a = AK; d = su(.035, cone(Q, (a[0],.055,-.055), (a[0]+.012,.05,.125), .047,.043), cone(Q, (a[0],.07,-.03), (a[0],tall,-.022), .05,.05)); d = smax(d, .012-Q[:,1], .01); d = smin(d, torus(Q, (a[0],tall,-.022), .049,.008), .006)
    return smin(d, ell(Q, (a[0]+.012,.055,.12), (.05,.045,.06)), .02)
def sole(Q): a = AK; q = Q*V(1,0,1); return smax(su(.03, cone(q, (a[0],0,-.055), (a[0]+.004,0,.02), .046,.04), cone(q, (a[0]+.004,0,.02), (a[0]+.012,0,.118), .04,.049)), np.abs(Q[:,1]-.013)-.013, .006)
def face(Q, P, gaunt=0., jaw=0.):
    j = jaw*.028; ec = V(.032,1.658,.0725); lid = ln(Q-ec)-.0166; sl = (.18 if gaunt else -.12)*(Q[:,0]-.032); d = su(.05, ell(Q, (0,1.69,-.012), (.079,.1,.098)), ell(Q, (0,1.605-j,.03), (.055,.052,.062)), ell(Q, (.03,1.635,.05), (.032,.034,.034)))
    d = smin(d, cone(Q, (0,1.60,-.015), (0,1.46,-.025), .053,.06), .035)
    d = smin(d, cone(Q, (.014,1.683,.079), (.05,1.679,.063), .013,.011), .018)                                   # 眉
    d = smax(d, -ell(Q, (.033,1.659,.096), (.021,.0145,.022)), .012)                                             # 目のくぼみ
    d = smin(d, cone(Q, (0,1.665,.083), (0,1.636,.105), .009,.013), .012); d = smin(d, ell(Q, (.012,1.631,.094), (.009,.008,.011)), .008)   # 鼻
    if gaunt: d = smax(d, -ell(Q, (.062,1.622,.055), (.02,.032,.035)), .03*gaunt+.004); d = smax(d, -ell(Q, (0,1.593-j*.55,.1), (.026,.014+j*.62,.034)), .006)
    d = smin(d, smax(lid, (1.6625 if gaunt else 1.6612)+sl-Q[:,1], .002), .004); d = smin(d, smax(lid, Q[:,1]-(1.6535 if gaunt else 1.6525), .002), .004)
    if not gaunt: d = smax(d, -ell(Q, (0,1.601,.1), (.026,.0022,.02)), .004); d = smin(d, su(.004, ell(Q, (0,1.606,.087), (.022,.0055,.009)), ell(Q, (0,1.5955,.086), (.019,.006,.009))), .005)
    e = ell(Q, (.082,1.65,-.008), (.012,.033,.02), rot(0,-22,0)); e = smax(e, -ell(Q, (.092,1.652,-.002), (.007,.02,.011)), .006); return smin(d, e, .008)
def person(P, kind):
    """名前→距離。後に書いたものほど上に重なる服や小物。"""
    wo = kind in ('zombiew', 'woman'); z = kind.startswith('zombie')
    if wo:           # 女性: 左右を逆にし、肩と腰まわりを細くする
        w = 1-.1*ss(1.02,1.2,P[:,1])*(1-ss(1.5,1.56,P[:,1])); w = w-.06*ss(1.55,1.6,P[:,1]); P = P*V(-1,1,1); P[:,0] = P[:,0]/w
    Q = mir(P); G = {}; sd = np.sign(P[:,0])
    arm = smin(cone(Q, SH, EL, .06,.05), cone(Q, EL, WR, .05,.034), .02); G['skin'] = su(.02, face(Q, P, .8*z, 1.*z), smin(arm, hand(Q, 1.*z), .015)); G['eye'] = ln(Q-V(.032,1.658,.0725))-.0148
    chest = su(.07, ell(Q, (0,1.3,-.004), (.178,.19,.122)), ell(Q, (0,1.08,.0), (.158,.19,.112)), cone(Q, (0,1.435,-.02), (.165,1.405,-.012), .066,.058), cone(Q, (0,1.49,-.025), (.12,1.425,-.018), .05,.045), ell(Q, (.075,1.32,.045), (.085,.075,.07)))
    if wo: chest = smin(smin(chest, ell(Q, (.068,1.285,.078), (.066,.066,.058)), .04), ell(Q, (0,1.09,0), (.13,.12,.1)), .05)
    t = P@V(0,1,0); tw = np.stack([P[:,0]*8+t*5, t*24+P[:,0]*9*np.sin(P[:,0]*9), P[:,2]*8], 1); fold = ridge(noise(tw, 1., 3))*(.35+1.2*ss(1.2,1.02,t)+.9*np.exp(-((Q[:,0]-.17)/.05)**2)*np.exp(-((t-1.33)/.07)**2)); s1 = (Q-V(*EL))@AD
    sl = smin(cone(Q, SH, EL, .078,.066), cone(Q, EL, WR, .066,.052), .03)-.0065*(limbfold(np.stack([P[:,0]*sd,P[:,1],P[:,2]+sd*3],1), 5)-.4)*(.45+1.5*np.exp(-(s1/.06)**2)+.9*ss(.13,.22,s1)+.7*np.exp(-((s1+.27)/.05)**2))
    if not z:
        G['jeans'] = legs(Q, P, .004); j = smin(chest-.018, sl, .045)-.005*(fold-.3); hem = .955+.006*noise(P, 9, 2); j = smax(j, hem-t, .012); j = smax(j, (Q-V(*WR))@AD-.004, .01)
        j = smin(j, smax(torus(P, (0,.985,0), .163,.017,.8), hem-t, .01), .02); j = smin(j, cone(Q, tuple(V(*WR)-AD*.03), tuple(V(*WR)-AD*.008), .056,.055), .012); j = smin(j, smax(cone(P, (0,1.44,-.018), (0,1.525,-.012), .082,.074), -cone(P, (0,1.4,-.015), (0,1.6,-.008), .062,.06), .008), .02); j = smax(j, t-1.527, .01)
        G['jacket'] = j+.004*np.exp(-(P[:,0]/.0045)**2)*(P[:,2] > 0); G['zip'] = np.maximum(np.maximum(np.abs(P[:,0])-.0042, j-.003), np.maximum(-P[:,2], .97-t)); pk = np.maximum(np.abs(np.abs(Q[:,0]-.098)-0)-.05, np.abs(t-1.075)-.05); G['jacket'] = np.where(P[:,2] > 0, smin(G['jacket'], smax(j-.006, pk, .008), .003), G['jacket']); G['jacket2'] = np.where(P[:,2] > 0, smax(j-.0095, np.maximum(np.abs(Q[:,0]-.098)-.053, np.abs(t-1.118)-.016), .006), 1.)
        bk = rbox(P, (0,1.24,-.215), (.3,.4,.17), .06); G['pack'] = smin(bk-.004*fbm(P, 14, 2, 4), rbox(P, (0,1.13,-.3), (.22,.17,.07), .03), .02); G['pack2'] = su(.01, smax(bk-.008, 1.335-t+.12*np.abs(P[:,2]+.215), .01), rbox(P, (0,1.2,-.305), (.235,.05,.085), .02))
        st = smax(j-.0125, np.abs(Q[:,0]-.108-.1*ss(1.27,1.05,t)**1.6)-.02, .004); st = np.where((t > 1.03) & (P[:,2] > -.17), st, 1.); G['strap'] = np.minimum(st, np.maximum(np.maximum(np.abs(Q[:,0]-.085)-.013, bk-.0165), np.maximum(P[:,2]+.13, .0-0*t))); G['roll'] = cone(P, (-.19,1.5,-.215), (.19,1.5,-.215), .062,.062)-.004*np.sin(np.arctan2(P[:,1]-1.5, P[:,2]+.215)*2+ln((P-V(0,1.5,-.215))*V(0,1,1))*220)*(np.abs(P[:,0]) > .19)-.003*fbm(P, V(6,30,30), 2, 9); G['roll2'] = np.maximum(np.abs(Q[:,0]-.1)-.012, np.hypot(P[:,1]-1.5, P[:,2]+.215)-.0705)
        G['boot'] = boot(Q, .13); c = ell(P, (0,1.735,-.012), (.094,.09,.112)); c = smax(c, 1.7-t+.12*(P[:,2]-.02)*0, .01); an = np.arctan2(P[:,0], P[:,2]+.012); G['hat'] = smin(c-.0022*np.cos(an*30)*ss(1.84,1.76,t), smax(ell(P, (0,1.705,-.01), (.1,.2,.117)), np.abs(t-1.72)-.024, .012)-.002*np.cos(an*30), .006)
        hh = smax(ell(P, (0,1.675,-.022), (.086,.1,.1)), np.maximum(P[:,2]-.028+.25*(t-1.7), 1.6-t), .01); G['hair'] = hh-.003*noise(P, V(90,20,90), 5); bd = smax(face(Q, P)-.0065-.003*noise(P, V(120,60,120), 6), np.maximum(t-1.628+.35*np.maximum(.02-Q[:,0],0)*0, np.maximum(1.545-t, .018-P[:,2])), .008); G['beard'] = smax(bd, -ell(P, (0,1.602,.1), (.024,.0085,.03)), .004); G['brow'] = cone(Q, (.017,1.684,.0895), (.047,1.683,.0745), .0045,.0035)
        if wo:       # 女性: 帽子とひげと荷物をなくし、髪を後ろで結ぶ
            for k in ('hat','beard','pack','pack2','strap','roll','roll2'): del G[k]
            hh = smin(ell(P, (0,1.712,-.018), (.087,.092,.107)), ell(P, (.03,1.765,.045), (.045,.028,.045)), .03); hh = smax(hh, 1.63+.9*np.maximum(P[:,2]+.03, 0)-t, .012); hh = smin(hh, cone(Q, (.074,1.715,.03), (.083,1.63,.03), .017,.009), .02)
            tail = su(.03, ell(P, (0,1.745,-.13), (.036,.036,.04)), cone(P, (0,1.735,-.15), (0,1.6,-.2), .036,.042), cone(P, (0,1.6,-.2), (.01,1.43,-.185), .042,.016)); G['hair'] = smin(hh, tail, .02)-.004*noise(P, V(80,8,80), 5)-.002*noise(P, V(170,14,170), 6)
    else:
        G['zpants'] = legs(Q, P, .002, 7); right = P[:,0] > 0; tear = .29+.05*noise(P, 26, 8)+.03*noise(P, 70, 9); G['zpants'] = np.where(right, smax(G['zpants'], tear-t, .004), G['zpants']); G['skin'] = np.minimum(G['skin'], np.where(right, smin(cone(Q, KN, AK, .056,.038), su(.02, cone(Q, (AK[0],.04,-.055), (AK[0]+.012,.03,.09), .034,.03), ell(Q, (AK[0]+.012,.022,.12), (.042,.02,.04)))-.0, .02), 1.))
        j = smin(chest-.009, sl-.0, .04)-.0065*(fold-.3); hem = (.93-.05*wo)+.045*noise(P, V(17,0,17), 11)+.03*noise(P, V(50,8,50), 12)+.05*np.exp(-((P[:,0]+.1)/.035)**2)*(P[:,2] > 0); j = smax(j, hem-t, .003); cut = np.where(right, -.13+.05*noise(P, 24, 13)+.02*noise(P, 80, 13), .2+.03*noise(P, 40, 14)); j = smax(j, np.where(Q[:,0] > .205, s1-cut, -1.), .003); j = smax(j, -np.where(P[:,2] > 0, ell(P, (-.09,1.17,.115), (.055+.02*0,.042,.06))+.012*noise(P, 45, 15), 1.), .003); j = smax(j, -ell(P, (0,1.5,.03), (.072,.05,.09)), .01)
        G['ztop'] = j; G['strap'] = smax(legs(Q, P, .002, 7)-.009, np.abs(t-1.0)-.02, .004); inner = chest+.004; rib = .0045*np.cos((t+.25*Q[:,0])*190)*np.exp(-((P[:,0]+.09)/.06)**2); G['skin'] = np.minimum(G['skin'], np.maximum(inner-rib*(P[:,2] > 0), .95-t)); G['boot'] = np.where(right, 1., boot(Q, .12)); hm = P[:,2]-.045-.02*noise(P, 40, 5)
        hh = smin(ell(P, (0,1.712,-.018), (.087,.092,.107)), ell(P, (-.035,1.765,.045), (.04,.028,.045)), .03); hh = smax(hh, np.maximum(1.63+.9*np.maximum(P[:,2]+.03, 0)-t, -1), .012); hh = su(.035, hh, smax(rbox(P, (0,1.575,-.088), (.185,.36,.075), .035), 1.415+.03*noise(P, V(60,0,60), 31)-t, .01), cone(Q, (.076,1.72,.02), (.092,1.47,.038), .026,.012)) if wo else hh; G['hair'] = hh-(.0045 if wo else .006)*noise(P, V(80,7,80) if wo else V(70,16,70), 5)-.003*noise(P, V(170,14,170) if wo else V(160,40,160), 6); G['teeth'] = np.minimum(np.maximum(rbox(Q, (0,1.5975,.077), (.043,.011,.02), .003), .0011-np.abs((Q[:,0]+.0045) % .009-.0045)), np.maximum(rbox(Q, (0,1.560,.071), (.038,.010,.018), .003), .0011-np.abs((Q[:,0]+.0045) % .009-.0045)))
    s = sole(Q); G['sole'] = np.where(P[:,0] > 0, 1., s) if z else s; return {k: v.astype(F) for k, v in G.items()}
def sculpt(fn, lo, hi, h):
    """表面の近くだけを細かく計算して、面にする。"""
    lo, hi = V(*lo), V(*hi); c = h*6; n = np.ceil((hi-lo)/c).astype(int)+1; ax = [lo[i]+np.arange(n[i])*c for i in range(3)]; C = np.stack(np.meshgrid(*ax, indexing='ij'), -1).reshape(-1,3).astype(F); d = np.min(list(fn(C).values()), 0).reshape(n); near = np.argwhere(np.abs(d) < c*1.9)
    m = (n-1)*6+7; D = np.repeat(np.repeat(np.repeat(np.where(d > 0, F(.05), F(-.05)), 6, 0), 6, 1), 6, 2)[3:,3:,3:]; D = np.pad(D, ((0,3),)*3, mode='edge'); k = np.arange(-3,4); off = np.stack(np.meshgrid(k,k,k, indexing='ij'), -1).reshape(-1,3); I = np.unique(((near[:,None]*6+off[None]).reshape(-1,3)@np.array([1<<40,1<<20,1])+(3<<40)+(3<<20)+3)); I = np.stack([I>>40, (I>>20) & 0xfffff, I & 0xfffff], 1)-3; I = I[(I >= 0).all(1) & (I < np.array(D.shape)).all(1)]
    for s in range(0, len(I), 1500000): J = I[s:s+1500000]; D[J[:,0],J[:,1],J[:,2]] = np.min(list(fn((lo+J*h).astype(F)).values()), 0)
    v, f, *_ = marching_cubes(D, 0.); v = (lo+v*h).astype(F); e = h*.5; g = np.stack([np.min(list(fn(v+V(*(e*(i == a) for a in range(3)))).values()), 0)-np.min(list(fn(v-V(*(e*(i == a) for a in range(3)))).values()), 0) for i in range(3)], 1); return v, f, g/np.maximum(ln(g)[:,None], 1e-9)
if __name__ == '__main__':
    import sys, time
    for kind in sys.argv[1:]:
        t = time.time(); v, f, n = sculpt(lambda P: person(P, kind), (-.68,-.03,-.42), (.68,1.9,.26), .0034); print(kind, len(v), len(f), v.min(0), v.max(0), f'{time.time()-t:.0f}s'); np.savez(kind+'_hi.npz', v=v, f=f, n=n)
