"""町の配置。Unityへの書き出しと、確認用の描画の両方がこれを読む。"""
import math
import numpy as np
import parts
from geo import *
import models as m

MESH = {}      # 名前 → (Mesh, 質感)
OBJ = []       # dict(name, group, mesh, mat, pos, ry, box/cap, shadow)
def mesh(name, me, mat='Palette'): MESH[name] = (me, mat); return name
def put(name, me, pos, ry=0, group='Props', col=None, shadow=True, scale=1.): OBJ.append(dict(name=name, mesh=me, pos=tuple(map(float, pos)), ry=float(ry), group=group, col=col or [], shadow=shadow, scale=scale))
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

# ---- 広さと道。町は一辺80m。南北の道が1本、東西の道が2本 ----
HALF = 40.; OUT = 80; WAY = (-10., -4.); CROSS = ((-28., -22.), (20., 26.)); WALK = 1.5          # 道の端の座標。WALKは歩道の幅
PAVED = []       # 草を生やさない四角 (x0, z0, x1, z1)
def pave(me, x0, z0, x1, z1, y, tile): PAVED.append((x0, z0, x1, z1)); return flat(me, x0, z0, x1, z1, y, tile)
def lengths(gaps):       # 交差する道をよけた、道に沿う区間
    e = [-OUT]+[v for g in gaps for v in g]+[OUT]; return list(zip(e[::2], e[1::2]))
ALONG = {'NS': lengths(CROSS), 'EW': lengths([WAY])}

# ---- 地面 ----
put('Grass', mesh('Grass', flat(Mesh(), -OUT,-OUT,OUT,OUT, 0, 7.), 'Grass'), (0,0,0), group='Ground', col=[('box',(HALF*2,1,HALF*2),(0,-.5,0))], shadow=False)
road, side = Mesh(), Mesh()
for z in range(-OUT, OUT, 10): pave(road, WAY[0], z, WAY[1], z+10, .008, 6.)
for a, b in ALONG['EW']:
    for z0, z1 in CROSS:
        for x in np.arange(a, b, 10): pave(road, x, z0, min(x+10, b), z1, .008, 6.)
put('Road', mesh('Road', road, 'Asphalt'), (0,0,0), group='Ground', shadow=False)
mesh('Curb', Mesh().add(box(.16,.12,1.97), 'curb')); mesh('Dash', Mesh().add(box(.14,.008,1.8), 'line')); mesh('EdgeLine', Mesh().add(box(.09,.006,8), 'line')); mesh('Stripe', Mesh().add(box(.42,.006,2.), 'line')); mesh('Manhole', Mesh().add(cyl(.38,.012,20), 'metal2').add(cyl(.33,.014,20), 'metal').add(box(.05,.017,.5), 'metal2', (-.12,0,0)).add(box(.05,.017,.5), 'metal2', (.12,0,0)).add(box(.05,.017,.6), 'metal2'))
SEEN = 66        # 画面に映ることがある範囲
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
street(WAY, ALONG['NS'], 'NS'); [street(c, ALONG['EW'], 'EW') for c in CROSS]
for z0, z1 in CROSS:             # 横断歩道
    for k in range(6):
        for z in (z0-1.6, z1+1.6): put('Stripe', 'Stripe', (WAY[0]+.75+k*.9,.0077,z), G.integers(2)*180, 'Ground', shadow=False)
        for x in (WAY[0]-1.6, WAY[1]+1.6): put('Stripe', 'Stripe', (x,.0077,z0+.75+k*.9), 90+G.integers(2)*180, 'Ground', shadow=False)
for x, z, r in ((-8.4,-7.5,25), (-5.6,31,70), (16.5,-26.4,10), (-24,21.6,50), (24,24.6,-30), (-26,-23.2,15)): put('Manhole', 'Manhole', (x,.006,z), r, 'Ground', shadow=False)
# 家の前の小道と、置き場、駐車場
for x0, z0, x1, z1 in ((-2.5,1,5.3,2.2),(5.3,1,7,3), (-24.2,3,-11.5,4.2),(-25.9,3,-24.2,5), (29.3,4.4,31,6),(29.3,3.2,40,4.4), (8.3,27.5,10,29.5), (-24,27.5,-22.3,29), (-2.5,-36.4,4,-34.9), (24.5,27.5,31.5,29.5)): pave(side, x0, z0, x1, z1, .018, 1.2)
pave(side, -38.5,-39,-13,-30.5, .016, 3.)
put('Sidewalk', mesh('Sidewalk', side, 'Concrete'), (0,0,0), group='Ground', shadow=False)
lot = Mesh(); [pave(lot, x, -39, x+7, -29.5, .007, 6.) for x in (18.,25.,32.)]; put('Parking', mesh('Parking', lot, 'Asphalt'), (0,0,0), group='Ground', shadow=False)
mesh('BayLine', Mesh().add(box(.1,.006,4.6), 'line')); [put('Bay Line', 'BayLine', (19.4+k*2.8,.0072,-36.4), 180*(k % 2), 'Ground', shadow=False) for k in range(7)]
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
put('Decals', mesh('Decals', dec, 'Decals'), (0,0,0), group='Ground', shadow=False)

# ---- 色違いの壁紙や外壁: 名前 → (元の画像, 掛ける色) ----
TINT = {'Siding2': ('Siding', (.72,.86,1.)), 'Siding3': ('Siding', (.98,.84,.62)), 'Siding4': ('Siding', (.92,.60,.52)), 'Wallpaper2': ('Wallpaper', (.82,.95,1.)), 'StoreFloor': ('Concrete', (.95,.93,.86))}
tile = lambda n: TINT[n][0] if n in TINT else n

# ---- 家。南と西の壁は、中が見えるように低く切ってある ----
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
    B += [('West'+' AB'[k*west:][:2*west], (x0+.1,LOW/2,(a+b)/2), (TH,LOW,b-a)) for k, (a, b) in enumerate(gaps(z0, Z1, west))]+[('South'+(' A',' B')[k]*(not west), ((a+b)/2,LOW/2,z0+.1), (b-a,LOW,TH)) for k, (a, b) in enumerate(gaps(X0, X1, not west))]+[('Inner', ((a+c)/2,LOW/2,(b+d)/2), (c-a,LOW,d-b)) for a, b, c, d in inner]
    for w_, p, s in B: put(f'{n} Wall {w_}'.rstrip(), None, p, group='House', col=[('box', s, (0,0,0))])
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

# ---- 道と庭の小物 ----
mesh('CrateA', m.crate(1.,0)); mesh('CrateB', m.crate(1.,1)); mesh('Barrel', m.barrel()); mesh('BarrelRust', m.barrel('rust')); mesh('TrashBag', 'TrashBag', 'Soft'); mesh('Car', 'Car', 'Soft'); mesh('CarWreck', 'CarWreck', 'Soft')
for n, f_ in (('Lamp',m.lamp),('Cone',m.cone),('Fence',m.fence),('Barricade',m.barricade),('Mailbox',m.mailbox),('TrashCan',m.trash),('StopSign',m.sign),('Tent',m.tent),('TentB',lambda: m.tent('blanket')),('Campfire',m.campfire),('Bench',m.bench),('Picnic',m.picnic),('Swing',m.swing),('Slide',m.slide),('Bus',m.bus),('ContainerR',lambda: m.container('car')),('ContainerB',lambda: m.container('car2'))): mesh(n, f_())
CARC = [boxc(1.9,.7,4.4,cy=.6), ('box',(1.6,.6,2.2),(0,1.2,-.3))]; cube = lambda c: [('box',(c,c,c),(0,0,0))]; NUM = {}
KINDS = {'Crate': ('CrateA', cube(1.)), 'Crate B': ('CrateB', cube(1.)), 'Small Crate': ('CrateB', cube(1.)), 'Barrel': ('Barrel', [capc(.35,1.)]), 'Rusty Barrel': ('BarrelRust', [capc(.35,1.)]), 'Trash Bag': ('TrashBag', None), 'Car': ('Car', CARC), 'Wrecked Car': ('CarWreck', CARC), 'Street Lamp': ('Lamp', [capc(.12,4.)]), 'Cone': ('Cone', None), 'Mailbox': ('Mailbox', [boxc(.2,1.3,.4)]), 'Trash Can': ('TrashCan', [capc(.3,.95)]), 'Stop Sign': ('StopSign', [capc(.06,2.2)]), 'Barricade': ('Barricade', [boxc(1.9,1.05,.3)]),
         'Tent': ('Tent', [boxc(2.2,1.4,2.9)]), 'Red Tent': ('TentB', [boxc(2.2,1.4,2.9)]), 'Campfire': ('Campfire', [boxc(1.1,.6,1.1)]), 'Bench': ('Bench', [boxc(1.7,.9,.55,cz=.06)]), 'Picnic Table': ('Picnic', [boxc(1.8,.8,1.75)]), 'Swing': ('Swing', [boxc(.2,1.6,1.,cx=-1.65), boxc(.2,1.6,1.,cx=1.65)]), 'Slide': ('Slide', [boxc(.6,1.6,3.2,cz=-.2)]), 'School Bus': ('Bus', [boxc(2.4,2.8,9.)]), 'Red Container': ('ContainerR', [boxc(2.44,2.5,6)]), 'Blue Container': ('ContainerB', [boxc(2.44,2.5,6)])}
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
for k in range(int(HALF)):             # 町を囲む柵。道が出ていく所は、車止めでふさぐ
    c = 1+k*2-HALF; e = HALF-.1
    for side_, x, z, ry in (('North',c,e,0),('South',c,-e,180),('East',e,-c,90),('West',-e,c,-90)):
        if any(a-1 < v < b+1 for v, gs in (((x, (WAY,)),) if side_ in ('North','South') else ((z, CROSS),)) for a, b in gs): continue
        put(f'Fence {side_} {k+1}', 'Fence', (x,0,z), ry, 'Fences')
for s, turn, at, sg in (('North',0,WAY,1),('South',0,WAY,-1))+tuple((f'{n} {i+1}',1,c,q) for i, c in enumerate(CROSS) for n, q in (('East',1),('West',-1))):
    for k in range(3): u = sg*(HALF-.2-.25*(k == 1)); v = at[0]+.5+2.1*k+.1*k; put(f'Barricade {s} {k+1}', 'Barricade', (u,0,v) if turn else (v,0,u), (90 if turn else 0)+(180 if sg < 0 else 0)+(k-1)*6, 'Fences')
for n, p, s in (('North',(0,.5,HALF-.1),(HALF*2,1,.2)),('South',(0,.5,.1-HALF),(HALF*2,1,.2)),('East',(HALF-.1,.5,0),(.2,1,HALF*2)),('West',(.1-HALF,.5,0),(.2,1,HALF*2))): put('Fence Wall '+n, None, p, group='Fences', col=[('box', s, (0,0,0))])

# ---- 草木 ----
for i in range(2): mesh(f'Rock{i+1}', f'Rock{i+1}', 'Soft')
TREES = []       # (種類, x, z, 向き, 大きさ)
for k, (x, z, me) in enumerate(((-14,8,'Tree1'),(-13,-9,'Tree2'),(14,-8,'Tree3'),(6,-12,'Tree1'),(16,15,'Tree2'), (22,-11,'Tree1'),(37,-16.5,'Tree2'),(29.4,-18,'Tree3'),(20.6,-1.6,'Tree2'),(38,-1,'Tree1'),(37.6,12,'Pine1'),(21.6,15.6,'Tree3'), (-37,-3,'Tree2'),(-36.4,-18,'Pine2'),(-18.2,-15.6,'Tree3'),(-37,16.4,'Tree1'),(-16.4,14.6,'Pine1'),(-38.4,2.2,'Tree3'), (-.6,37.4,'Tree1'),(18,36.6,'Tree2'),(-14.8,37,'Pine2'),(-34.4,36.8,'Tree3'),(37.4,31.4,'Tree1'), (.4,-31.6,'Tree3'),(16.2,-37.8,'Pine1'))): TREES.append((f'Tree {k+1}', me, x, z, k*77, 1.)); put(f'Tree {k+1}', None, (x,0,z), k*77, 'Plants', [capc(.3,2.4)])
k = 0; pts = []
while k < 112:
    x, z = G.uniform(-57, 57, 2); e = max(abs(x), abs(z))
    if e < HALF+(4.5 if min(x, z) < -HALF else 1.8) or WAY[0]-2.8 < x < WAY[1]+2.5 or any(a-2.5 < z < b+2.8 for a, b in CROSS) or any(math.hypot(x-a, z-b) < 2.7 for a, b in pts): continue       # 手前(南と西)の木は、町の中を隠さないように離す
    pts.append((x, z)); q = G.uniform(); TREES.append((f'Outer Tree {k+1}', ('Tree1','Tree2','Tree3','Pine1','Pine2')[int(q*5)], x, z, G.uniform(0,360), round(G.uniform(.9,1.3),2))); k += 1
for k, (x, z, s, i) in enumerate(((1.45,5.4,1.1,1),(1.35,6.9,.95,2),(1.4,9.4,1.2,1),(8.2,2.35,.9,2),(10.2,2.3,1.1,1),(11.6,2.4,.85,2),(-18.6,17.4,1.5,1),(18.4,-18,1.6,2),(18.7,3,1.2,1),(-18.8,-6,1.3,2),(4.5,17.6,1.3,1),(12,-18.8,1.4,1),(-13.4,17,1.2,2),(17.6,-3,1.,2),
    (25.4,7.4,1.1,1),(25.3,9.2,1.,2),(25.4,12.6,1.2,1),(27.4,5.3,.9,2),(33,5.3,1.1,1),(34.8,5.2,.9,2),(38.6,17,1.4,1),(39,-19,1.5,2),(24,-19.2,1.3,1),(39,-10,1.2,2),(20.4,-19,1.2,1),(-32.2,8.6,1.1,1),(-32.1,11,1.2,2),(-29,4.3,.9,1),(-22.4,2.4,.9,2),(-39,-8,1.4,1),(-38.8,-12,1.2,2),(-39,12,1.3,1),(-16,-18.8,1.3,2),(-30,-19.2,1.2,1),(-14,.9,1.,2),
    (4.3,31,1.,1),(4.3,33.6,1.2,2),(12.6,28.6,.9,1),(6.2,28.6,.9,2),(16,39,1.3,1),(38.8,38.8,1.5,2),(2,38.6,1.3,1),(-30.2,30.6,1.1,1),(-30.3,34,1.2,2),(-26.6,28.3,.9,1),(-20.4,28.3,1.,2),(-13,30,1.2,1),(-38.8,39,1.4,2),(-38.6,29,1.2,1),(3.3,-38,1.1,1),(1,-39,1.3,2),(10,-30.2,1.,1),(12.4,-30.3,1.1,2),(15.2,-30.6,1.2,1),(39,-38.8,1.4,2),(-39,-30.2,1.2,1),(-12.4,-31.4,.9,2))): TREES.append((f'Bush {k+1}', f'Bush{i}', x, z, k*50, s))
for k, (x, z, s, i) in enumerate(((12.5,-14.5,1.4,1),(-16.6,5.2,1.2,2),(1.2,16.4,1.3,1),(-12.8,-16.2,1.,2),(8.4,-5.8,.8,1),(15.2,9.6,1.1,2), (24.6,-3.6,1.2,1),(35.4,-18.4,1.5,2),(23,10.2,1.,1),(-35,-10.4,1.4,1),(-23.4,-4,1.,2),(-17.4,1.4,1.2,1),(-38,5.6,1.3,2),(1.8,34.6,1.2,2),(17.2,31.4,1.1,1),(-33.4,31.4,1.3,2),(-14.4,33.2,1.1,1),(16.4,-33.4,1.,1),(1.4,-33.6,.9,2),(38.6,34,1.3,1))): put(f'Rock {k+1}', f'Rock{i}', (x,-.02,z), k*70, 'Plants', scale=s)
def clear(x, z): return not any(a-.3 < x < c+.3 and b-.3 < z < d+.3 for a, b, c, d in PAVED)

# ---- 立てこもる家と、外を歩く人の行き先 ----
def blocked(x, z, room=.8):              # 物や壁にぶつからずに立てるか
    for o in OBJ:
        for k, s, c in o['col']:
            if o['name'] == 'Grass': continue
            a = math.radians(o['ry']); dx, dz = x-o['pos'][0], z-o['pos'][2]; u, v = dx*math.cos(a)-dz*math.sin(a)-c[0], dx*math.sin(a)+dz*math.cos(a)-c[2]; hx, hz = (s[0]/2, s[2]/2) if k == 'box' else (s[0], s[0])
            if abs(u) < hx+room and abs(v) < hz+room: return True
    return False
def inside(x0, z0, x1, z1, door):       # 入口から歩いて行ける所: (x, z) → 入口からの道のり
    step = .25; start = min(((x, z) for x in np.arange(x0+.6, x1-.5, step) for z in np.arange(z0+.6, z1-.5, step) if not blocked(x, z, .4)), key=lambda p: math.dist(p, door)); far = {start: 0.}; todo = [start]
    for p in todo:                       # 近い順に広げる
        for dx, dz in ((step,0),(-step,0),(0,step),(0,-step)):
            q = (p[0]+dx, p[1]+dz)
            if q not in far and x0+.5 < q[0] < x1-.5 and z0+.5 < q[1] < z1-.5 and not blocked(*q, .4): far[q] = far[p]+step; todo.append(q)
    return far
def shelter(n, x0, z0, x1, z1, door, west=False, wide=1.7):
    """人が立つ場所を、入口の両脇に2つと、家の中に散らして5つ選ぶ。"""
    at = (x0, door) if west else (door, z0); far = inside(x0, z0, x1, z1, at); spots = []
    for side_ in (-1, 1):
        aim = (x0+1.1, door+side_*(wide/2+.65)) if west else (door+side_*(wide/2+.65), z0+1.1); spots.append(min((p for p in far if not blocked(*p, .6)), key=lambda p: math.dist(p, aim)))
    while len(spots) < 7: spots.append(max((p for p in far if not blocked(*p, .65)), key=lambda p: min(math.dist(p, q) for q in spots)+.25*min(far[p], 6)))
    return dict(name=n, box=(x0, z0, x1, z1), door=at, porch=(x0-2.2, door) if west else (door, z0-2.2), posts=[(round(float(x), 2), round(float(z), 2)) for x, z in spots])
SHELTERS = [shelter('House',2,3,12,11,6.15), shelter('East House',26,6,36,14,30.15), shelter('West House',-31.5,5,-20.5,13.5,-25.05), shelter('North House',5,29.5,15,37.5,9.15), shelter('Northwest House',-29.5,29,-18.5,37.5,-23.15), shelter('South House',4,-39,14,-31,-35.65,west=True), shelter('Store',21,29.5,35,38.5,28,wide=3.)]
WALKS = [(-3.2,-6),(-3.2,2.5),(-3.2,11),(-10.8,-9),(-10.8,1),(-10.8,11.5),(-3.2,30),(-10.8,33),(-3.2,-33),(-10.8,-36), (3,-21.2),(14,-21.2),(24,-21.2),(35,-21.2),(4,-28.8),(26,-28.8),(36,-28.6),(-20,-20.8),(-31,-21.2),(-14,-28.8),(-34,-28.8), (4,19.2),(12,26.8),(24,19.2),(33,26.8),(-15,26.8),(-20,19.2),(-32,19.2),(-33,26.8),      # 歩道
         (0,-1),(9,-1),(14,6),(12.5,-15),(8,14), (24,-9.5),(30,-12.5),(34.5,-3.5),(29,2.5),(22,3), (-25,-7),(-34.5,-12.5),(-20,-1),(-29,-4),(-17,10), (24,-33),(29,-33),(16,-34), (-22.5,-34.8),(-29.8,-35), (1.5,-35.6),(17.5,30),(37.4,30),(-34,33.5),(-15,31)]      # 庭、公園、キャンプ、駐車場、置き場
assert not [p for p in WALKS if blocked(*p, .5)], [p for p in WALKS if blocked(*p, .5)]
assert not [h['name'] for h in SHELTERS if blocked(*h['porch'], .5)], [h['name'] for h in SHELTERS if blocked(*h['porch'], .5)]

# ---- 登場人物の最初の場所: (種類, x, z, 向き)。プレイヤーは原点から始まる。家の中から始めた人間は、その家に立てこもる ----
HUMANS = [('Human',-12,13,150),('Human',-4.5,14,200),('Human',10,-9,20),('Human',2,-15,90),('StrongHuman',15,3,300),('StrongHuman',-9,-14,45),('StrongHuman',-27,-8.6,60),('Gunner',-24.4,-34.8,90),      # 外を歩く。始まる場所の近くには、弱い人間を多くする
          ('Gunner',8.1,7.6,203),('Human',5.35,9.6,173),('StrongHuman',30.35,10.85,182),('Gunner',-25.4,10.35,176),('Human',-29.15,12.1,150),('StrongHuman',11.1,33.85,204),('Gunner',28.1,36.35,181),('StrongHuman',25.85,30.6,117)]      # 家に立てこもる
ZOMBIES = [('Zombie',-16,7,120),('Zombie',17.6,13,220),('Zombie',16,-15,310),('Zombie',-6.5,-19.2,60),('Zombie',4,16,200),('Zombie',-16,-16,45),('Zombie',17,-4,270)]
G = np.random.default_rng(30)
while len(ZOMBIES) < 30:                 # 残りは、ほかの者からいちばん離れた所へ1体ずつ置いて、町じゅうに散らす
    best = max((p for p in G.uniform(1.5-HALF, HALF-1.5, (60,2)) if not blocked(*p)), key=lambda p: min([math.hypot(*p)-6]+[math.hypot(p[0]-q[1], p[1]-q[2])+(2 if q in HUMANS else 0) for q in HUMANS+ZOMBIES]))
    ZOMBIES.append(('Zombie', round(float(best[0]), 1), round(float(best[1]), 1), int(G.integers(360))))
assert not any(blocked(x, z, .5) for _, x, z, _ in HUMANS+ZOMBIES)
