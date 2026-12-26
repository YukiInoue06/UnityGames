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

# ---- 地面 ----
put('Grass', mesh('Grass', flat(Mesh(), -60,-60,60,60, 0, 7.), 'Grass'), (0,0,0), group='Ground', col=[('box',(40,1,40),(0,-.5,0))], shadow=False)
road = Mesh()
for z in range(-60, 60, 10): flat(road, -10, z, -4, z+10, .008, 6.)
put('Road', mesh('Road', road, 'Asphalt'), (0,0,0), group='Ground', shadow=False)
side = Mesh()
mesh('Curb', Mesh().add(rbox(.16,.12,1.97,.03), 'curb')); mesh('Dash', Mesh().add(box(.14,.008,1.8), 'line')); mesh('EdgeLine', Mesh().add(box(.09,.006,8), 'line')); mesh('Manhole', Mesh().add(cyl(.38,.012,20), 'metal2').add(cyl(.33,.014,20), 'metal').add(box(.05,.017,.5), 'metal2', (-.12,0,0)).add(box(.05,.017,.5), 'metal2', (.12,0,0)).add(box(.05,.017,.6), 'metal2'))
for x0, x1, cx in ((-4,-2.5,-3.94), (-11.5,-10,-10.06)):
    flat(side, x0, -60, x1, 60, .022, 1.5)
    for z in range(-46, 46, 2): put('Curb', 'Curb', (cx+G.uniform(-.006,.006), -.026+G.uniform(-.004,.004), z+1), G.integers(2)*180+G.uniform(-.25,.25), 'Ground')
flat(side, -2.5, 1.0, 5.3, 2.2, .018, 1.2); flat(side, 5.3, 1.0, 7.0, 3.0, .018, 1.2)
for z in range(-46, 48, 4): put('Dash', 'Dash', (-7+G.uniform(-.01,.01), .0075, z), G.integers(2)*180, 'Ground', shadow=False)
for x in (-4.45, -9.55):
    for z in range(-44, 45, 8): put('Edge Line', 'EdgeLine', (x,.0075,z), G.integers(2)*180, 'Ground', shadow=False)
put('Manhole', 'Manhole', (-8.4,.006,-7.5), 25, 'Ground', shadow=False)
put('Sidewalk', mesh('Sidewalk', side, 'Concrete'), (0,0,0), group='Ground', shadow=False)
dec = Mesh()
for k, (kind, x, z, s, ry, a) in enumerate([('dirt',1.5,-1.5,6,20,1),('dirt',3.7,-3,4,80,1),('dirt',9,-12,7,140,1.2),('dirt',-13.5,3,5,10,1),('dirt',14.5,6,6,60,1),('dirt',1,8,4,0,1),('dirt',-14.5,-14,6,33,1),('dirt',5,15,7,200,1.3),('dirt',13,16,5,90,1),
     ('oil',-6.1,-3,2.6,18,.8),('oil',-8.6,8.6,2.4,-10,.9),('blood',-3.6,-6.6,1.9,30,1),('blood',-5,4.6,2.3,100,1),('blood',6.1,2.3,1.5,200,1),('blood',10.6,-6.2,2.2,60,1),('blood',-12.6,12,1.8,0,1),
     ('leaves',6.2,-11.4,4.6,0,1),('leaves',13.8,-7.6,4.4,70,1),('leaves',-13.6,8.4,4.8,30,1),('leaves',-12.6,-8.7,4.5,99,1),('leaves',15.6,14.6,4.6,10,1),('leaves',-9.3,-12,3.5,45,1),('leaves',1.2,12,4,12,1),('leaves',-4.6,14.6,3.4,170,1)]): decal(dec, kind, x, z, s, ry, .026+.0003*k if kind != 'dirt' else .002+.0004*k, a)
decal(dec, 'blood', 4.6, 6.6, 1.7, 20, .046); decal(dec, 'blood', 8.9, 4.3, 1.2, 80, .047)
put('Decals', mesh('Decals', dec, 'Decals'), (0,0,0), group='Ground', shadow=False)

# ---- 家 (外寸 x 2〜12, z 3〜11。南と西は中が見えるように低く切ってある) ----
LOW, HI = .9, 2.5; sid, pap, tr = Mesh(), Mesh(), Mesh(); fl = flat(Mesh(), 2,3,12,11, .022, 3.2)
wall(sid, (2,3), (2,11), 0, LOW, (-1,0), 1.8, 1.0); wall(sid, (2,3), (5.3,3), 0, LOW, (0,-1), 1.8, 1.0); wall(sid, (7,3), (12,3), 0, LOW, (0,-1), 1.8, 1.0); wall(sid, (12,3), (12,11), 0, HI, (1,0), 1.8, 1.0); wall(sid, (2,11), (12,11), 0, HI, (0,1), 1.8, 1.0)
wall(pap, (2.2,10.8), (11.8,10.8), 0, HI, (0,-1), 2.2, 2.2); wall(pap, (11.8,3.2), (11.8,10.8), 0, HI, (-1,0), 2.2, 2.2); wall(pap, (2.2,3.2), (2.2,10.8), 0, LOW, (1,0), 2.2, 2.2); wall(pap, (2.2,3.2), (5.3,3.2), 0, LOW, (0,1), 2.2, 2.2); wall(pap, (7,3.2), (11.8,3.2), 0, LOW, (0,1), 2.2, 2.2)
for x, s in ((7.4,-1),(7.6,1)): wall(pap, (x,7.8), (x,10.8), 0, LOW, (s,0), 2.2, 2.2)
wall(pap, (7.4,7.8), (7.6,7.8), 0, LOW, (0,-1), 2.2, 2.2)
def cap(x0, z0, x1, z1, y): tr.add(box(x1-x0,.03,z1-z0), 'cut', ((x0+x1)/2, y+.012, (z0+z1)/2), shade=(.5,.75))
for a in ((2,3,2.2,11,LOW),(2.2,3,5.3,3.2,LOW),(7,3,12,3.2,LOW),(7.4,7.8,7.6,10.8,LOW),(2,10.8,12,11,HI),(11.8,3.2,12,10.8,HI)): cap(*a)
for x, s in ((5.3,1),(7.0,-1)): tr.add(box(.09,LOW+.05,.28), 'trim', (x-.0*s,(LOW+.05)/2,3.1), shade=(.3,.95))
tr.add(box(1.7,.05,.3), 'wood2', (6.15,.002,3.1), shade=(.5,.8)); tr.add(box(1.5,.08,.7), 'stone', (6.15,-.014,2.62), shade=(.3,.9))
tr.add(box(.05,LOW,.2), 'wallend' if 0 else 'cut', (12.0,LOW/2,3.1), shade=(.3,.6)); tr.add(box(.2,HI-LOW,.02), 'cut', (11.9,(HI+LOW)/2,3.2), shade=(.4,.7)); tr.add(box(.02,HI-LOW,.2), 'cut', (2.2-.2,(HI+LOW)/2,10.9), shade=(.4,.7))
for (a, b, c, d) in ((2.2,10.785,11.8,10.785),(11.785,3.2,11.785,10.8)): tr.add(box(max(c-a,.03),.13,max(d-b,.03)), 'trim', ((a+c)/2,.12,(b+d)/2), shade=(.5,.9)); tr.add(box(max(c-a,.03),.07,max(d-b,.03)), 'trim', ((a+c)/2,2.44,(b+d)/2), shade=(.6,.95))
for x in (4.0,9.9): tr.merge(m.window(1.5,1.05), (x,1.65,10.77))
tr.merge(m.window(1.7,1.05), (11.77,1.65,5.6), 90); tr.merge(m.picture(), (6.4,1.7,10.77)); tr.merge(m.picture('rug1'), (11.77,1.7,8.6), 90)
put('House Floor', mesh('HouseFloor', fl, 'WoodFloor'), (0,0,0), group='House', shadow=False); put('House Siding', mesh('HouseSiding', sid, 'Siding'), (0,0,0), group='House'); put('House Wallpaper', mesh('HouseWallpaper', pap, 'Wallpaper'), (0,0,0), group='House', shadow=False)
put('House Trim', mesh('HouseTrim', tr), (0,0,0), group='House', shadow=False)
for n, p, s in (('North',(7,1.25,10.9),(10,2.5,.2)),('East',(11.9,1.25,6.9),(.2,2.5,7.8)),('West',(2.1,.45,6.9),(.2,.9,7.8)),('South A',(3.75,.45,3.1),(3.1,.9,.2)),('South B',(9.4,.45,3.1),(4.8,.9,.2)),('Inner',(7.5,.45,9.3),(.2,.9,3.0))): put('House Wall '+n, None, p, group='House', col=[('box', s, (0,0,0))])
for n, me, p, ry, c in [('Bed','Bed',(3.05,.06,9.55),0,boxc(1.5,.6,2.15)),('Nightstand',m.nightstand(),(4.15,.06,10.5),0,boxc(.5,.7,.45)),('Shelf',m.shelf(),(5.95,.06,10.55),0,boxc(1.6,1.8,.42)),('Table',m.table(),(9.6,.06,6.0),0,boxc(1.8,.8,1.0)),
     ('Counter',m.counter(),(9.6,.06,10.45),0,boxc(2.45,.95,.62)),('Fridge',m.fridge(),(11.3,.06,10.4),0,boxc(.72,1.8,.7)),('Sofa','Sofa',(11.2,.06,4.6),90,boxc(1.95,.8,.85))]: put(n, mesh(n, me, 'Soft' if isinstance(me, str) else 'Palette'), (p[0],.02,p[2]), ry, 'Furniture', [c])
mesh('Chair', m.chair())
for k, (x, z, ry) in enumerate(((9.15,5.25,8),(10.1,6.8,172),(8.35,5.95,75))): put(f'Chair {k+1}', 'Chair', (x,.02,z), ry, 'Furniture', [boxc(.44,.95,.44)])
put('Rug Bedroom', mesh('RugBedroom', m.rug(2.6,1.9)), (4.9,-.004,7.6), 0, 'Furniture', shadow=False); put('Rug Dining', mesh('RugDining', m.rug(2.9,2.3)), (9.5,-.004,6.0), 0, 'Furniture', shadow=False)

# ---- 道と庭の小物 ----
mesh('CrateA', m.crate(1.,0)); mesh('CrateB', m.crate(1.,1)); mesh('CrateSmall', m.crate(.8,2)); mesh('Barrel', m.barrel()); mesh('BarrelRust', m.barrel('rust')); mesh('TrashBag', 'TrashBag', 'Soft'); put('Trash Bag 1', 'TrashBag', (1.62,0,2.62), 30); put('Trash Bag 2', 'TrashBag', (1.05,0,2.95), 200, scale=.85)
for n, me, p, ry, c in [('Crate 1','CrateA',(3.2,.5,-2.5),12,1.),('Crate 2','CrateB',(4.4,.5,-2.9),-8,1.),('Crate 3','CrateSmall',(3.8,1.4,-2.7),30,.8)]: put(n, me, p, ry, 'Props', [('box',(c,c,c),(0,0,0))])
for n, me, x, z, ry in (('Barrel 1','Barrel',-2.6+.35,3.4,0),('Barrel 2','BarrelRust',-1.55,3.9,120),('Barrel 3','Barrel',-2.2,4.4,220)): put(n, me, (x,0,z), ry, 'Props', [capc(.35,1.)])
carc = [boxc(1.9,.7,4.4,cy=.6), ('box',(1.6,.6,2.2),(0,1.2,-.3))]; put('Car', mesh('Car', 'Car', 'Soft'), (-6,0,-3.5), 18, 'Props', carc); put('Wrecked Car', mesh('CarWreck', 'CarWreck', 'Soft'), (-8.6,0,8.8), 188, 'Props', carc)
mesh('Lamp', m.lamp()); mesh('Cone', m.cone()); mesh('Fence', m.fence()); mesh('Barricade', m.barricade())
for k, (x, z, ry) in enumerate(((-3.0,7.2,0),(-3.0,-9.5,0),(-11.0,-1.5,180))): put(f'Street Lamp {k+1}', 'Lamp', (x,0,z), ry, 'Props', [capc(.12,4.)])
for k, (x, z, ry) in enumerate(((-7.6,-6.4,10),(-5.0,-6.6,50),(-8.0,-1.0,80))): put(f'Cone {k+1}', 'Cone', (x,.01,z), ry)
put('Fallen Cone', 'Cone', (-4.9,.13,-1.0), 40)
OBJ[-1]['rx'] = 76
put('Mailbox', mesh('Mailbox', m.mailbox()), (-2.1,0,.7), -90, 'Props', [boxc(.2,1.3,.4)]); put('Trash Can', mesh('TrashCan', m.trash()), (1.5,0,3.35), 0, 'Props', [capc(.3,.95)]); put('Stop Sign', mesh('StopSign', m.sign()), (-3.2,0,16.5), 0, 'Props', [capc(.06,2.2)])
for k in range(20):
    c = -19+k*2
    for side_, x, z, ry in (('North',c,19.9,0),('South',c,-19.9,180),('East',19.9,-c,90),('West',-19.9,c,-90)):
        if side_ in ('North','South') and -11 < c < -3: continue
        put(f'Fence {side_} {k+1}', 'Fence', (x,0,z), ry, 'Fences')
for s, z, ry in (('North',19.8,0),('South',-19.8,180)):
    for k, x in enumerate((-9.5,-7.4,-5.3)): put(f'Barricade {s} {k+1}', 'Barricade', (x+.1*k,0,z-(.25 if z > 0 else -.25)*(k == 1)), ry+(k-1)*6, 'Fences')
for n, p, s in (('North',(0,.5,19.9),(40,1,.2)),('South',(0,.5,-19.9),(40,1,.2)),('East',(19.9,.5,0),(.2,1,40)),('West',(-19.9,.5,0),(.2,1,40))): put('Fence Wall '+n, None, p, group='Fences', col=[('box', s, (0,0,0))])

# ---- 草木 ----
for i in range(2): mesh(f'Rock{i+1}', f'Rock{i+1}', 'Soft')
TREES = []       # (種類, x, z, 向き, 大きさ)
for k, (x, z, me) in enumerate(((-14,8,'Tree1'),(-13,-9,'Tree2'),(14,-8,'Tree3'),(6,-12,'Tree1'),(16,15,'Tree2'))): TREES.append((f'Tree {k+1}', me, x, z, k*77, 1.)); put(f'Tree {k+1}', None, (x,0,z), k*77, 'Plants', [capc(.3,2.4)])
k = 0; pts = []
while k < 64:
    x, z = G.uniform(-36, 36, 2); e = max(abs(x), abs(z))
    if e < 21.8 or -12.8 < x < -1.5 or any(math.hypot(x-a, z-b) < 2.7 for a, b in pts): continue
    pts.append((x, z)); q = G.uniform(); TREES.append((f'Outer Tree {k+1}', ('Tree1','Tree2','Tree3','Pine1','Pine2')[int(q*5)], x, z, G.uniform(0,360), round(G.uniform(.9,1.3),2))); k += 1
for k, (x, z, s, i) in enumerate(((1.45,5.4,1.1,1),(1.35,6.9,.95,2),(1.4,9.4,1.2,1),(8.2,2.35,.9,2),(10.2,2.3,1.1,1),(11.6,2.4,.85,2),(-18.6,17.8,1.5,1),(18.4,-18,1.6,2),(18.7,3,1.2,1),(-18.8,-6,1.3,2),(4.5,18.8,1.3,1),(12,-18.8,1.4,1),(-13.4,18.6,1.2,2),(17.6,-3,1.,2))): TREES.append((f'Bush {k+1}', f'Bush{i}', x, z, k*50, s))
for k, (x, z, s, i) in enumerate(((12.5,-14.5,1.4,1),(-16.6,5.2,1.2,2),(1.2,16.4,1.3,1),(-12.8,-16.2,1.,2),(8.4,-5.8,.8,1),(15.2,9.6,1.1,2))): put(f'Rock {k+1}', f'Rock{i}', (x,-.02,z), k*70, 'Plants', scale=s)
def clear(x, z): return not (-11.7 < x < -2.3 or (1.6 < x < 12.4 and 2.7 < z < 11.3) or (-2.6 < x < 7.2 and .85 < z < 2.35) or (5.1 < x < 7.2 and 2 < z < 3.2))
