"""右上の小さい地図の画像。町の配置から、平らな色で描く。画面の上が上になるように、カメラの向き (45度) に合わせて回す。"""
import math
from PIL import Image, ImageDraw
import layout as L
SIZE = 240                      # 画像の一辺の長さ (m)。まん中がシーンの原点
PX, FINE = 2048, 2              # 画像の画素数と、縁をなめらかにするための倍率
C = dict(out=(26,32,24), grass=(86,110,58), way=(62,64,72), walk=(142,140,132), stripe=(190,186,160), lot=(74,76,84), floor=(164,118,76), wall=(48,36,30), leaf=(50,82,40), bush=(64,96,46), fence=(178,150,108),
         Car=(126,92,86), CarWreck=(104,114,124), Bus=(190,152,70), ContainerR=(126,88,80), ContainerB=(88,106,126), Pump=(150,60,52), Grave=(150,148,140), GraveCross=(150,148,140), Tent=(82,106,92), TentB=(124,84,78), Rock1=(130,130,124), Rock2=(130,130,124), wood=(146,104,62))
def draw():
    n = PX*FINE; k = n/SIZE; im = Image.new('RGB', (n, n), C['out']); d = ImageDraw.Draw(im); h = math.sqrt(.5)
    at = lambda x, z: (n/2+(x-z)*h*k, n/2-(x+z)*h*k)
    def quad(x0, z0, x1, z1, c): d.polygon([at(x0,z0), at(x1,z0), at(x1,z1), at(x0,z1)], fill=c)
    def turned(o, hx, hz, c, cx=0, cz=0):        # 物の向きに合わせた四角
        a = math.radians(o['ry']); x, z = o['pos'][0], o['pos'][2]; d.polygon([at(x+u*math.cos(a)+v*math.sin(a), z-u*math.sin(a)+v*math.cos(a)) for u, v in ((cx-hx,cz-hz),(cx+hx,cz-hz),(cx+hx,cz+hz),(cx-hx,cz+hz))], fill=c)
    def dot(x, z, r, c): u, v = at(x, z); d.ellipse((u-r*k, v-r*k, u+r*k, v+r*k), fill=c)
    H = L.HALF; clip = lambda a: tuple(max(-H, min(H, v)) for v in a); quad(-H, -H, H, H, C['grass'])
    ground = {'Road': 'way', 'Sidewalk': 'walk', 'Parking': 'lot'}; flats = {n_: L.MESH[n_][0].arrays()[0] for n_ in ground}
    for n_ in ('Sidewalk', 'Parking', 'Road'):
        P = flats[n_]
        for i in range(0, len(P), 4): x0, z0, x1, z1 = clip((P[i][0], P[i][2], P[i+2][0], P[i+2][2])); x1 > x0 and z1 > z0 and quad(x0, z0, x1, z1, C[ground[n_]])
    for o in L.OBJ:
        if o['mesh'] == 'Stripe': turned(o, .25, 1., C['stripe'])
        if o['mesh'] and o['mesh'].endswith('Floor') and o['group'] == 'House': P = L.MESH[o['mesh']][0].arrays()[0]; quad(P[0][0], P[0][2], P[2][0], P[2][2], C['walk'] if L.MESH[o['mesh']][1] == 'StoreFloor' else C['floor'])
    for o in L.OBJ:
        for kind, s, c in o['col']:
            w = .16 if o['group'] == 'House' else 0
            if o['group'] == 'House': turned(o, s[0]/2+w, s[2]/2+w, C['wall'])
            elif o['name'].startswith('Fence Wall'): turned(o, s[0]/2+.12, s[2]/2+.12, C['fence'])
            elif o['group'] == 'Props' and kind == 'box' and (max(s[0], s[2]) >= .9 or o['mesh'] in C) and 'Lamp' not in o['name']: turned(o, s[0]/2*o['scale'], s[2]/2*o['scale'], C.get(o['mesh'], C['wood']), c[0], c[2])
        if (o['mesh'] or '').startswith('Rock'): dot(o['pos'][0], o['pos'][2], .45*o['scale'], C['Rock1'])
    for name, kind, x, z, _, s in L.TREES:
        if max(abs(x), abs(z)) < H: dot(x, z, *((1.5*s, C['leaf']) if 'Tree' in name else (.55*s, C['bush'])))
    return im.resize((PX, PX), Image.LANCZOS)
if __name__ == '__main__': import sys; draw().save(sys.argv[1])
