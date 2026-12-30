"""人・ゾンビ・町のモデル。人は関節ごとに分け、原点を関節に置く。向きはZ+が前。"""
import math
import numpy as np
from geo import *

def M(): return Mesh()

# ---- 人の体。値は身長1.8mのもの ----
JOINTS = {'Hips': (None, (0,.94,0)), 'Torso': ('Hips', (0,.06,0)), 'Head': ('Torso', (0,.5,.01)),
          'Left Upper Arm': ('Torso', (-.235,.43,0)), 'Right Upper Arm': ('Torso', (.235,.43,0)), 'Left Lower Arm': ('Left Upper Arm', (0,-.27,0)), 'Right Lower Arm': ('Right Upper Arm', (0,-.27,0)),
          'Left Upper Leg': ('Hips', (-.105,-.04,0)), 'Right Upper Leg': ('Hips', (.105,-.04,0)), 'Left Lower Leg': ('Left Upper Leg', (0,-.43,0)), 'Right Lower Leg': ('Right Upper Leg', (0,-.43,0))}

def splat(m, x, y, z, s, seed, cols=('blood','blood2'), back=False):
    """服の上の血。平たい玉を散らす。"""
    g = np.random.default_rng(seed)
    for k in range(9): a, d = g.uniform(0, 6.28), s*math.sqrt(k/9)*g.uniform(.6, 1.1); r = s*g.uniform(.22, .5)*(1-.45*k/9); m.add(ball(7,4), cols[k % 3 == 1], (x+math.cos(a)*d*.8, y+math.sin(a)*d-(.25*s if k > 6 else 0), z), scale=(r,r*g.uniform(.8, 1.7),.012), shade=(.3,.75))
    return m
def hand(m, c, y=-.29):
    m.add(rbox(.075,.1,.055,.025), c, (0,y-.02,.005)); m.add(rbox(.03,.06,.03,.012), c, (.0,y-.01,.04), (-25,0,0)); return m
def shoe(m, c, sole='black'):
    m.add(rbox(.115,.1,.26,.04), c, (0,-.4,.045)); m.add(box(.12,.03,.27), sole, (0,-.445,.045)); return m

def player():
    o = {}
    o['Hips'] = M().add(rbox(.33,.2,.21,.07,2), 'jeans', (0,-.01,0)).add(rbox(.345,.05,.225,.02), 'strap', (0,.065,0)).add(box(.05,.045,.012), 'chrome', (0,.065,.115))
    t = M().add(rbox(.4,.5,.24,.09,2), 'jacket', (0,.24,0), shade=(.25,.9)).add(rbox(.38,.09,.25,.04), 'jacket2', (0,.03,0)).add(box(.022,.44,.01), 'chrome', (0,.24,.12)).add(rbox(.24,.09,.2,.04,2), 'jacket2', (0,.485,-.01), shade=(.5,1))
    for s in (-1, 1): t.add(rbox(.1,.075,.02,.008), 'jacket2', (s*.11,.13,.12)); t.add(rbox(.045,.4,.02,.008), 'strap', (s*.13,.27,.121)); t.add(rbox(.045,.02,.2,.008), 'strap', (s*.13,.485,.02))
    t.add(rbox(.33,.4,.17,.06,2), 'pack', (0,.25,-.2), shade=(.2,.95)).add(rbox(.25,.17,.07,.03), 'pack2', (0,.17,-.3)).add(rbox(.34,.07,.19,.03), 'pack2', (0,.42,-.2), shade=(.4,1)).add(cyl(.065,.42,10), 'leaf2', (0,.5,-.2), (0,0,90)).add(cyl(.068,.03,10), 'strap', (-.12,.5,-.2), (0,0,90)).add(cyl(.068,.03,10), 'strap', (.12,.5,-.2), (0,0,90)); o['Torso'] = t
    h = M().add(cyl(.055,.1,8), 'skin', (0,.03,0), shade=(.1,.4)).add(rbox(.2,.25,.22,.09,3), 'skin', (0,.17,.01), shade=(.35,.95)).add(rbox(.035,.045,.03,.012), 'skin', (0,.16,.125))
    h.add(rbox(.225,.13,.235,.065,2), 'hair', (0,.265,-.012), shade=(.3,1)).add(rbox(.22,.17,.09,.04,2), 'hair', (0,.19,-.085)).add(rbox(.2,.05,.07,.02), 'hair', (.01,.262,.1), (12,0,0), shade=(.6,1)).add(rbox(.12,.035,.02,.01), 'hair', (0,.095,.112))
    for s in (-1, 1): h.add(box(.03,.026,.012), 'black', (s*.05,.185,.118)); h.add(box(.046,.013,.014), 'hair', (s*.05,.212,.119)); h.add(rbox(.025,.06,.045,.01), 'skin', (s*.105,.165,.0)); h.add(rbox(.02,.09,.05,.008), 'hair', (s*.1,.2,.045))
    o['Head'] = h
    for n in ('Left', 'Right'):
        o[n+' Upper Arm'] = M().add(limb(.082,.062,.33), 'jacket', (0,.045,0), shade=(.3,.95))
        o[n+' Lower Arm'] = hand(M().add(limb(.064,.05,.27), 'jacket', (0,.03,0), shade=(.25,.75)).add(cyl(.054,.035,8), 'jacket2', (0,-.215,0)), 'skin')
        o[n+' Upper Leg'] = M().add(limb(.095,.072,.5), 'jeans', (0,.04,0), shade=(.3,.85))
        o[n+' Lower Leg'] = shoe(M().add(limb(.074,.055,.44), 'jeans', (0,.035,0), shade=(.2,.75)).add(rbox(.12,.14,.14,.04), 'boot', (0,-.33,.0)), 'boot')
    return o

def zombie():
    o = {}
    o['Hips'] = M().add(rbox(.31,.2,.2,.07,2), 'zpants', (0,-.01,0)).add(rbox(.32,.045,.21,.02), 'strap', (0,.065,0))
    t = M().add(rbox(.38,.48,.22,.09,2), 'ztop', (0,.24,0), shade=(.15,.9)).add(rbox(.2,.08,.16,.03), 'ztop2', (0,.475,.0))
    for x, w, l in ((-.14,.09,.1), (-.04,.07,.05), (.07,.1,.13), (.155,.06,.07)): t.add(box(w,l,.225), 'ztop', (x,-.0-l/2+.03,0), shade=(.0,.3))        # 破れたすそ
    splat(splat(t, .04,.27,.108, .11, 3), -.05,.3,-.108, .12, 8); t.add(rbox(.12,.12,.02,.01), 'zskin2', (-.1,.13,.106), (0,0,30)).add(rbox(.07,.02,.024,.006), 'bone', (-.1,.15,.107), (0,0,22)).add(rbox(.07,.02,.024,.006), 'bone', (-.095,.115,.107), (0,0,18)); o['Torso'] = t
    h = M().add(cyl(.05,.1,8), 'zskin2', (0,.03,0), shade=(.1,.5)).add(rbox(.195,.25,.215,.085,3), 'zskin', (0,.17,.01), shade=(.2,.95)).add(rbox(.13,.06,.06,.02), 'zskin2', (0,.06,.09)).add(box(.09,.032,.012), 'black', (0,.098,.117)).add(rbox(.11,.05,.02,.01), 'blood', (.0,.07,.118)).add(rbox(.05,.1,.02,.008), 'blood', (.03,.04,.108)).add(rbox(.03,.04,.028,.01), 'zskin2', (0,.158,.12))
    for i in range(4): h.add(box(.012,.013,.01), 'bone', (-.03+i*.02,.108,.121))
    for s in (-1, 1): h.add(rbox(.06,.052,.02,.012), 'black', (s*.048,.19,.112)); h.add(box(.026,.022,.014), 'eye', (s*.048,.188,.118), shade=(.9,1)); h.add(rbox(.025,.055,.04,.01), 'zskin2', (s*.1,.165,.0))
    o['Head'] = h
    o['Short Hair'] = M().add(rbox(.215,.1,.2,.05,2), 'zhair', (0,.275,-.025), shade=(.3,1)).add(rbox(.21,.15,.07,.03), 'zhair', (0,.2,-.09)).add(rbox(.07,.05,.06,.02), 'zhair', (-.05,.275,.085), (15,0,20))
    l = M().add(rbox(.225,.12,.23,.06,2), 'zhair', (0,.27,-.015), shade=(.4,1)).add(rbox(.235,.34,.09,.04,2), 'zhair', (0,.09,-.095), shade=(.1,.8))
    for s in (-1, 1): l.add(rbox(.045,.27,.1,.02), 'zhair', (s*.108,.12,.02), (0,0,s*4), shade=(.1,.8))
    o['Long Hair'] = l
    for n, torn in (('Left', 0), ('Right', 1)):
        a = M().add(limb(.075,.058,.33), 'zskin' if torn else 'ztop', (0,.045,0), shade=(.25,.9)); a.add(limb(.082,.076,.17), 'ztop', (0,.045,0), shade=(.4,.95)) if torn else None; o[n+' Upper Arm'] = a
        b = M().add(limb(.058,.042,.27), 'zskin', (0,.03,0), shade=(.25,.8)); b.add(cyl(.062,.13,8), 'ztop', (0,-.03,0), shade=(.1,.6)) if not torn else splat(b, 0,-.12,.05, .045, 5)
        for k in range(4): b.add(rbox(.017,.08,.018,.007), 'zskin2' if k % 2 else 'zskin', (-.03+k*.02,-.345,.012+.006*(k % 2)), (-22,0,(k-1.5)*7))
        o[n+' Lower Arm'] = hand(b, 'zskin' if not torn else 'blood')
        o[n+' Upper Leg'] = M().add(limb(.09,.068,.5), 'zpants', (0,.04,0), shade=(.25,.8))
        g = M().add(limb(.068,.05,.44), 'zskin2' if torn else 'zpants', (0,.035,0), shade=(.15,.7)); g.add(limb(.073,.075,.22), 'zpants', (0,.035,0), shade=(.05,.7)) if torn else None; g.add(rbox(.05,.09,.02,.008), 'blood2', (.0,-.24,.045)) if torn else None
        o[n+' Lower Leg'] = shoe(g, 'zskin' if torn else 'zshoe', 'zskin2' if torn else 'black')
    return o

# ---- 町 ----
def tree(seed, h=4.3, r=1.7, cols=('leaf1','leaf2','leaf3')):
    g = np.random.default_rng(seed); m = M().add(lathe([(.34,0),(.23,.25),(.18,1.1),(.13,h*.6)], 9), 'bark', shade=(.1,.8))
    for k in range(4): a = k*90+g.uniform(0, 50); m.add(limb(.03,.075,h*.3), 'bark', (math.sin(math.radians(a))*.75, h*.62, math.cos(math.radians(a))*.75), (0,0,0) if 0 else (-48*math.cos(math.radians(0)), a+180, 0), shade=(.3,.7)); m.add(lathe([(.16,0),(.03,.12)], 6), 'bark', (math.sin(math.radians(a))*.28,0,math.cos(math.radians(a))*.28), shade=(.1,.4))
    n = 11
    for k in range(n):
        a = k*2.4+g.uniform(-.4,.4); d = r*.62*math.sqrt((k+.3)/n); y = h*.72+(1-d/(r*.62))*h*.26+g.uniform(-.2,.2); s = r*g.uniform(.4,.56); t = (y-h*.6)/(h*.5); m.add(blob(seed*31+k,.16,2 if k % 3 == 0 else 1,.35), cols[k % len(cols)], (math.sin(a)*d, y, math.cos(a)*d), (g.uniform(0,40), g.uniform(0,360), 0), (s, s*.8, s), shade=(max(0,.02+.4*t), min(1,.6+.45*t)), up=.12)
    return m
def pine(seed, h=5.6):
    g = np.random.default_rng(seed); m = M().add(lathe([(.24,0),(.16,.3),(.1,h*.4)], 8), 'bark', shade=(.1,.7)); n = 6
    for k in range(n):
        t = k/(n-1); r = 1.45*(1-t*.8); y = .9+t*(h-1.9); P, N, T = lathe([(r,0),(r*.62,.38),(.04,1.15-.2*t)], 11, False); a = np.arctan2(P[:,2], P[:,0]); q = 1+.12*np.sin(a*5+k*2)*(P[:,1] < .1); P = P*np.stack([q, np.ones_like(q), q], 1); P[:,1] -= .13*(P[:,1] < .05)*(1+np.sin(a*5+k)); m.add((P, N, T), 'pine', (0,y,0), (g.uniform(-3,3), g.uniform(0,360), 0), shade=(.02+.25*t,.65+.3*t), up=.1)
    return m
def bush(seed, r=.55):
    g = np.random.default_rng(seed); m = M()
    for k in range(6): a = k*1.05+g.uniform(0,.5); d = r*.55*(k > 0); s = r*g.uniform(.55,.8); m.add(blob(seed*17+k,.15,2 if k % 2 else 1,.35), ('leaf2','leaf1','leaf3')[k % 3], (math.sin(a)*d, s*.62, math.cos(a)*d), (0,g.uniform(0,360),0), (s,s*.85,s), shade=(.0,.85), up=.12)
    return m
def rock(seed, r=.3): return M().add(blob(seed,.2,1), 'rock', (0,r*.3,0), (0,seed*50,0), (r*1.2,r*.75,r), shade=(.1,.9)).add(blob(seed+5,.22,1), 'rock2', (r*1.1,r*.12,r*.3), (0,seed*80,0), (r*.5,r*.35,r*.45), shade=(.1,.8))
def tuft(seed, flower=False):
    g = np.random.default_rng(seed); m = M(); 
    for k, c in enumerate(('grass1','grass2','grass3' if seed % 2 else 'dry')): m.add(blades(seed*7+k,5,.2+.05*k,.13,.045), c, shade=(.1,.95), up=.65)
    if flower:
        for k in range(3): x, z = g.uniform(-.14,.14,2); m.add(blades(seed*9+k,1,.3,.001,.02,.05), 'grass2', (x,0,z), up=.6); m.add(ball(6,3), 'flower1' if seed % 2 else 'flower2', (x,.26+.05*k,z), scale=(.035,.022,.035), shade=(.7,1))
    return m
def crate(s=1., seed=0):
    m = M().add(box(s*.93,s*.93,s*.93), 'wood2', shade=(.1,.5)); w = s*.13; e = s/2-w*.22; n = 5
    for ax in range(3):
        for sg in (-1, 1):
            R = [(0,90*sg,0),(-90*sg,0,0),(0,0 if sg > 0 else 180,0)][ax]; q = rot(*R)
            def put(sz, off, col, rz=0, sh=(.3,.85)): m.add(box(*sz), col, tuple(q@np.array(off)), R if not rz else R[:2]+(rz,), shade=sh)
            for k in range(n): put((s*.9/n*.93, s*.95, .03*s), ((k-(n-1)/2)*s*.9/n, 0, s*.465), ('wood','wood3','wood')[(k+seed) % 3])
            for y in (-1, 1): put((s, w, .045*s), (0, y*(s/2-w/2), s*.485), 'wood3'); put((w, s-2*w, .045*s), (y*(s/2-w/2), 0, s*.485), 'wood3')
    return m
def barrel(c='barrel'):
    m = M().add(lathe([(.33,0),(.34,.03),(.33,.06),(.325,.3),(.345,.33),(.325,.36),(.325,.64),(.345,.67),(.325,.7),(.33,.94),(.345,.97),(.335,1.0),(.31,1.0),(.31,.975)], 18), c, shade=(.1,.95)).add(cyl(.31,.01,18), 'metal2', (0,.975,0), shade=(.6,.6)).add(cyl(.045,.03,8), 'metal', (.17,.985,0)).add(cyl(.03,.03,8), 'metal', (-.18,.985,.06))
    return m
def car(c='car', wreck=False):
    """全長4.4m。前がZ+。"""
    m = M(); L = 4.4; W = 1.78
    def loft(secs, col, sh):        # (z, 半幅, 下, 上) の断面をつなぐ
        P, N, T = [], [], []
        for (z0,w0,b0,t0), (z1,w1,b1,t1) in zip(secs, secs[1:]):
            c0 = [(-w0,b0),(-w0*1.02,(b0+t0)/2),(-w0*.93,t0),(w0*.93,t0),(w0*1.02,(b0+t0)/2),(w0,b0)]; c1 = [(-w1,b1),(-w1*1.02,(b1+t1)/2),(-w1*.93,t1),(w1*.93,t1),(w1*1.02,(b1+t1)/2),(w1,b1)]; mid = np.array([0,(b0+t0+b1+t1)/4,(z0+z1)/2])
            for i in range(6):
                j = (i+1) % 6; q = [np.array([*c0[i],z0]), np.array([*c0[j],z0]), np.array([*c1[j],z1]), np.array([*c1[i],z1])]; n = np.cross(q[2]-q[0], q[3]-q[1]); n /= max(np.linalg.norm(n), 1e-9); n *= 1 if (n*(sum(q)/4-mid)).sum() > 0 else -1; k = len(P); P += q; N += [n]*4; T += [(k,k+1,k+2),(k,k+2,k+3)]
        for s, sg in ((secs[0],-1),(secs[-1],1)): z,w,b,t = s; k = len(P); P += [np.array(v) for v in ((-w,b,z),(-w*.93,t,z),(w*.93,t,z),(w,b,z))]; N += [np.array([0,0,sg])]*4; T += [(k,k+1,k+2),(k,k+2,k+3)]
        m.add((np.array(P,float), np.array(N,float), np.array(T)), col, shade=sh)
    hw = W/2; loft([(-2.2,hw*.9,.42,.78),(-2.05,hw,.3,.9),(-.95,hw,.24,.95),(.75,hw,.24,.94),(1.75,hw*.97,.3,.84),(2.12,hw*.9,.38,.74),(2.2,hw*.8,.44,.64)], c, (.05,.95))
    loft([(-1.55,hw*.8,.92,.95),(-.95,hw*.76,.92,1.44),(.12,hw*.76,.92,1.46),(.85,hw*.8,.92,.95)], 'glass', (.1,.75)); loft([(-1.0,hw*.75,1.42,1.475),(-.9,hw*.76,1.44,1.5),(.05,hw*.76,1.44,1.51),(.16,hw*.74,1.42,1.475)], c, (.7,1))
    for s in (-1, 1):
        for a, b in (((-1.57,.93),(-.97,1.46)),((.87,.93),(.12,1.48)),((-.4,.93),(-.4,1.46))): d = np.hypot(b[0]-a[0], b[1]-a[1]); m.add(box(.06,d,.07), c, (s*hw*.785,(a[1]+b[1])/2,(a[0]+b[0])/2), (math.degrees(math.atan2(b[0]-a[0],b[1]-a[1])),0,s*3.5), shade=(.4,.9))
        for z in (-1.35, 1.38): m.add(cyl(.33,.2,16), 'tire', (s*(hw-.09),.33,z), (0,0,90), shade=(.1,.8)).add(cyl(.19,.215,12), 'chrome', (s*(hw-.09),.33,z), (0,0,90), shade=(.2,.7)).add(cyl(.4,.17,16), 'black', (s*(hw-.1),.36,z), (0,0,90), shade=(0,.2))
        m.add(rbox(.3,.13,.05,.02), 'lampwarm', (s*.55,.62,2.185), shade=(.6,1)).add(rbox(.3,.12,.05,.02), 'lampred', (s*.56,.72,-2.19), shade=(.4,.9)).add(rbox(.12,.09,.07,.02), c, (s*(hw+.06),1.0,.62)).add(box(.02,.03,.16), 'chrome', (s*(hw*1.02),.78,-.25)).add(box(.012,.55,.02), 'black', (s*(hw*1.012),.62,-.42)).add(box(.012,.55,.02), 'black', (s*(hw*1.012),.62,.66))
    m.add(rbox(1.66,.16,.14,.05), 'metal2', (0,.42,2.17), shade=(.2,.8)).add(rbox(1.66,.16,.14,.05), 'metal2', (0,.44,-2.19), shade=(.2,.8)).add(box(.7,.1,.03), 'black', (0,.6,2.2)).add(box(.4,.1,.02), 'white', (0,.45,2.25)).add(box(1.5,.02,.03), 'black', (0,.905,.88), (0,0,0))
    if wreck: m.add(rbox(.5,.02,.6,.008), 'rust', (.3,.915,1.3), (4,20,0)).add(rbox(.35,.02,.4,.008), 'rust', (-.4,1.505,-.4), (0,40,0)).add(rbox(.012,.35,.6,.005), 'rust', (-hw*1.012,.6,.2), (10,0,0))
    return m
def fence(l=2.):
    m = M()
    for y in (.3,.62,.92): m.add(box(l,.13,.035), 'wood3' if y > .9 else 'wood', (0,y,-.035), (0,0,.6 if y == .62 else -.3), shade=(.3,.85))
    m.add(box(.11,1.12,.11), 'wood2', (-l/2,.56,.03), shade=(.1,.9)).add(box(.13,.03,.13), 'wood3', (-l/2,1.13,.03)); return m
def lamp():
    m = M().add(lathe([(.16,0),(.15,.12),(.075,.2),(.06,.9),(.048,4.1)], 10), 'metal2', shade=(.1,.9)).add(limb(.045,.04,1.1,8), 'metal2', (0,4.0,0), (0,0,-86)).add(rbox(.5,.09,.2,.03), 'metal2', (-1.15,4.05,0), shade=(.4,.9)).add(box(.36,.03,.14), 'lampwarm', (-1.17,4.0,0), shade=(.9,1)); return m
def cone(): return M().add(box(.34,.03,.34), 'cone', (0,.015,0), shade=(.2,.6)).add(lathe([(.13,.03),(.095,.2)], 12), 'cone', shade=(.4,.8)).add(lathe([(.095,.2),(.068,.33)], 12), 'white', shade=(.6,.9)).add(lathe([(.068,.33),(.03,.5)], 12), 'cone', shade=(.6,1))
def mailbox(): return M().add(box(.1,1.0,.1), 'wood2', (0,.5,0), shade=(.1,.8)).add(rbox(.2,.2,.42,.06,2), 'mail', (0,1.1,.04), shade=(.3,.95)).add(box(.02,.16,.05), 'lampred', (.11,1.2,-.02))
def trash(): return M().add(lathe([(.24,0),(.29,.75)], 14), 'bin', shade=(.05,.9)).add(lathe([(.31,.75),(.31,.8),(.2,.88),(.03,.9)], 14), 'bin', shade=(.6,1)).add(cyl(.05,.04,8), 'metal2', (0,.92,0))
def sign(): return M().add(cyl(.03,2.2,8), 'metal', (0,1.1,0), shade=(.1,.9)).add(cyl(.33,.02,8), 'white', (0,2.05,-.04), (90,22.5,0), shade=(.8,1)).add(cyl(.305,.024,8), 'lampred', (0,2.05,-.041), (90,22.5,0), shade=(.6,.8)).add(box(.34,.07,.012), 'white', (0,2.05,-.058))

# ---- 家具 ----
def bed(): 
    m = M().add(box(1.5,.24,2.1), 'wood2', (0,.2,0), shade=(.1,.7)).add(rbox(1.5,.9,.1,.03), 'wood', (0,.45,1.05), shade=(.2,.95)).add(rbox(1.42,.22,2.0,.07,2), 'sheet', (0,.4,-.02), shade=(.3,.95)).add(rbox(1.48,.2,1.3,.07,2), 'blanket', (0,.43,-.38), shade=(.15,.95)).add(rbox(1.46,.05,.22,.02), 'sheet', (0,.525,.3), shade=(.6,1))
    for s in (-1, 1): m.add(rbox(.58,.14,.36,.06,2), 'pillow', (s*.34,.55,.74), (-8,s*4,0), shade=(.4,1))
    return m
def nightstand(): return M().add(box(.45,.5,.4), 'wood', (0,.25,0), shade=(.1,.85)).add(box(.49,.03,.44), 'wood3', (0,.515,0)).add(box(.38,.17,.02), 'wood3', (0,.36,-.2)).add(box(.08,.02,.03), 'chrome', (0,.36,-.215)).add(cyl(.06,.03,10), 'metal2', (0,.545,0)).add(cyl(.015,.22,6), 'metal2', (0,.65,0)).add(lathe([(.14,.72),(.09,.92)], 12), 'lampwarm', shade=(.7,1))
def shelf():
    m = M(); w = 1.6; g = np.random.default_rng(4)
    for s in (-1, 1): m.add(box(.05,1.8,.4), 'wood2', (s*(w/2-.025),.9,0), shade=(.1,.95))
    m.add(box(w,1.8,.03), 'wood2', (0,.9,.185), shade=(.0,.4))
    for y in (.06,.5,.94,1.38,1.78): m.add(box(w,.04,.4), 'wood', (0,y,0), shade=(.4,.9))
    for y in (.08,.52,.96,1.4):
        x = -w/2+.1
        while x < w/2-.12:
            if g.uniform() < .8: bw, h = g.uniform(.03,.06), g.uniform(.2,.32); m.add(box(bw,h,.22), ('book1','book2','book3','leaf2','white')[g.integers(5)], (x,y+h/2,-.03), shade=(.3,.9)); x += bw+.004
            else: m.add(cyl(.045,.12,8), ('metal','lampred','chrome')[g.integers(3)], (x+.04,y+.06,-.06)); x += g.uniform(.12,.3)
    return m
def table(): 
    m = M().add(rbox(1.8,.06,1.0,.02), 'wood3', (0,.75,0), shade=(.4,.95)).add(box(1.6,.08,.8), 'wood2', (0,.69,0))
    for x in (-.8,.8):
        for z in (-.4,.4): m.add(box(.08,.7,.08), 'wood2', (x,.35,z), shade=(.1,.8))
    return m.add(cyl(.12,.02,14), 'white', (.3,.79,.1)).add(lathe([(.04,.78),(.055,.9)], 10), 'book2', (-.1,0,-.2)).add(cyl(.035,.24,8), 'leaf2', (-.5,.9,.15)).add(cyl(.015,.09,6), 'leaf2', (-.5,1.05,.15)).add(box(.3,.02,.22), 'white', (-.45,.79,-.2), (0,20,0))
def chair():
    m = M().add(rbox(.44,.05,.44,.02), 'wood', (0,.46,0)).add(rbox(.42,.2,.035,.015), 'wood', (0,.86,-.2)).add(box(.42,.06,.03), 'wood', (0,.65,-.2))
    for x in (-.19,.19): m.add(box(.045,.98,.045), 'wood2', (x,.49,-.2), shade=(.1,.9)).add(box(.045,.45,.045), 'wood2', (x,.225,.19), shade=(.1,.6))
    return m
def counter(w=2.4):
    m = M().add(box(w,.85,.56), 'counter2', (0,.46,.02), shade=(.1,.8)).add(box(w,.08,.5), 'black', (0,.04,.02)).add(rbox(w+.04,.05,.62,.015), 'counter', (0,.91,0), shade=(.6,1)); n = int(w/.6)
    for k in range(n): x = (k-(n-1)/2)*w/n; m.add(rbox(w/n-.04,.6,.02,.008), 'wood', (x,.42,-.265), shade=(.2,.9)).add(rbox(w/n-.04,.13,.02,.008), 'wood', (x,.81,-.265)).add(box(.12,.018,.025), 'chrome', (x,.81,-.285)).add(box(.018,.12,.025), 'chrome', (x+.18*(1 if k % 2 else -1),.62,-.285))
    return m.add(box(.5,.02,.38), 'metal2', (-w*.2,.932,0), shade=(.2,.4)).add(box(.54,.012,.42), 'chrome', (-w*.2,.929,0)).add(limb(.018,.018,.25,6), 'chrome', (-w*.2,1.17,.2)).add(limb(.014,.014,.18,6), 'chrome', (-w*.2,1.16,.2), (75,0,0)).add(box(.5,.03,.45), 'black', (w*.28,.935,0)).add(cyl(.09,.012,12), 'metal2', (w*.28-.12,.955,-.1)).add(cyl(.09,.012,12), 'metal2', (w*.28+.12,.955,-.1)).add(lathe([(.1,0),(.11,.12)], 12), 'lampred', (w*.28+.12,.955,.1))
def fridge(): return M().add(rbox(.72,1.75,.66,.04,2), 'fridge', (0,.9,0), shade=(.15,1)).add(box(.7,.02,.02), 'metal2', (0,1.22,-.33)).add(box(.03,.35,.04), 'chrome', (-.28,.95,-.35)).add(box(.03,.25,.04), 'chrome', (-.28,1.42,-.35)).add(box(.12,.15,.01), 'book3', (.1,1.45,-.335), (0,0,5)).add(box(.1,.1,.01), 'flower2', (.16,1.0,-.335), (0,0,-7))
def sofa():
    m = M().add(rbox(1.9,.36,.85,.07,2), 'fabric1', (0,.24,0), shade=(.05,.6)).add(rbox(1.9,.55,.26,.1,2), 'fabric1', (0,.6,.32), shade=(.2,.95))
    for s in (-1, 1): m.add(rbox(.24,.42,.88,.09,2), 'fabric1', (s*.87,.46,-.01), shade=(.2,.95)).add(rbox(.76,.17,.62,.06,2), 'fabric2', (s*.385,.47,-.08), shade=(.2,1)).add(rbox(.7,.36,.14,.06,2), 'fabric2', (s*.375,.7,.18), (-10,0,0), shade=(.2,1))
    return m.add(rbox(.36,.34,.12,.05,2), 'book1', (-.5,.7,.03), (-20,15,8), shade=(.3,1))
def rug(w, d):
    m = M(); k = 0
    for i, (c, s) in enumerate((('rug2',0),('rug1',.1),('rug2',.3),('rug1',.36))): m.add(box(w-s*2,.012,d-s*2), c, (0,.036+i*.003,0), shade=(.7,.8))
    return m
def window(w=1.5, h=1.1):     # 壁の内側の面に付ける。前(Z-)が部屋側
    m = M().add(box(w,h,.02), 'glass2', (0,0,.0), shade=(.35,1)).add(box(w*.36,h*1.05,.012), 'white', (0,0,-.012), (0,0,28), shade=(.95,1)) if 0 else M().add(box(w,h,.02), 'glass2', (0,0,0), shade=(.35,1))
    for s in (-1, 1): m.add(box(.08,h+.16,.06), 'trim', (s*(w/2+.02),0,-.01)).add(rbox(.26,h+.3,.07,.03), 'blanket', (s*(w/2+.06),-.04,-.06), shade=(.2,.95))
    m.add(box(w+.12,.08,.06), 'trim', (0,h/2+.04,-.01)).add(box(w+.24,.06,.13), 'trim', (0,-h/2-.03,-.04)).add(box(.035,h,.035), 'trim', (0,0,-.01)).add(box(w,.035,.035), 'trim', (0,.05,-.01)).add(cyl(.018,w+.7,6), 'metal2', (0,h/2+.16,-.08), (0,0,90)); return m
def picture(c='book2'): return M().add(box(.6,.45,.03), 'wood2', shade=(.4,.8)).add(box(.5,.35,.034), 'white').add(box(.42,.27,.038), c, shade=(.2,1)).add(box(.42,.09,.04), 'leaf1', (0,-.09,0))
def barricade():
    m = M()
    for x in (-.85,.85): m.add(box(.08,1.05,.08), 'wood2', (x,.5,.0), shade=(.1,.8)).add(box(.09,.06,.7), 'wood2', (x,.03,0)).add(box(.06,.55,.06), 'wood2', (x,.25,.17), (32,0,0))
    for y in (.45,.88):
        for k in range(8): m.add(box(.25,.2,.035), 'lampred' if k % 2 else 'white', (-.875+k*.25,y,-.06), shade=(.4,.95))
    return m

# ---- 公園、キャンプ、置き場、バス ----
def prism(w, h, d):
    """屋根の形の三角柱。底のまん中が原点。"""
    a, b, c = (-w/2,0), (w/2,0), (0,h); P, N, T = [], [], []; l = math.hypot(h, w/2)
    for q, n in (((a,c),(-h/l,w/2/l)),((b,c),(h/l,w/2/l))): k = len(P); P += [(x,y,z) for x, y in q for z in (-d/2,d/2)]; N += [(*n,0)]*4; T += [(k,k+1,k+2),(k+1,k+3,k+2)]
    for z, n in ((-d/2,-1),(d/2,1)): k = len(P); P += [(*q,z) for q in (a,b,c)]; N += [(0,0,n)]*3; T += [(k,k+1,k+2)]
    return np.array(P, float), np.array(N, float), np.array(T)
def container(c='car2'):
    """長さ6mの輸送用コンテナ。両開きの扉がZ-側。"""
    m = M().add(box(2.36,2.4,5.94), c, (0,1.26,0))
    for s in (-1, 1):
        for k in range(10): m.add(box(.05,2.2,.3), c, (s*1.19,1.27,-2.66+k*.591))
        for y in (.09,2.46): m.add(box(.12,.14,6), c, (s*1.17,y,0))
        for z in (-2.95,2.95): m.add(box(.14,2.5,.14), c, (s*1.17,1.26,z))
        for x in (.18,.95): m.add(cyl(.022,2.3,6), 'chrome', (s*x,1.26,-3.02)).add(box(.2,.04,.05), 'chrome', (s*x,1.1,-3.04))
        m.add(box(1.1,2.2,.05), c, (s*.57,1.26,-2.98))
    for k in range(6): m.add(box(2.2,.04,.5), c, (0,2.47,-2.5+k*1.))
    return m
def tent(c='fabric1'):
    m = M().add(prism(2.5,1.65,2.9), c).add(prism(1.2,1.25,.03), 'black', (0,.01,-1.455)).add(box(2.3,.02,3.4), 'fabric2', (0,.012,-.1)).add(cyl(.02,3.0,6), 'metal2', (0,1.64,0), (90,0,0)).add(cyl(.02,1.66,6), 'metal2', (0,.83,-1.5))
    for s in (-1, 1): m.add(box(.5,1.32,.012), c, (s*.5,.62,-1.47), (0,s*18,s*33))
    return m
def campfire():
    m = M()
    for k in range(9): a = k*.698; m.add(ball(7,4), 'rock' if k % 2 else 'rock2', (math.sin(a)*.5,.07,math.cos(a)*.5), (0,k*50,k*17), (.16,.11,.13))
    for k in range(4): m.add(cyl(.055,.75,7), 'wood2', (0,.14,0), (72,k*45,0))
    return m.add(cyl(.34,.03,10), 'black', (0,.02,0))
def bench():
    m = M()
    for z in (-.16,0,.16): m.add(box(1.7,.04,.13), 'wood', (0,.45,z))
    for y in (.68,.86): m.add(box(1.7,.13,.035), 'wood', (0,y,.27+(y-.68)*.3))
    for s in (-1, 1): m.add(box(.06,.45,.42), 'metal2', (s*.7,.22,0)).add(box(.05,.55,.05), 'metal2', (s*.7,.68,.31), (12,0,0))
    return m
def picnic():
    m = M()
    for k in range(4): m.add(box(1.8,.045,.18), 'wood3' if k % 2 else 'wood', (0,.74,-.3+k*.2))
    for s in (-1, 1):
        for k in (0, 1): m.add(box(1.8,.045,.14), 'wood', (0,.44,s*(.68+k*.16)))
        m.add(box(.07,.07,1.75), 'wood2', (s*.65,.40,0)).add(box(.07,.07,.8), 'wood2', (s*.65,.69,0))
        for q in (-1, 1): m.add(box(.07,.82,.07), 'wood2', (s*.65,.36,q*.42), (q*-26,0,0))
    return m
def swing():
    m = M().add(cyl(.045,3.4,8), 'metal', (0,2.2,0), (0,0,90))
    for s in (-1, 1):
        for q in (-1, 1): m.add(cyl(.04,2.36,8), 'metal', (s*1.65,1.1,q*.42), (q*-21,0,0))
        for x in (-.2,.2): m.add(cyl(.012,1.7,5), 'metal2', (s*.75+x,1.34,s*.12), (s*-8,0,0))
        m.add(rbox(.48,.04,.2,.015), 'black', (s*.75,.5,s*.24))
    return m
def slide():
    m = M().add(box(.6,.05,.6), 'metal', (0,1.5,.95)).add(box(.5,.03,2.5), 'chrome', (0,.86,-.4), (-33,0,0)).add(box(.5,.03,.5), 'chrome', (0,.185,-1.67))
    for s in (-1, 1):
        m.add(box(.04,.16,2.5), 'lampred', (s*.27,.93,-.4), (-33,0,0)).add(cyl(.03,2.2,7), 'lampred', (s*.28,1.1,1.25)).add(cyl(.03,1.5,7), 'lampred', (s*.28,.75,.66)).add(box(.03,.04,.6), 'lampred', (s*.28,2.1,.95))
    for k in range(5): m.add(cyl(.02,.56,6), 'metal2', (0,.25+k*.27,1.25), (0,0,90))
    return m
def bus():
    """長さ9mのバス。前がZ+。"""
    m = M().add(rbox(2.4,2.0,7.6,.12,2), 'bus', (0,1.75,-.65)).add(rbox(2.2,1.1,1.6,.14,2), 'bus', (0,1.0,3.7)).add(rbox(2.3,.1,7.4,.05), 'white', (0,2.77,-.65)).add(box(2.44,.09,7.6), 'black', (0,1.35,-.65)).add(box(2.44,.09,7.6), 'black', (0,1.05,-.65)).add(box(2.2,.35,8.8), 'black', (0,.6,-.05))
    m.add(box(1.9,.75,.03), 'glass', (0,2.15,3.165)).add(box(1.7,.6,.03), 'glass', (0,2.15,-4.46)).add(box(1.5,.35,.03), 'metal2', (0,1.0,4.5)).add(rbox(2.3,.2,.16,.04), 'metal2', (0,.55,4.55)).add(rbox(2.3,.2,.16,.04), 'metal2', (0,.55,-4.5)).add(box(.8,1.7,.03), 'bus', (0,1.6,-4.47))
    for s in (-1, 1):
        for k in range(9): m.add(box(.03,.62,.62), 'glass', (s*1.2,2.12,-4.0+k*.78))
        for z in (-3.0,2.9): m.add(cyl(.46,.26,16), 'tire', (s*1.05,.46,z), (0,0,90)).add(cyl(.25,.28,10), 'chrome', (s*1.05,.46,z), (0,0,90)).add(cyl(.56,.2,16), 'black', (s*1.04,.52,z), (0,0,90))
        m.add(rbox(.26,.2,.05,.03), 'lampwarm', (s*.85,1.05,4.52)).add(rbox(.2,.2,.05,.03), 'lampred', (s*1.0,1.6,-4.47)).add(rbox(.2,.2,.05,.03), 'lampwarm', (s*.95,2.62,3.17))
    return m

# ---- 教会の墓石と、ガソリンスタンドの給油機 ----
def grave(cross=False):
    m = M().add(rbox(.8,.14,.36,.03), 'rock', (0,.07,0), shade=(.05,.5)).add(box(.7,.02,1.5), 'rock2', (0,.01,-.95), shade=(.1,.4))
    if cross: return m.add(rbox(.17,1.0,.15,.02), 'stone', (0,.6,0), shade=(.2,1)).add(rbox(.62,.17,.15,.02), 'stone', (0,.8,0), shade=(.4,1))
    return m.add(rbox(.66,.7,.15,.03), 'stone', (0,.46,0), shade=(.2,.95)).add(cyl(.33,.148,20), 'stone', (0,.79,0), (90,0,0), shade=(.5,1)).add(box(.4,.03,.012), 'rock2', (0,.72,-.078)).add(box(.3,.03,.012), 'rock2', (0,.62,-.078))
def pump():
    """給油機。画面とノズルは両側にある。"""
    m = M().add(rbox(1.1,.12,.9,.04), 'curb', (0,.05,0), shade=(.1,.6)).add(rbox(.8,1.25,.44,.04), 'lampred', (0,.72,0), shade=(.1,.9)).add(rbox(.84,.34,.48,.04), 'white', (0,1.48,0), shade=(.5,1))
    for s in (-1, 1):
        m.add(box(.5,.24,.02), 'glass', (0,1.1,s*.225)).add(box(.5,.05,.02), 'white', (0,.9,s*.225)).add(box(.6,.12,.02), 'lampred', (0,1.5,s*.245))
        m.add(box(.07,.24,.1), 'black', (s*.43,1.0,.08)).add(cyl(.022,.75,6), 'black', (s*.47,.68,-.04), (8,0,s*7)).add(cyl(.018,.2,6), 'metal2', (s*.45,1.14,.05), (40,0,0))
    return m
