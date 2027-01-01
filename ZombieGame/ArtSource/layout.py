"""町の配置。Unityへの書き出しと、確認用の描画の両方がこれを読む。"""
import math
import numpy as np
import parts
from geo import *
import models as m

MESH = {}      # 名前 → (Mesh, 質感)
OBJ = []       # dict(name, group, mesh, mat, pos, ry, box/cap, shadow)
def mesh(name, me, mat='Palette'): MESH[name] = (me, mat); return name
def put(name, me, pos, ry=0, group='Props', col=None, shadow=True, scale=1., cut=False): OBJ.append(dict(name=name, mesh=me, pos=tuple(map(float, pos)), ry=float(ry), group=group, col=col or [], shadow=shadow, scale=scale, cut=cut))
def boxc(x, y, z, cx=0, cy=None, cz=0): return ('box', (x, y, z), (cx, y/2 if cy is None else cy, cz))
def capc(r, h): return ('cap', (r, h), (0, h/2, 0))
def flat(me, x0, z0, x1, z1, y, tile, off=(0,0)):
    P = [(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)]; return me.raw(P, [(0,1,0)]*4, [((x+off[0])/tile, (z+off[1])/tile) for x,_,z in P], [(0,1,2),(0,2,3)])
def wall(me, a, b, y0, y1, n, tu, tv):        # aからbへの縦の面。nは面の向き
    a, b = np.array(a, float), np.array(b, float); l = np.linalg.norm(b-a); P = [(a[0],y0,a[1]),(b[0],y0,b[1]),(b[0],y1,b[1]),(a[0],y1,a[1])]; return me.raw(P, [(n[0],0,n[1])]*4, [(0,y0/tv),(l/tu,y0/tv),(l/tu,y1/tv),(0,y1/tv)], [(0,1,2),(0,2,3)])
def decal(me, kind, x, z, s, ry=0, y=.03, asp=1.):
    i, j = {'dirt': (0,1), 'blood': (1,1), 'oil': (0,0), 'leaves': (1,0)}[kind]; R = rot(0, ry, 0); P = [R@np.array([dx*s*asp, 0, dz*s])+np.array([x, y, z]) for dx, dz in ((-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5))]; e = .004
    return me.raw(P, [(0,1,0)]*4, [((i+u)/2, (j+v)/2) for u, v in ((e,e),(1-e,e),(1-e,1-e),(e,1-e))], [(0,1,2),(0,2,3)])
G = np.random.default_rng(12)

# ---- 広さと道。町は一辺160m。南北の道が3本、東西の道が4本。COREは、プレイヤーが始まる、まん中の街区の広さ ----
HALF, CORE = 80., 40.; OUT = 120; WAYS = ((-62., -56.), (-10., -4.), (50., 56.)); CROSS = ((-68., -62.), (-28., -22.), (20., 26.), (60., 66.)); WALK = 1.5          # 道の端の座標。WALKは歩道の幅
PAVED = []       # 草を生やさない四角 (x0, z0, x1, z1)
def pave(me, x0, z0, x1, z1, y, tile): PAVED.append((x0, z0, x1, z1)); return flat(me, x0, z0, x1, z1, y, tile)
def lengths(gaps):       # 交差する道をよけた、道に沿う区間
    e = [-OUT]+[v for g in gaps for v in g]+[OUT]; return list(zip(e[::2], e[1::2]))
ALONG = {'NS': lengths(CROSS), 'EW': lengths(WAYS)}

# ---- 地面 ----
put('Grass', mesh('Grass', flat(Mesh(), -OUT,-OUT,OUT,OUT, 0, 7.), 'Grass'), (0,0,0), group='Ground', col=[('box',(HALF*2,1,HALF*2),(0,-.5,0))], shadow=False)
road, side = Mesh(), Mesh()
for x0, x1 in WAYS:
    for z in range(-OUT, OUT, 10): pave(road, x0, z, x1, z+10, .008, 6.)
for a, b in ALONG['EW']:
    for z0, z1 in CROSS:
        for x in np.arange(a, b, 10): pave(road, x, z0, min(x+10, b), z1, .008, 6.)
put('Road', mesh('Road', road, 'Asphalt'), (0,0,0), group='Ground', shadow=False)
mesh('Curb', Mesh().add(box(.16,.12,1.97), 'curb')); mesh('Dash', Mesh().add(box(.14,.008,1.8), 'line')); mesh('EdgeLine', Mesh().add(box(.09,.006,8), 'line')); mesh('Stripe', Mesh().add(box(.42,.006,2.), 'line')); mesh('Manhole', Mesh().add(cyl(.38,.012,20), 'metal2').add(cyl(.33,.014,20), 'metal').add(box(.05,.017,.5), 'metal2', (-.12,0,0)).add(box(.05,.017,.5), 'metal2', (.12,0,0)).add(box(.05,.017,.6), 'metal2'))
SEEN = HALF+26        # 画面に映ることがある範囲
def street(at, along, name):     # 1本の道の歩道、縁石、線。atは道の両端、alongは道に沿う区間
    turn = name == 'EW'; pos = lambda u, v, y: (v,y,u) if turn else (u,y,v); mid = sum(at)/2
    for a, b in along:
        for u0, u1, c in ((at[1], at[1]+WALK, at[1]+.06), (at[0]-WALK, at[0], at[0]-.06)):
            pave(side, *((a,u0,b,u1) if turn else (u0,a,u1,b)), .022, 1.5)
            for v in np.arange(max(a, -SEEN), min(b, SEEN)-.1, 2): put('Curb', 'Curb', pos(c+G.uniform(-.006,.006), v+1, -.026+G.uniform(-.004,.004)), 90*turn+G.integers(2)*180+G.uniform(-.25,.25), 'Ground')
        n = int((min(b, SEEN)-max(a, -SEEN)-2)//8); s = b-1-n*8 if a == -OUT else a+1
        for k in range(n):
            for u in (at[0]+.45, at[1]-.45): put('Edge Line', 'EdgeLine', pos(u, s+k*8+4, .0075), 90*turn+G.integers(2)*180, 'Ground', shadow=False)
            for q in (2, 6): put('Dash', 'Dash', pos(mid+G.uniform(-.01,.01), s+k*8+q, .0075), 90*turn+G.integers(2)*180, 'Ground', shadow=False)
[street(w_, ALONG['NS'], 'NS') for w_ in WAYS]; [street(c, ALONG['EW'], 'EW') for c in CROSS]
for (x0, x1), (z0, z1) in ((w_, c) for w_ in WAYS for c in CROSS):             # 横断歩道
    for k in range(6):
        for z in (z0-1.6, z1+1.6): put('Stripe', 'Stripe', (x0+.75+k*.9,.0077,z), G.integers(2)*180, 'Ground', shadow=False)
        for x in (x0-1.6, x1+1.6): put('Stripe', 'Stripe', (x,.0077,z0+.75+k*.9), 90+G.integers(2)*180, 'Ground', shadow=False)
for x, z, r in ((-8.4,-7.5,25), (-5.6,31,70), (16.5,-26.4,10), (-24,21.6,50), (24,24.6,-30), (-26,-23.2,15), (51.6,-40,20), (54.4,8,70), (52,44,140), (-60.5,-9,35), (-57.4,38,80), (-61,-48,10), (16,-63.4,60), (-30,-66.6,25), (30,62,15), (-28,64.4,100), (68,-24.2,40), (-70,22,75)): put('Manhole', 'Manhole', (x,.006,z), r, 'Ground', shadow=False)
# 家の前の小道と、置き場、駐車場
for x0, z0, x1, z1 in ((-2.5,1,5.3,2.2),(5.3,1,7,3), (-24.2,3,-11.5,4.2),(-25.9,3,-24.2,5), (29.3,4.4,31,6),(29.3,3.2,48.5,4.4), (8.3,27.5,10,29.5), (-24,27.5,-22.3,29), (-2.5,-36.4,4,-34.9), (24.5,27.5,31.5,29.5)): pave(side, x0, z0, x1, z1, .018, 1.2)
pave(side, -38.5,-39,-13,-30.5, .016, 3.)
for x0, z0, x1, z1 in ((-24.4,45.6,-22.7,47),(-24.4,44.4,-11.5,45.6), (-46.7,27.5,-45,43), (18.5,44,21.5,46),(-2.5,42.4,21.5,44), (67,27.5,71,33), (57.5,44.4,69,45.6),(67.3,45.6,69,47), (57.5,8.6,62,10.1), (57.5,-11.4,63,-9.9), (57.5,-44.2,63,-40.8), (19,67.5,23,69.7), (37.3,67.5,39,70.5), (-35,67.5,-31,69.7),
                       (-73.7,43.4,-63.5,44.6),(-73.7,44.6,-72,46), (-71.4,-1.6,-63.5,-.4),(-71.4,-.4,-69.7,2), (-72.7,-60.5,-71,-46), (-54.5,6.6,-51,8.1), (-47.4,-60.5,-45.7,-44), (11,-60.5,15,-56), (-2.5,-76.6,4,-75.1), (-54.5,-76.4,-46,-74.9)): pave(side, x0, z0, x1, z1, .018, 1.2)      # 外側の街区
pave(side, -40,-60.5,-18,-55, .016, 3.); pave(side, 33.5,-51,37,-50, .018, 1.2)
put('Sidewalk', mesh('Sidewalk', side, 'Concrete'), (0,0,0), group='Ground', shadow=False)
lot = Mesh(); [pave(lot, x, -39, x+7, -29.5, .007, 6.) for x in (18.,25.,32.)]; [pave(lot, x, -60.5, x+7.4, -51, .007, 6.) for x in (25.,32.4,39.8)]; [pave(lot, x, z, x+7, z+5, .007, 6.) for x in (58.,65.,72.) for z in (-59.5,-54.5)]; put('Parking', mesh('Parking', lot, 'Asphalt'), (0,0,0), group='Ground', shadow=False)
mesh('BayLine', Mesh().add(box(.1,.006,4.6), 'line')); [put('Bay Line', 'BayLine', (19.4+k*2.8,.0072,-36.4), 180*(k % 2), 'Ground', shadow=False) for k in range(7)]; [put('Bay Line', 'BayLine', (59.6+k*2.8,.0072,-57), 180*(k % 2), 'Ground', shadow=False) for k in range(7)]
dec = Mesh()
DIRT = [('dirt',1.5,-1.5,6,20,1),('dirt',3.7,-3,4,80,1),('dirt',9,-12,7,140,1.2),('dirt',-13.5,3,5,10,1),('dirt',14.5,6,6,60,1),('dirt',1,8,4,0,1),('dirt',-14.5,-14,6,33,1),('dirt',5,15,7,200,1.3),('dirt',13,16,5,90,1),
     ('oil',-6.1,-3,2.6,18,.8),('oil',-8.6,8.6,2.4,-10,.9),('blood',-3.6,-6.6,1.9,30,1),('blood',-5,4.6,2.3,100,1),('blood',6.1,2.3,1.5,200,1),('blood',10.6,-6.2,2.2,60,1),('blood',-12.6,12,1.8,0,1),
     ('leaves',6.2,-11.4,4.6,0,1),('leaves',13.8,-7.6,4.4,70,1),('leaves',-13.6,8.4,4.8,30,1),('leaves',-12.6,-8.7,4.5,99,1),('leaves',15.6,14.6,4.6,10,1),('leaves',-9.3,-12,3.5,45,1),('leaves',1.2,12,4,12,1),('leaves',-4.6,14.6,3.4,170,1),
     # 東の公園
     ('dirt',26,-8,8,20,1.2),('dirt',33.5,-7,7,100,1),('dirt',29,-15,8,50,1.2),('dirt',23,1,5,0,1),('dirt',37,9,6,80,1),('dirt',22,13,7,150,1.1),('blood',27.5,-11.5,2.2,40,1),('blood',33,3.7,1.6,10,1),('leaves',22.6,-13,4.8,10,1),('leaves',36.6,-15.4,4.6,60,1),('leaves',20.6,-3.6,4.2,120,1),('leaves',38,1,4,30,1),
     # 西のキャンプと家
     ('dirt',-27,-9,9,15,1.2),('dirt',-33,-13,8,70,1),('dirt',-20,-7,6,200,1),('dirt',-37,2,6,40,1),('dirt',-20,12,6,90,1),('dirt',-30,1.5,6,0,1.3),('blood',-24.5,-6.5,2.3,0,1),('blood',-31,-6,1.8,80,1),('blood',-25.2,3.6,1.7,30,1),('leaves',-36,-4,4.8,20,1),('leaves',-19,-14.5,4.6,75,1),('leaves',-37.4,15,4.6,10,1),('leaves',-22,-18.6,4,50,1),
     # 北と南
     ('dirt',0,33,7,10,1),('dirt',18,34,7,60,1),('dirt',37.6,33,5,20,1),('dirt',-16,34,7,30,1),('dirt',-35.6,33,8,80,1),('dirt',1,-36,6,0,1),('dirt',15.8,-34.5,5,70,1),('dirt',38,-34,5,10,1),('blood',28,28.6,2.2,0,1),('blood',-23,28.4,1.7,60,1),('blood',2.6,-35.6,1.8,20,1),('blood',24,-32.4,2.4,130,1),('blood',-27,-34.6,2.3,10,1),('leaves',18.4,37,4.6,40,1),('leaves',-1,37.4,4.4,0,1),('leaves',-34,37,4.6,100,1),('leaves',16.2,-37.6,4,20,1),
     # 道の上
     ('oil',13,-25.4,2.6,95,.8),('oil',-30,22.2,2.4,80,.9),('oil',21.6,-37,2.3,0,.8),('oil',32.6,-36.6,2.4,10,.9),('oil',-7.6,33,2.4,5,.9),('blood',-6.4,-24.6,2.6,45,1),('blood',18,23.6,2.2,10,1),('blood',-20,-25.6,2.1,100,1),('blood',-8.4,24,1.9,0,1),('blood',33,-24,2.3,70,1),('leaves',-3.2,-18.6,3.6,10,1),('leaves',9,-21.4,3.8,95,1),('leaves',30,19.4,3.8,85,1),('leaves',-32,-29,3.8,90,1),('leaves',-10.6,36,3.6,0,1)]
for k, (kind, x, z, s, ry, a) in enumerate(DIRT): decal(dec, kind, x, z, s, ry, .026+.0001*k if kind != 'dirt' else .002+.0001*k, a)
for x, z, s, r in ((4.6,6.6,1.7,20),(8.9,4.3,1.2,80),(32,9.4,1.8,40),(-28.4,9.2,1.7,10),(26.5,33,2,70),(9,-36,1.6,0)): decal(dec, 'blood', x, z, s, r, .046)
D = np.random.default_rng(41); n = 0
while n < 190:                           # 外側の街区は、同じくらいの多さで散らす
    x, z = D.uniform(-HALF+2, HALF-2, 2); kind = ('dirt','dirt','leaves','leaves','blood','oil')[D.integers(6)]; onroad = any(a+1.5 < x < b-1.5 for a, b in WAYS) or any(a+1.5 < z < b-1.5 for a, b in CROSS)
    if max(abs(x), abs(z)) < CORE+2 or onroad != (kind == 'oil'): continue
    decal(dec, kind, x, z, {'dirt': D.uniform(4,8), 'leaves': D.uniform(3.6,4.8), 'blood': D.uniform(1.6,2.5), 'oil': D.uniform(2.3,2.7)}[kind], D.uniform(0,360), .0065 if kind == 'dirt' else .034+.00004*n, D.uniform(.8,1.3) if kind == 'dirt' else 1.); n += 1
put('Decals', mesh('Decals', dec, 'Decals'), (0,0,0), group='Ground', shadow=False)

# ---- 色違いの壁紙や外壁: 名前 → (元の画像, 掛ける色) ----
TINT = {'Siding2': ('Siding', (.72,.86,1.)), 'Siding3': ('Siding', (.98,.84,.62)), 'Siding4': ('Siding', (.92,.60,.52)), 'Wallpaper2': ('Wallpaper', (.82,.95,1.)), 'StoreFloor': ('Concrete', (.95,.93,.86)), 'Siding5': ('Siding', (.74,.84,.66)), 'Siding6': ('Siding', (.60,.65,.70)), 'Wallpaper3': ('Wallpaper', (1.,.84,.74))}
tile = lambda n: TINT[n][0] if n in TINT else n

# ---- 家。南と西の壁は、中が見えるように低く切って描く。本当は高い壁なので、当たり判定はほかの壁と同じ高さにする ----
LOW, HI, TH = .9, 2.5, .2; mesh('Window', m.window(1.6,1.05)); mesh('PictureA', m.picture()); mesh('PictureB', m.picture('rug1'))
def house(n, x0, z0, x1, z1, door, trim, west=False, wide=1.7, inner=(), north=(), east=(), pics=(), looks=('Siding','Wallpaper','WoodFloor')):
    """1軒の家。doorは入口の中心 (西に開く家ではz、ほかはx)。trimは窓や幅木の形の名前で、作るのは最初の1回だけ。"""
    sid, pap = Mesh(), Mesh(); X0, X1, Z0, Z1 = x0+TH, x1-TH, z0+TH, z1-TH; d0, d1 = door-wide/2, door+wide/2; PAVED.append((x0-.1, z0, x1+.1, z1)); LL = (0, LOW); S = (1.8, 1.); W = (2.2, 2.2)
    gaps = lambda a, b, cut: [(a,d0),(d1,b)] if cut else [(a,b)]
    for a, b in gaps(z0, z1, west): wall(sid, (x0,a), (x0,b), *LL, (-1,0), *S)
    for a, b in gaps(x0, x1, not west): wall(sid, (a,z0), (b,z0), *LL, (0,-1), *S)
    wall(sid, (x1,z0), (x1,z1), 0, HI, (1,0), *S); wall(sid, (x0,z1), (x1,z1), 0, HI, (0,1), *S); wall(pap, (x0,Z1), (X1,Z1), 0, HI, (0,-1), *W); wall(pap, (X1,Z0), (X1,Z1), 0, HI, (-1,0), *W)
    for a, b in gaps(Z0, Z1, west): wall(pap, (X0,a), (X0,b), *LL, (1,0), *W)
    for a, b in gaps(X0, X1, not west): wall(pap, (a,Z0), (b,Z0), *LL, (0,1), *W)
    for a, b, c, d in inner:                # 部屋を分ける低い壁
        for p, q, m_ in (((a,b),(a,d),(-1,0)),((c,b),(c,d),(1,0)),((a,b),(c,b),(0,-1)),((a,d),(c,d),(0,1))): wall(pap, p, q, *LL, m_, *W)
    tag = '' if n == 'House' else n+' '; name = n.replace(' ', ''); put(tag+'Floor' if tag else 'House Floor', mesh(name+'Floor', flat(Mesh(), x0,z0,x1,z1, .022, 3.2), looks[2]), (0,0,0), group='House', shadow=False)
    put(n+' Siding', mesh(name+'Siding', sid, looks[0]), (0,0,0), group='House'); put(n+' Wallpaper', mesh(name+'Wallpaper', pap, looks[1]), (0,0,0), group='House', shadow=False)
    if trim not in MESH:
        tr = Mesh(); at = lambda x, y, z: (x-x0, y, z-z0)
        def cap(a, b, c, d, y): tr.add(box(c-a,.03,d-b), 'cut', at((a+c)/2, y+.012, (b+d)/2))
        [cap(x0, a, X0, b, LOW) for a, b in gaps(z0, z1, west)]; [cap(a, z0, b, Z0, LOW) for a, b in gaps(X0, x1, not west)]; cap(x0, Z1, x1, z1, HI); cap(X1, Z0, x1, Z1, HI); [cap(*q, LOW) for q in inner]
        for e in (d0, d1): tr.add(box(*((.28,LOW+.05,.09) if west else (.09,LOW+.05,.28))), 'trim', at(x0+.1, (LOW+.05)/2, e) if west else at(e, (LOW+.05)/2, z0+.1))
        tr.add(box(*((.3,.05,wide) if west else (wide,.05,.3))), 'wood2', at(x0+.1, .002, door) if west else at(door, .002, z0+.1)); tr.add(box(*((.7,.08,wide-.2) if west else (wide-.2,.08,.7))), 'stone', at(x0-.38, -.014, door) if west else at(door, -.014, z0-.38))
        tr.add(box(.05,LOW,.2), 'cut', at(x1, LOW/2, z0+.1)); tr.add(box(.2,HI-LOW,.02), 'cut', at(x1-.1, (HI+LOW)/2, Z0)); tr.add(box(.02,HI-LOW,.2), 'cut', at(x0, (HI+LOW)/2, z1-.1))
        for a, b, c, d in ((X0,Z1-.015,X1,Z1-.015),(X1-.015,Z0,X1-.015,Z1)): tr.add(box(max(c-a,.03),.13,max(d-b,.03)), 'trim', at((a+c)/2, .12, (b+d)/2)); tr.add(box(max(c-a,.03),.07,max(d-b,.03)), 'trim', at((a+c)/2, 2.44, (b+d)/2))
        mesh(trim, tr)
    put(n+' Trim', trim, (x0,0,z0), group='House', shadow=False); xm, zm = (x0+x1)/2, (z0+z1)/2
    for i, (w_, u) in enumerate([('N',u) for u in north]+[('E',u) for u in east]+list(pics)): k = i-len(north)-len(east); put(f'{n} Window {i+1}' if k < 0 else f'{n} Picture {k+1}', 'Window' if k < 0 else 'Picture'+'AB'[k % 2], (u,1.65,Z1-.03) if w_ == 'N' else (X1-.03,1.65,u), 0 if w_ == 'N' else 90, 'House', shadow=False)
    B = [('North',(xm,HI/2,z1-.1),(x1-x0,HI,TH)),('East',(x1-.1,HI/2,(z0+Z1)/2),(TH,HI,Z1-z0))]
    B += [('West'+' AB'[k*west:][:2*west], (x0+.1,HI/2,(a+b)/2), (TH,HI,b-a)) for k, (a, b) in enumerate(gaps(z0, Z1, west))]+[('South'+(' A',' B')[k]*(not west), ((a+b)/2,HI/2,z0+.1), (b-a,HI,TH)) for k, (a, b) in enumerate(gaps(X0, X1, not west))]+[('Inner', ((a+c)/2,HI/2,(b+d)/2), (c-a,HI,d-b)) for a, b, c, d in inner]
    for w_, p, s in B: put(f'{n} Wall {w_}'.rstrip(), None, p, group='House', col=[('box', s, (0,0,0))], cut=w_ not in ('North','East'))
FURN = {'Bed': ('Bed', boxc(1.5,.6,2.15)), 'Nightstand': (m.nightstand, boxc(.5,.7,.45)), 'Shelf': (m.shelf, boxc(1.6,1.8,.42)), 'Table': (m.table, boxc(1.8,.8,1.)), 'Counter': (m.counter, boxc(2.45,.95,.62)), 'Fridge': (m.fridge, boxc(.72,1.8,.7)), 'Sofa': ('Sofa', boxc(1.95,.8,.85)), 'Chair': (m.chair, boxc(.44,.95,.44)), 'RugBedroom': (lambda: m.rug(2.6,1.9), None), 'RugDining': (lambda: m.rug(2.9,2.3), None)}
COUNT = {}
def furnish(items):
    for k, x, z, ry in items:
        me, c = FURN[k]; k in MESH or mesh(k, me if isinstance(me, str) else me(), 'Soft' if isinstance(me, str) else 'Palette'); COUNT[k] = i = COUNT.get(k, 0)+1; put(f'{"Rug" if k[:3] == "Rug" else k} {i}', k, (x,.02 if c else -.004,z), ry, 'Furniture', [c] if c else None, shadow=bool(c))
SHELL = dict(north=(4.,9.9), east=(5.6,), pics=(('N',6.4),('E',8.6)))     # 最初の家の窓と絵
house('House', 2,3,12,11, 6.15, 'HouseTrim', inner=((7.4,7.8,7.6,10.8),), **SHELL)
furnish((('Bed',3.05,9.55,0),('Nightstand',4.15,10.5,0),('Shelf',5.95,10.55,0),('Table',9.6,6,0),('Counter',9.6,10.45,0),('Fridge',11.3,10.4,0),('Sofa',11.2,4.6,90),('Chair',9.15,5.25,8),('Chair',10.1,6.8,172),('Chair',8.35,5.95,75),('RugBedroom',4.9,7.6,0),('RugDining',9.5,6,0)))
house('East House', 26,6,36,14, 30.15, 'HouseTrim', inner=((31.4,10.8,31.6,13.8),), north=(28,33.9), east=(8.6,), pics=(('N',30.4),('E',11.6)), looks=('Siding2','Wallpaper2','WoodFloor'))
furnish((('Counter',28.4,13.45,0),('Fridge',30.1,13.4,0),('Table',28.2,9.4,90),('Chair',27.2,9.2,95),('Chair',29.3,9.8,-80),('Bed',34.85,12.55,0),('Nightstand',33.7,13.5,0),('Shelf',32.4,13.55,0),('Sofa',35.2,8.2,90),('RugDining',33.2,8.4,90),('Chair',32.4,7.2,190)))
house('West House', -31.5,5,-20.5,13.5, -25.05, 'HouseTrimC', inner=((-28,9.6,-27.8,13.3),(-24.4,9.6,-24.2,13.3)), north=(-29.8,-22.4), east=(7.6,), pics=(('N',-26.1),('E',10.6)), looks=('Siding3','Wallpaper','WoodFloor'))
furnish((('Bed',-30.45,12.05,0),('Nightstand',-29.35,13,0),('RugBedroom',-29.6,8.4,0),('Shelf',-26.1,13.05,0),('Table',-22.4,7.3,0),('Chair',-23.0,8.2,170),('Chair',-21.9,6.4,5),('Counter',-22.6,12.95,0),('Sofa',-30.9,7.2,-90),('RugDining',-22.6,7.4,0)))
house('North House', 5,29.5,15,37.5, 9.15, 'HouseTrim', inner=((10.4,34.3,10.6,37.3),), north=(7,12.9), east=(32.1,), pics=(('N',9.4),('E',35.1)), looks=('Siding3','Wallpaper2','WoodFloor'))
furnish((('Table',7.6,34.6,0),('Chair',6.9,33.7,10),('Chair',8.3,35.5,185),('Counter',7.2,36.95,0),('Fridge',8.95,36.9,0),('Bed',13.9,36.05,0),('Nightstand',12.8,37,0),('Sofa',14.2,31.6,90),('Shelf',11.55,37.05,0),('RugDining',12.6,32.2,0)))
house('Northwest House', -29.5,29,-18.5,37.5, -23.15, 'HouseTrimC', inner=((-26,33.6,-25.8,37.3),(-22.4,33.6,-22.2,37.3)), north=(-27.8,-20.4), east=(31.6,), pics=(('N',-24.1),('E',34.6)), looks=('Siding2','Wallpaper','WoodFloor'))
furnish((('Counter',-27.9,36.95,0),('Fridge',-20.6,36.9,0),('Table',-27.4,31.6,90),('Chair',-28.4,31.3,85),('Chair',-26.3,32.0,-95),('Bed',-19.5,35.9,0),('Shelf',-24.1,37.05,0),('Sofa',-19.3,31,90),('RugBedroom',-21.6,31.2,90)))
house('South House', 4,-39,14,-31, -35.65, 'HouseTrimF', west=True, inner=((8.6,-34.6,8.8,-31.2),), north=(6.3,11.4), east=(-36.6,), pics=(('E',-33.6),), looks=('Siding','Wallpaper2','WoodFloor'))
furnish((('Bed',12.85,-32.45,0),('Nightstand',11.75,-31.5,0),('Shelf',9.8,-31.45,0),('Counter',6.3,-31.55,0),('Table',7,-37.4,0),('Chair',6.4,-36.4,175),('Chair',7.7,-38.3,-10),('Sofa',13.2,-36.6,90),('RugDining',11.4,-36.6,90)))
house('Store', 21,29.5,35,38.5, 28, 'StoreTrim', wide=3., north=(24,32), east=(33.4,), pics=(('N',28),('E',36.4)), looks=('Siding4','Wallpaper2','StoreFloor'))
furnish([('Shelf',x,z,ry) for x in (23.6,26.6) for z in (33.3,35.8) for ry in (0,)]+[('Shelf',x,38.05,0) for x in (22.4,24.1,25.8,30.2)]+[('Counter',32.2,33.2,90),('Fridge',34.3,38,0),('Fridge',33.5,38,0),('Chair',33.2,32.6,-90),('Shelf',29.8,35.6,90)])

# ---- 外側の街区の家。形は、上の家と同じ4種類と、学校、倉庫、市場。位置は家の南西の角からの距離で書く ----
KIT = {'A': dict(size=(10,8), door=4.15, trim='HouseTrim', inner=((5.4,4.8,5.6,7.8),), north=(2,7.9), east=(2.6,), pics=(('N',4.4),('E',5.6))),
       'C': dict(size=(11,8.5), door=6.45, trim='HouseTrimC', inner=((3.5,4.6,3.7,8.3),(7.1,4.6,7.3,8.3)), north=(1.7,9.1), east=(2.6,), pics=(('N',5.4),('E',5.6))),
       'F': dict(size=(10,8), door=3.35, trim='HouseTrimF', west=True, inner=((4.6,4.4,4.8,7.8),), north=(2.3,7.4), east=(2.4,), pics=(('E',5.4),)),
       'S': dict(size=(14,9), door=7, trim='StoreTrim', wide=3., north=(3,11), east=(3.9,), pics=(('N',7),('E',6.9))),
       'School': dict(size=(24,11), door=12, trim='SchoolTrim', wide=3., inner=((8,3.6,8.2,10.8),(15.8,3.6,16,10.8)), north=(2.2,6,18,21.8), east=(2.6,8), pics=(('N',4.1),('N',12),('N',19.9))),
       'Warehouse': dict(size=(18,11), door=9, trim='WarehouseTrim', wide=4., north=(4,14), east=(5.5,)),
       'Market': dict(size=(14,11), door=5.5, trim='MarketTrim', west=True, wide=3., north=(12,), east=(3,8), pics=(('N',7.2),))}
ROOMS = {'A1': (('Bed',1.05,6.55,0),('Nightstand',2.15,7.5,0),('Shelf',3.95,7.55,0),('Table',7.6,3,0),('Counter',7.6,7.45,0),('Fridge',9.3,7.4,0),('Sofa',9.2,1.6,90),('Chair',7.15,2.25,8),('Chair',8.1,3.8,172),('Chair',6.35,2.95,75),('RugBedroom',2.9,4.6,0),('RugDining',7.5,3,0)),
         'A2': (('Counter',2.4,7.45,0),('Fridge',4.1,7.4,0),('Table',2.2,3.4,90),('Chair',1.2,3.2,95),('Chair',3.3,3.8,-80),('Bed',8.85,6.55,0),('Nightstand',7.7,7.5,0),('Shelf',6.4,7.55,0),('Sofa',9.2,2.2,90),('RugDining',7.2,2.4,90)),
         'A3': (('Table',2.6,5.1,0),('Chair',1.9,4.2,10),('Chair',3.3,6,185),('Counter',2.2,7.45,0),('Fridge',3.95,7.4,0),('Bed',8.9,6.55,0),('Nightstand',7.8,7.5,0),('Sofa',9.2,2.1,90),('Shelf',6.55,7.55,0),('RugDining',7.6,2.7,0)),
         'C1': (('Bed',1.05,7.05,0),('Nightstand',2.15,8,0),('RugBedroom',1.9,3.4,0),('Shelf',5.4,8.05,0),('Table',9.1,2.3,0),('Chair',8.5,3.2,170),('Chair',9.6,1.4,5),('Counter',8.9,7.95,0),('Sofa',.6,2.2,-90),('RugDining',8.9,2.4,0)),
         'C2': (('Counter',1.6,7.95,0),('Fridge',8.9,7.9,0),('Table',2.1,2.6,90),('Chair',1.1,2.3,85),('Chair',3.2,3,-95),('Bed',10,6.9,0),('Shelf',5.4,8.05,0),('Sofa',10.2,2,90),('RugBedroom',7.9,2.2,90)),
         'F1': (('Bed',8.85,6.55,0),('Nightstand',7.75,7.5,0),('Shelf',5.8,7.55,0),('Counter',2.3,7.45,0),('Table',3,1.6,0),('Chair',2.4,2.6,175),('Chair',3.7,.7,-10),('Sofa',9.2,2.4,90),('RugDining',7.4,2.4,90)),
         'F2': (('Counter',7.6,7.45,0),('Fridge',9.3,7.4,0),('Table',7.4,2.6,90),('Chair',6.4,2.4,95),('Chair',8.5,2.9,-85),('Bed',1.05,6.55,0),('Nightstand',2.15,7.5,0),('Shelf',3.6,7.55,0),('RugDining',7.4,2.6,90)),
         'Pharmacy': tuple(('Shelf',x,z,0) for x in (2.6,5.6) for z in (3.8,6.3))+tuple(('Shelf',x,8.55,0) for x in (1.4,3.1,4.8,9.2))+(('Counter',11.2,3.7,90),('Fridge',13.3,8.5,0),('Shelf',8.8,6.1,90),('Chair',12.2,3.1,-90)),
         'Diner': tuple(('Table',x,z,90) for x in (2.2,5) for z in (2.6,5.8))+tuple(('Chair',x+q,z+.1*q,-95*q) for x in (2.2,5) for z in (2.6,5.8) for q in (-1.05,1.05))+(('Counter',9.9,5.6,0),('Counter',12.45,5.6,0),('Counter',9.4,8.45,0),('Fridge',11.4,8.4,0),('Fridge',12.2,8.4,0),('Shelf',13.45,3.2,90)),
         'Clinic': tuple(('Bed',x,7.55,0) for x in (1.1,4.2,9.8,12.9))+tuple(('Nightstand',x,8.5,0) for x in (2.2,5.3,8.7,11.8))+(('Counter',10.4,3.6,0),('Chair',10.2,4.5,170),('Shelf',.5,3.4,-90),('Sofa',3.6,.75,180)),
         'Chapel': (('Table',7,7.6,0),('RugDining',7,5.6,90)),
         'Station': (('Shelf',1.6,3.6,90),('Shelf',3.2,5.6,90),('Shelf',1.2,7.55,0),('Shelf',2.9,7.55,0),('Counter',7.6,3.4,90),('Fridge',9.3,7.4,0),('Fridge',8.5,7.4,0),('Fridge',7.7,7.4,0),('Chair',8.6,3.2,-85),('Shelf',9.45,1.6,90)),
         'School': tuple(('Table',a+x,z,0) for a in (0,15.8) for x in (2.3,5.7) for z in (6.2,8.6))+tuple(('Chair',a+x+q,z-.85,q*9) for a in (0,15.8) for x in (2.3,5.7) for z in (6.2,8.6) for q in (-.45,.45))+(('Shelf',9.2,10.55,0),('Shelf',14.8,10.55,0),('Counter',12,7.4,0),('Chair',12.3,8.3,175),('Shelf',.45,1.8,-90),('Sofa',21.6,.75,180)),
         'Warehouse': tuple(('Shelf',x,z,0) for x in (1.6,3.3,14.7,16.4) for z in (4.2,7.2))+tuple(('Shelf',x,10.55,0) for x in (6.4,8.1,9.8,11.5)),
         'Market': tuple(('Shelf',x,z,0) for x in (4.6,6.3,8.9,10.6) for z in (3,8))+tuple(('Shelf',x,10.55,0) for x in (1.4,3.1,4.8))+tuple(('Fridge',x,10.4,0) for x in (8.6,9.4,10.2))+(('Counter',2.2,2.6,90),('Chair',1.2,2.4,95))}
LIVES = []       # 外側の家: (名前, 南西の角, 北東の角, 入口, 西に開くか, 入口の幅)
def home(n, kit, room, x0, z0, *looks):
    k = KIT[kit]; west, wide = k.get('west', False), k.get('wide', 1.7); w_, d_ = k['size']; on = lambda s_, v: v+(x0 if s_ == 'N' else z0); door = k['door']+(z0 if west else x0)
    house(n, x0, z0, x0+w_, z0+d_, door, k['trim'], west, wide, tuple((a+x0,b+z0,c+x0,d+z0) for a, b, c, d in k.get('inner', ())), tuple(v+x0 for v in k['north']), tuple(v+z0 for v in k['east']), tuple((s_, on(s_, v)) for s_, v in k.get('pics', ())), looks); furnish((q, x0+x, z0+z, ry) for q, x, z, ry in ROOMS[room]); LIVES.append((n, x0, z0, x0+w_, z0+d_, door, west, wide))
home('Hill House','C','C1', -30,47, 'Siding','Wallpaper3','WoodFloor'); home('Corner House','A','A2', -50,43, 'Siding5','Wallpaper','WoodFloor'); home('School','School','School', 8,46, 'Siding4','Wallpaper2','StoreFloor')
home('Pharmacy','S','Pharmacy', 62,33, 'Siding2','Wallpaper2','StoreFloor'); home('Quiet House','A','A3', 64,47, 'Siding3','Wallpaper3','WoodFloor'); home('Pine House','F','F1', 62,6, 'Siding5','Wallpaper2','WoodFloor'); home('Lake House','F','F2', 63,-14, 'Siding2','Wallpaper','WoodFloor'); home('Market','Market','Market', 63,-48, 'Siding4','Wallpaper2','StoreFloor')
home('Clinic','S','Clinic', 14,69.7, 'Siding2','Wallpaper2','StoreFloor'); home('Garden House','A','A1', 34,70.5, 'Siding','Wallpaper3','WoodFloor'); home('Chapel','S','Chapel', -40,69.7, 'Siding3','Wallpaper','WoodFloor')
home('Cabin','A','A3', -77,46, 'Siding6','Wallpaper','WoodFloor'); home('Farm House','C','C2', -77,2, 'Siding4','Wallpaper3','WoodFloor'); home('Old House','A','A1', -76,-46, 'Siding3','Wallpaper2','WoodFloor'); home('Fishing Cabin','F','F1', -51,4, 'Siding6','Wallpaper3','WoodFloor')
home('Warehouse','Warehouse','Warehouse', -38,-55, 'Siding6','Wallpaper2','StoreFloor'); home('Brick House','C','C1', -53,-44, 'Siding4','Wallpaper','WoodFloor'); home('Diner','S','Diner', 6,-56, 'Siding5','Wallpaper3','StoreFloor'); home('Gas Station','A','Station', 31,-50, 'Siding2','Wallpaper2','StoreFloor')
home('Shed','F','F2', 4,-79.2, 'Siding6','Wallpaper','WoodFloor'); home('Edge House','F','F1', -46,-79, 'Siding','Wallpaper2','WoodFloor')

# ---- 物や壁にぶつからずに立てるか ----
SOLID = [0, None]
def blocked(x, z, room=.8):
    if SOLID[0] != len(OBJ):             # 物が増えたら、一覧を作り直す
        W = [(o['pos'][0], o['pos'][2], math.cos(math.radians(o['ry'])), math.sin(math.radians(o['ry'])), c[0], c[2], *((s[0]/2, s[2]/2) if k == 'box' else (s[0], s[0]))) for o in OBJ if o['name'] != 'Grass' for k, s, c in o['col']]; SOLID[:] = len(OBJ), np.array(W).T
    px, pz, co, si, cx, cz, hx, hz = SOLID[1]; dx, dz = x-px, z-pz; return bool(((np.abs(dx*co-dz*si-cx) < hx+room) & (np.abs(dx*si+dz*co-cz) < hz+room)).any())

# ---- 道と庭の小物 ----
mesh('CrateA', m.crate(1.,0)); mesh('CrateB', m.crate(1.,1)); mesh('Barrel', m.barrel()); mesh('BarrelRust', m.barrel('rust')); mesh('TrashBag', 'TrashBag', 'Soft'); mesh('Car', 'Car', 'Soft'); mesh('CarWreck', 'CarWreck', 'Soft')
for n, f_ in (('Lamp',m.lamp),('Cone',m.cone),('Fence',m.fence),('Barricade',m.barricade),('Mailbox',m.mailbox),('TrashCan',m.trash),('StopSign',m.sign),('Tent',m.tent),('TentB',lambda: m.tent('blanket')),('Campfire',m.campfire),('Bench',m.bench),('Picnic',m.picnic),('Swing',m.swing),('Slide',m.slide),('Bus',m.bus),('ContainerR',lambda: m.container('car')),('ContainerB',lambda: m.container('car2')),('Grave',m.grave),('GraveCross',lambda: m.grave(True)),('Pump',m.pump)): mesh(n, f_())
CARC = [boxc(1.9,.7,4.4,cy=.6), ('box',(1.6,.6,2.2),(0,1.2,-.3))]; cube = lambda c: [('box',(c,c,c),(0,0,0))]; NUM = {}
KINDS = {'Crate': ('CrateA', cube(1.)), 'Crate B': ('CrateB', cube(1.)), 'Small Crate': ('CrateB', cube(1.)), 'Barrel': ('Barrel', [capc(.35,1.)]), 'Rusty Barrel': ('BarrelRust', [capc(.35,1.)]), 'Trash Bag': ('TrashBag', None), 'Car': ('Car', CARC), 'Wrecked Car': ('CarWreck', CARC), 'Street Lamp': ('Lamp', [capc(.12,4.)]), 'Cone': ('Cone', None), 'Mailbox': ('Mailbox', [boxc(.2,1.3,.4)]), 'Trash Can': ('TrashCan', [capc(.3,.95)]), 'Stop Sign': ('StopSign', [capc(.06,2.2)]), 'Barricade': ('Barricade', [boxc(1.9,1.05,.3)]),
         'Tent': ('Tent', [boxc(2.2,1.4,2.9)]), 'Red Tent': ('TentB', [boxc(2.2,1.4,2.9)]), 'Campfire': ('Campfire', [boxc(1.1,.6,1.1)]), 'Bench': ('Bench', [boxc(1.7,.9,.55,cz=.06)]), 'Picnic Table': ('Picnic', [boxc(1.8,.8,1.75)]), 'Swing': ('Swing', [boxc(.2,1.6,1.,cx=-1.65), boxc(.2,1.6,1.,cx=1.65)]), 'Slide': ('Slide', [boxc(.6,1.6,3.2,cz=-.2)]), 'School Bus': ('Bus', [boxc(2.4,2.8,9.)]), 'Red Container': ('ContainerR', [boxc(2.44,2.5,6)]), 'Blue Container': ('ContainerB', [boxc(2.44,2.5,6)]),
         'Grave': ('Grave', [boxc(.75,.95,.3)]), 'Grave Cross': ('GraveCross', [boxc(.75,.95,.3)]), 'Gas Pump': ('Pump', [boxc(.85,1.5,.6)])}
def set_(k, *spots):
    me, c = KINDS[k]
    for x, z, ry, *y in spots: NUM[k] = NUM.get(k, 0)+1; put(f'{k} {NUM[k]}', me, (x, y[0] if y else .01 if k == 'Cone' else 0, z), ry, 'Props', c, scale=.8 if k == 'Small Crate' else 1.)
set_('Trash Bag', (1.62,2.62,30),(1.05,2.95,200),(20.4,29.4,60),(19.9,30.1,150),(20.5,30.4,280),(-32.2,6.2,10),(15.4,30.6,80),(3.3,-33.2,20),(3.4,-32.4,140),(-19.2,-4.6,30),(36.6,8.4,200))
set_('Crate', (3.2,-2.5,12,.5),(16.6,-12.4,30,.5),(-19.2,-9.6,20,.5),(-20.3,-9.2,-10,.5),(-17,-31.6,5,.5),(-16.4,-34.9,14,.5),(37.2,36.6,8,.5),(-37.4,8,25,.5),(17.4,-31,12,.5),(-36,31.6,40,.5)); set_('Crate B', (4.4,-2.9,-8,.5),(16.4,-13.6,-6,.5),(-18.1,-31.4,-14,.5),(-15.2,-34.6,-20,.5),(37.3,35.4,-12,.5),(23.4,6.8,30,.5),(-37.2,-15.6,10,.5)); set_('Small Crate', (3.8,-2.7,30,1.4),(16.5,-13,44,1.4),(-19.7,-9.4,60,1.4),(-17.5,-31.5,30,1.4),(37.2,36,20,1.4),(-36.8,-14.5,50,.4))
set_('Barrel', (-2.25,3.4,0),(-2.2,4.4,220),(18.6,8.4,0),(-13.8,-37.4,40),(-14.6,-38,90),(38.6,-30.8,20),(-33,-1,0),(1,29.8,0)); set_('Rusty Barrel', (-1.55,3.9,120),(19.2,9.1,0),(-13.7,-38.3,200),(-32.4,-.3,20),(.2,30.2,60),(38.4,-31.8,100),(-38.3,-29.4,0))
set_('Car', (-6,-3.5,18),(10,-24,84),(26.4,-36.6,3),(-33,24.3,-88),(-27.5,-26.6,96)); set_('Wrecked Car', (-8.6,8.8,188),(31.9,-36.2,186),(24.5,21.8,70),(-5.6,34.5,10),(29,-26.2,-70)); set_('School Bus', (-17.5,-24.2,-78))
set_('Red Container', (-36.4,-34.8,0),(-25.2,-32.2,90),(-20.4,-37.3,90)); set_('Blue Container', (-32.6,-33.9,0),(-27.6,-37.4,-90))
set_('Tent', (-30.5,-15.2,-28),(-22.4,-14.8,30)); set_('Red Tent', (-26.5,-17,2)); set_('Campfire', (-26.3,-11.4,0)); set_('Picnic Table', (-32.6,-8.4,20),(23.4,-15.4,-12),(35,-11.8,40)); set_('Bench', (-23.4,-9.8,60),(-29,-9.6,-65),(27,-2.4,0),(31.4,-2.6,4),(37.6,-6,90),(-1.6,-12,-90),(37.6,28.9,180)); set_('Swing', (26.4,-7.6,18)); set_('Slide', (32.4,-7.4,-25))
set_('Street Lamp', (-3,7.2,0),(-3,-9.5,0),(-11,-1.5,180),(-11,14.8,180),(-11,-17,180),(-3,33.5,0),(-11,-34.5,180),(9.4,-21,-90),(26.5,-21,-90),(-24.5,-29,90),(-34.5,-21,-90),(16.8,19,90),(33,19,90),(-26.5,19,90),(-36,27,-90),(19.4,27,-90))
set_('Cone', (-7.6,-6.4,10),(-5,-6.6,50),(-8,-1,80),(7,-26.3,0),(12.8,-26.4,30),(27.6,22.8,0),(-11.6,-24.4,40),(-12.2,-26,10),(22.6,-30.8,0),(36.8,-30.6,20)); put('Fallen Cone', 'Cone', (-4.9,.13,-1.0), 40); OBJ[-1]['rx'] = 76
set_('Mailbox', (-2.1,.7,-90),(-12,2.6,90),(7.8,28,180),(-24.6,28,180),(-2.1,-34.4,-90),(38.6,3,0)); set_('Trash Can', (1.5,3.35,0),(-12,-6.6,0),(20.4,28.2,0),(29.2,-2.4,0),(-30.7,-11,0),(36.8,15,0)); set_('Stop Sign', (-3.2,17.9,0),(-10.8,-19.9,180),(-10.8,28.2,180)); set_('Barricade', (14.6,-24.6,75),(-21.4,21.6,80),(-21.2,24.2,100),(-6,-16.4,4),(-8.3,-16.2,-6))
# 外側の街区
set_('Car', (52,-12,8),(53.6,36,182),(60.8,-57,2),(69.2,-56.8,183),(-60.4,14,-4),(-57.8,-33,176),(20,-64,88),(-24,-66.2,-94),(-36,61.8,84),(27.6,64.2,97),(43.8,-57.6,30),(43.6,3,12),(-66.4,-15,60)); set_('Wrecked Car', (54.6,-34,200),(66.4,-57.4,176),(-58.4,52,12),(-61,-58,150),(38,-66,-80),(-44,24.2,95),(68,61.6,78),(-70,63.8,-100),(-14.6,-65,64),(74,-25.4,100),(27.6,-56.4,64),(58.6,75,130),(-66.8,-73,40)); set_('School Bus', (38.6,50.4,4))
set_('Red Container', (-49.4,-52.6,0),(-14.8,-46.6,4),(30.4,-74.6,90),(72.6,-75.4,0),(-42.6,-34,90)); set_('Blue Container', (-52.8,-53,2),(-14.6,-54,-3),(37.6,-74.2,84),(76,-74.8,3),(43.6,-36,0))
set_('Crate', (-36.4,-46,12,.5),(-35.2,-45.4,-8,.5),(-22.6,-45.6,20,.5),(-26.4,-49.6,5,.5),(-32,-49.4,-14,.5),(-41.4,-58.8,30,.5),(60,-52.6,10,.5),(74.4,2.6,24,.5),(-64.8,7,-12,.5),(-41.6,-13,33,.5),(33,41.6,14,.5),(3.4,50,-20,.5),(16,-71.8,8,.5),(-19.2,75.6,40,.5),(74.8,-30.8,18,.5),(44,33.8,-6,.5)); set_('Crate B', (-21.4,-46.4,-10,.5),(-25.3,-49.9,-22,.5),(-33.1,-50.2,40,.5),(-36.9,-49.9,28,.5),(-40.4,-57.8,-4,.5),(74.8,3.8,-14,.5),(-64.6,8.4,35,.5),(33.2,42.8,-30,.5),(17.2,-72.4,-18,.5),(75.4,-32,50,.5),(-52.4,-15.4,10,.5)); set_('Small Crate', (-35.8,-45.7,35,1.4),(-25.8,-49.8,12,1.4),(-32.5,-49.8,60,1.4),(74.6,3.2,50,1.4),(33.1,42.2,20,1.4),(16.6,-72.1,44,1.4))
set_('Barrel', (-39.2,-46,0),(-39.4,-47,60),(-19.4,-53.6,10),(45.4,-52,0),(26.6,-52.4,90),(60.4,-1.4,0),(-65.4,16,40),(-52,-31.4,0),(15.2,-78,10),(66.6,71.4,0)); set_('Rusty Barrel', (-38.6,-48,120),(-18.8,-52.8,0),(45.8,-53,30),(60.9,-2.3,0),(-65,17,0),(-52.6,-32.3,0),(15.8,-76.8,90),(-78,-58,0),(78,24,0))
set_('Trash Bag', (5.4,-47.4,30),(5,-49,200),(41.6,-43,60),(61.4,-38,20),(61.2,-36.9,170),(13.2,70.6,40),(-41.2,71,0),(33.2,56.4,50),(61.2,34.4,30),(-53.6,-34.6,100),(44.6,71.6,10),(-18.8,-44,75))
set_('Grave', *((-22.6+c*2.6+.2*math.sin(c*7+r*3),71.2+r*2.5,180+6*math.sin(c*5+r*11)) for r in range(3) for c in range(4) if (r+c) % 3)); set_('Grave Cross', *((-22.6+c*2.6+.2*math.sin(c*7+r*3),71.2+r*2.5,180+6*math.sin(c*5+r*11)) for r in range(3) for c in range(4) if not (r+c) % 3))
set_('Bench', *((-40+x,69.7+z,180) for x in (2.6,4.6,9.4,11.4) for z in (3.1,4.6)), (1,71,0),(6,71.2,0),(43.4,-8,90),(43.6,11,90),(60.4,17,0),(-41.6,33,90),(-51.6,33.6,-90),(26,41.6,0),(-66,30,60)); set_('Gas Pump', (31,-56,0),(31,-53.4,0),(38,-56,0),(38,-53.4,0))
set_('Tent', (-76,33,20),(-70.4,30.6,-24),(-47.6,-4,16),(62.6,77,-20),(-13.8,54.6,30)); set_('Red Tent', (-77,38,70),(-51.6,-1.4,-40),(68.6,76.6,14)); set_('Campfire', (-72.4,35.4,0),(-47.8,.2,0),(65.4,73.2,0)); set_('Picnic Table', (-67.8,36,30),(-43,31.6,14),(43.8,-3.4,60),(4,76,-8),(76,-3,20),(-43.4,-9.6,75)); set_('Swing', (44,44.6,80)); set_('Slide', (43.6,51,20))
set_('Mailbox', (-12.4,46.4,90),(-44.2,28.4,180),(58.4,46.6,-90),(58.4,11,-90),(58.4,-9.2,-90),(40,68.4,180),(-64.4,45.4,90),(-64.4,.4,90),(-70.2,-59.6,180),(-55.4,9,90),(-44.8,-59.6,180),(-1.6,-74.4,-90),(-55.4,-74.2,90)); set_('Trash Can', (16.6,-57,0),(24,69.2,0),(-30,69,0),(72.2,31.8,0),(61.8,-45.6,0),(22.8,45,0),(-54.8,17.4,0),(41,-51.6,0))
set_('Stop Sign', (-3.2,58.2,0),(-10.8,67.8,180),(-3.2,-69.8,0),(-10.8,-60.2,180),(56.8,18,0),(49.2,28.2,180),(56.8,-30,0),(49.2,-20.2,180),(-55.2,18,0),(-62.8,-20.2,180),(56.8,58,0),(-62.8,67.8,180)); set_('Cone', (52,-48,0),(54,-47.4,40),(-59,33,10),(-57.6,34,60),(26,-59.4,10),(60,-63.6,30),(-48,64.6,0),(8,63.2,70),(-60,-3,20),(53,18.6,45)); set_('Barricade', (51.6,-51,4),(53.8,-50.6,-8),(-60.6,30,6),(-58.2,29.6,-5),(6,62,84),(6.2,64.4,97),(-46,-66.4,88),(-45.8,-64,95))
for (x0, x1), q in ((w_, i) for i, w_ in enumerate(WAYS)):      # 街灯は、道の両側に交互に立てる
    for k, z in enumerate((-74,-56,-40,-12,6,34,50,74)):
        if q != 1 or abs(z) > CORE: x = x1+1 if (k+q) % 2 else x0-1; set_('Street Lamp', (x, z+(3 if x == x1+1 and z in (6,-12,-40) else 0), 0 if x > x0 else 180))
for (z0, z1), q in ((c, i) for i, c in enumerate(CROSS)):
    for k, x in enumerate((-72,-48,-32,-18,4,28,42,66)):
        if q in (0, 3) or abs(x) > CORE: z = z1+1 if (k+q) % 2 else z0-1; set_('Street Lamp', (x+1.6, z, -90 if z > z0 else 90))
for k in range(int(HALF)):             # 町を囲む柵。道が出ていく所は、車止めでふさぐ
    c = 1+k*2-HALF; e = HALF-.1
    for side_, x, z, ry in (('North',c,e,0),('South',c,-e,180),('East',e,-c,90),('West',-e,c,-90)):
        if any(a-1 < v < b+1 for v, gs in (((x, WAYS),) if side_ in ('North','South') else ((z, CROSS),)) for a, b in gs): continue
        put(f'Fence {side_} {k+1}', 'Fence', (x,0,z), ry, 'Fences')
for s, turn, at, sg in tuple((f'{n} {i+1}',t,c,q) for t, cs, ns in ((0,WAYS,(('North',1),('South',-1))),(1,CROSS,(('East',1),('West',-1)))) for i, c in enumerate(cs) for n, q in ns):
    for k in range(3): u = sg*(HALF-.2-.25*(k == 1)); v = at[0]+.5+2.1*k+.1*k; put(f'Barricade {s} {k+1}', 'Barricade', (u,0,v) if turn else (v,0,u), (90 if turn else 0)+(180 if sg < 0 else 0)+(k-1)*6, 'Fences')
for n, p, s in (('North',(0,.5,HALF-.1),(HALF*2,1,.2)),('South',(0,.5,.1-HALF),(HALF*2,1,.2)),('East',(HALF-.1,.5,0),(.2,1,HALF*2)),('West',(.1-HALF,.5,0),(.2,1,HALF*2))): put('Fence Wall '+n, None, p, group='Fences', col=[('box', s, (0,0,0))])

# ---- 草木 ----
for i in range(2): mesh(f'Rock{i+1}', f'Rock{i+1}', 'Soft')
TREES = []       # (種類, x, z, 向き, 大きさ)
for k, (x, z, me) in enumerate(((-14,8,'Tree1'),(-13,-9,'Tree2'),(14,-8,'Tree3'),(6,-12,'Tree1'),(16,15,'Tree2'), (22,-11,'Tree1'),(37,-16.5,'Tree2'),(29.4,-18,'Tree3'),(20.6,-1.6,'Tree2'),(38,-1,'Tree1'),(37.6,12,'Pine1'),(21.6,15.6,'Tree3'), (-37,-3,'Tree2'),(-36.4,-18,'Pine2'),(-18.2,-15.6,'Tree3'),(-37,16.4,'Tree1'),(-16.4,14.6,'Pine1'),(-38.4,2.2,'Tree3'), (-.6,37.4,'Tree1'),(18,36.6,'Tree2'),(-14.8,37,'Pine2'),(-34.4,36.8,'Tree3'),(37.4,31.4,'Tree1'), (.4,-31.6,'Tree3'),(16.2,-37.8,'Pine1'))): TREES.append((f'Tree {k+1}', me, x, z, k*77, 1.)); put(f'Tree {k+1}', None, (x,0,z), k*77, 'Plants', [capc(.3,2.4)])
SPOTS = np.random.default_rng(52); HOUSES = [(x0-.4, z0-2.6, x1+.4, z1+.4) for _, x0, z0, x1, z1, *_ in LIVES]
def meadow(room, hidden):                # 外側の街区で、道や家や物に重ならない所。hiddenは、これより北東 (画面の奥) の家を隠さない長さ
    while True:
        x, z = SPOTS.uniform(1.2-HALF, HALF-1.2, 2)
        if max(abs(x), abs(z)) > CORE+1 and not blocked(x, z, room) and not any(a-room < x < c+room and b-room < z < d+room for a, b, c, d in PAVED) and not any(a < x+t < c and b < z+t < d for a, b, c, d in HOUSES for t in np.arange(0, hidden, .7)) and not any(math.hypot(x-t_[2], z-t_[3]) < room*2+(1.4 if 'Tree' in t_[0] else .3) for t_ in TREES): return round(float(x), 2), round(float(z), 2)
for k in range(26, 126): x, z = meadow(1., 4.6); i = int(SPOTS.integers(6)); TREES.append((f'Tree {k}', ('Tree1','Tree2','Tree3','Pine1','Pine2','Tree1')[i], x, z, k*77 % 360, round(float(SPOTS.uniform(.9,1.15)),2))); put(f'Tree {k}', None, (x,0,z), k*77 % 360, 'Plants', [capc(.3,2.4)])
k = 0; pts = []
while k < 180:
    x, z = G.uniform(-HALF-17, HALF+17, 2); e = max(abs(x), abs(z))
    if e < HALF+(4.5 if min(x, z) < -HALF else 1.8) or any(a-2.8 < x < b+2.5 for a, b in WAYS) or any(a-2.5 < z < b+2.8 for a, b in CROSS) or any(math.hypot(x-a, z-b) < 2.7 for a, b in pts): continue       # 手前(南と西)の木は、町の中を隠さないように離す
    pts.append((x, z)); q = G.uniform(); TREES.append((f'Outer Tree {k+1}', ('Tree1','Tree2','Tree3','Pine1','Pine2')[int(q*5)], x, z, G.uniform(0,360), round(G.uniform(.9,1.3),2))); k += 1
for k, (x, z, s, i) in enumerate(((1.45,5.4,1.1,1),(1.35,6.9,.95,2),(1.4,9.4,1.2,1),(8.2,2.35,.9,2),(10.2,2.3,1.1,1),(11.6,2.4,.85,2),(-18.6,17.4,1.5,1),(18.4,-18,1.6,2),(18.7,3,1.2,1),(-18.8,-6,1.3,2),(4.5,17.6,1.3,1),(12,-18.8,1.4,1),(-13.4,17,1.2,2),(17.6,-3,1.,2),
    (25.4,7.4,1.1,1),(25.3,9.2,1.,2),(25.4,12.6,1.2,1),(27.4,5.3,.9,2),(33,5.3,1.1,1),(34.8,5.2,.9,2),(38.6,17,1.4,1),(39,-19,1.5,2),(24,-19.2,1.3,1),(39,-10,1.2,2),(20.4,-19,1.2,1),(-32.2,8.6,1.1,1),(-32.1,11,1.2,2),(-29,4.3,.9,1),(-22.4,2.4,.9,2),(-39,-8,1.4,1),(-38.8,-12,1.2,2),(-39,12,1.3,1),(-16,-18.8,1.3,2),(-30,-19.2,1.2,1),(-14,.9,1.,2),
    (4.3,31,1.,1),(4.3,33.6,1.2,2),(12.6,28.6,.9,1),(6.2,28.6,.9,2),(16,39,1.3,1),(38.8,38.8,1.5,2),(2,38.6,1.3,1),(-30.2,30.6,1.1,1),(-30.3,34,1.2,2),(-26.6,28.3,.9,1),(-20.4,28.3,1.,2),(-13,30,1.2,1),(-38.8,39,1.4,2),(-38.6,29,1.2,1),(3.3,-38,1.1,1),(1,-39,1.3,2),(10,-30.2,1.,1),(12.4,-30.3,1.1,2),(15.2,-30.6,1.2,1),(39,-38.8,1.4,2),(-39,-30.2,1.2,1),(-12.4,-31.4,.9,2))): TREES.append((f'Bush {k+1}', f'Bush{i}', x, z, k*50, s))
for k in range(59, 199): TREES.append((f'Bush {k}', f'Bush{1+k % 2}', *meadow(.5, 0), k*50 % 360, round(float(SPOTS.uniform(.9,1.5)),2)))
for k, (x, z, s, i) in enumerate(((12.5,-14.5,1.4,1),(-16.6,5.2,1.2,2),(1.2,16.4,1.3,1),(-12.8,-16.2,1.,2),(8.4,-5.8,.8,1),(15.2,9.6,1.1,2), (24.6,-3.6,1.2,1),(35.4,-18.4,1.5,2),(23,10.2,1.,1),(-35,-10.4,1.4,1),(-23.4,-4,1.,2),(-17.4,1.4,1.2,1),(-38,5.6,1.3,2),(1.8,34.6,1.2,2),(17.2,31.4,1.1,1),(-33.4,31.4,1.3,2),(-14.4,33.2,1.1,1),(16.4,-33.4,1.,1),(1.4,-33.6,.9,2),(38.6,34,1.3,1))): put(f'Rock {k+1}', f'Rock{i}', (x,-.02,z), k*70, 'Plants', scale=s)
for k in range(21, 66): x, z = meadow(.5, 0); put(f'Rock {k}', f'Rock{1+k % 2}', (x,-.02,z), k*70 % 360, 'Plants', scale=round(float(SPOTS.uniform(.8,1.5)),2))
def clear(x, z): return not any(a-.3 < x < c+.3 and b-.3 < z < d+.3 for a, b, c, d in PAVED)

# ---- 立てこもる家と、外を歩く人の行き先 ----
def inside(x0, z0, x1, z1, door, gap):  # 入口から歩いて行ける所: (x, z) → 入口からの道のり。gapは、通るのに要る幅の半分
    step = .25; start = min(((x, z) for x in np.arange(x0+.6, x1-.5, step) for z in np.arange(z0+.6, z1-.5, step) if not blocked(x, z, gap)), key=lambda p: math.dist(p, door)); far = {start: 0.}; todo = [start]
    for p in todo:                       # 近い順に広げる
        for dx, dz in ((step,0),(-step,0),(0,step),(0,-step)):
            q = (p[0]+dx, p[1]+dz)
            if q not in far and x0+.5 < q[0] < x1-.5 and z0+.5 < q[1] < z1-.5 and not blocked(*q, gap): far[q] = far[p]+step; todo.append(q)
    return far
def shelter(n, x0, z0, x1, z1, door, west=False, wide=1.7, gap=.4):
    """人が立つ場所を、入口の両脇に2つと、家の中に散らして5つ選ぶ。"""
    at = (x0, door) if west else (door, z0); far = inside(x0, z0, x1, z1, at, gap); spots = []
    for side_ in (-1, 1):
        aim = (x0+1.1, door+side_*(wide/2+.65)) if west else (door+side_*(wide/2+.65), z0+1.1); spots.append(min((p for p in far if not blocked(*p, .6)), key=lambda p: math.dist(p, aim)))
    while len(spots) < 7: spots.append(max((p for p in far if not blocked(*p, .65)), key=lambda p: min(math.dist(p, q) for q in spots)+.25*min(far[p], 6)))
    return dict(name=n, box=(x0, z0, x1, z1), door=at, porch=(x0-2.2, door) if west else (door, z0-2.2), posts=[(round(float(x), 2), round(float(z), 2)) for x, z in spots])
SHELTERS = [shelter('House',2,3,12,11,6.15), shelter('East House',26,6,36,14,30.15), shelter('West House',-31.5,5,-20.5,13.5,-25.05), shelter('North House',5,29.5,15,37.5,9.15), shelter('Northwest House',-29.5,29,-18.5,37.5,-23.15), shelter('South House',4,-39,14,-31,-35.65,west=True), shelter('Store',21,29.5,35,38.5,28,wide=3.)]+[shelter(*h, gap=.55 if h[0] == 'Gas Station' else .4) for h in LIVES] # ガソリンスタンドの棚のうしろは、体が通れない
WALKS = [(-3.2,-6),(-3.2,2.5),(-3.2,11),(-10.8,-9),(-10.8,1),(-10.8,11.5),(-3.2,30),(-10.8,33),(-3.2,-33),(-10.8,-36), (3,-21.2),(14,-21.2),(24,-21.2),(35,-21.2),(4,-28.8),(26,-28.8),(36,-28.6),(-20,-20.8),(-31,-21.2),(-14,-28.8),(-34,-28.8), (4,19.2),(12,26.8),(24,19.2),(33,26.8),(-15,26.8),(-20,19.2),(-32,19.2),(-33,26.8),      # 歩道
         (0,-1),(9,-1),(14,6),(12.5,-15),(8,14), (24,-9.5),(30,-12.5),(34.5,-3.5),(29,2.5),(22,3), (-25,-7),(-34.5,-12.5),(-20,-1),(-29,-4),(-17,10), (24,-33),(29,-33),(16,-34), (-22.5,-34.8),(-29.8,-35), (1.5,-35.6),(17.5,30),(37.4,30),(-34,33.5),(-15,31)]      # 庭、公園、キャンプ、駐車場、置き場
WALKS += [tuple(round(float(v), 1) for v in h['porch']) for h in SHELTERS[7:] if not blocked(*h['porch'], .5)]; G = np.random.default_rng(23)
for x, z in G.uniform(2.5-HALF, HALF-2.5, (6000,2)).round(1):      # 外側の街区は、家の外にまんべんなく散らす
    if max(abs(x), abs(z)) > CORE and not blocked(x, z) and not any(a-.8 < x < c+.8 and b-.8 < z < d+.8 for _, a, b, c, d, *_ in LIVES) and min(math.hypot(x-p[0], z-p[1]) for p in WALKS) > 10: WALKS.append((float(x), float(z)))
assert not [p for p in WALKS if blocked(*p, .5)], [p for p in WALKS if blocked(*p, .5)]
assert not [h['name'] for h in SHELTERS if blocked(*h['porch'], .5)], [h['name'] for h in SHELTERS if blocked(*h['porch'], .5)]

# ---- 登場人物の最初の場所: (種類, x, z, 向き)。プレイヤーは原点から始まる。家の中から始めた人間は、その家に立てこもる ----
HUMANS = [('Human',-12,13,150),('Human',-4.5,14,200),('Human',10,-9,20),('Human',2,-15,90),('StrongHuman',15,3,300),('StrongHuman',-9,-14,45),('StrongHuman',-27,-8.6,60),('Gunner',-24.4,-34.8,90),      # 外を歩く。始まる場所の近くには、弱い人間を多くする
          ('Gunner',8.1,7.6,203),('Human',5.35,9.6,173),('StrongHuman',30.35,10.85,182),('Gunner',-25.4,10.35,176),('Human',-29.15,12.1,150),('StrongHuman',11.1,33.85,204),('Gunner',28.1,36.35,181),('StrongHuman',25.85,30.6,117)]      # 家に立てこもる
HUMANS += [('Human',-46,-1.4,40),('StrongHuman',-70,38.6,120),('Human',46,14,250),('Human',30,43,200),('StrongHuman',64,-55,20),('Gunner',-20.4,-58.4,300),('Human',-16.4,73,220),('Human',24,-73.6,80)]      # 外側の街区を歩く
INDOORS = [('Gunner','Warehouse',4),('StrongHuman','Warehouse',6),('Human','School',3),('StrongHuman','School',5),('Gunner','Market',4),('Human','Clinic',4),('StrongHuman','Farm House',3),('Human','Lake House',4)]          # 外側の家に立てこもる: (種類, 家、立つ場所の番号)
HUMANS += [(k, *next(h for h in SHELTERS if h['name'] == n)['posts'][i], 180) for k, n, i in INDOORS]
ZOMBIES = [('Zombie',-16,7,120),('Zombie',17.6,13,220),('Zombie',16,-15,310)]
G = np.random.default_rng(30)
while len(ZOMBIES) < 30:                 # 残りは、ほかの者からいちばん離れた所へ1体ずつ置いて、町じゅうに散らす
    best = max((p for p in G.uniform(1.5-HALF, HALF-1.5, (160,2)) if not blocked(*p) and not any(a < p[0] < c and b < p[1] < d for a, b, c, d in (h['box'] for h in SHELTERS))), key=lambda p: min([math.hypot(*p)-6]+[math.hypot(p[0]-q[1], p[1]-q[2])+(2 if q in HUMANS else 0) for q in HUMANS+ZOMBIES]))
    ZOMBIES.append(('Zombie', round(float(best[0]), 1), round(float(best[1]), 1), int(G.integers(360))))
assert not any(blocked(x, z, .5) for _, x, z, _ in HUMANS+ZOMBIES)

# ---- 物を置いてよい場所。試合のたびに、この中から選ぶ (ItemField) ----
def reachable(step=.5, gap=.6):          # 始まる場所から歩いて行ける所: (x, z) → 行けるか
    from scipy.ndimage import label
    v = np.arange(-HALF, HALF+step/2, step); area = label(~np.array([[blocked(x, z, gap) for z in v] for x in v]))[0]; at = lambda x: int(round((x+HALF)/step)); home_ = area[at(0), at(0)]; return lambda x, z: area[at(x), at(z)] == home_
open_ = reachable(); ITEMS = []; GUARDED = []; PER_HOUSE = 4; G = np.random.default_rng(64); STARTS = [(0,0)]+[p[1:3] for p in HUMANS+ZOMBIES]
for h in SHELTERS:                       # 家の中に2つずつ、人間が立てこもる家には4つずつ。立てこもる人の足元はよける
    x0, z0, x1, z1 = h['box']; spots = [(x, z) for x in np.arange(x0+1, x1-.9, .25) for z in np.arange(z0+1, z1-.9, .25) if not blocked(x, z, .55) and open_(x, z)]; near = list(h['posts']); kept = any(x0 < x < x1 and z0 < z < z1 for _, x, z, _ in HUMANS)
    for _ in range(PER_HOUSE if kept else 2): p = max(spots, key=lambda p: min(math.dist(p, q) for q in near)); near.append(p); (GUARDED if kept else ITEMS).append((round(float(p[0]), 2), round(float(p[1]), 2)))
unseen = lambda x, z: any(a < x-t < c and b < z-t < d for h in SHELTERS for a, b, c, d in [h['box']] for t in np.arange(0, 2.8, .4)) or any('Bush' not in t[0] and math.hypot(x-t[2]-.8, z-t[3]-.8) < 2 for t in TREES)       # 家や木の向こうで、画面から見えない
for x, z in G.uniform(2-HALF, HALF-2, (9000,2)).round(1):
    if min(math.dist((x, z), p) for p in ITEMS+GUARDED) > 7.5 and not blocked(x, z) and open_(x, z) and not unseen(x, z) and min(math.dist((x, z), p) for p in STARTS) > 3: ITEMS.append((float(x), float(z)))
