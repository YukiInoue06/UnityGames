"""ロビーで選べる5人のゾンビの、服と小物。体つきと顔は sdf.py にある。"""
import numpy as np
from sdf import *
C = lambda *a: np.array(a, F)/255
# 名前が zombiew で始まるものは女性
# 部品の色。1人ずつ、最初がプレイヤー、残りがほかのゾンビ
BASE = {'helmet': C(222,170,34), 'shield': C(150,30,24), 'coat': C(150,120,74), 'trim': C(196,214,60), 'tank': C(196,150,40), 'harness': C(38,38,40), 'rubber': C(40,40,42), 'cap': C(30,38,62), 'visor': C(18,18,20), 'uniform': C(46,60,98), 'slacks': C(32,38,58), 'vest': C(26,28,34), 'belt': C(26,24,24), 'gold': C(214,170,62), 'gear': C(30,30,34),
        'suit': C(66,70,84), 'shirt': C(222,222,214), 'tie': C(172,28,32), 'glasses': C(20,18,18), 'leather': C(44,30,24), 'hoodie': C(74,128,84), 'denim': C(66,86,124), 'shoe': C(196,60,50), 'rubbersole': C(214,208,194), 'tee': C(226,206,196), 'shorts': C(76,100,142), 'band': C(212,72,84), 'cord': C(210,206,190)}
LOOKS = {'zombie_fire': [dict(hair=(60,42,30)), dict(helmet=(168,34,28), shield=(214,176,60), coat=(56,58,64), trim=(222,196,70), tank=(110,116,122), hair=(36,32,30))],
         'zombie_police': [dict(hair=(48,36,28)), dict(cap=(66,60,48), uniform=(150,136,100), slacks=(84,72,52), vest=(58,52,42), hair=(110,84,54))],
         'zombie_office': [dict(hair=(34,30,30)), dict(suit=(122,100,74), tie=(40,84,120), shirt=(206,214,222), hair=(116,110,104))],
         'zombie_a': [dict(hair=(112,74,40)), dict(hoodie=(176,92,44), denim=(58,60,70), shoe=(60,62,70), hair=(36,32,30)), dict(hoodie=(96,100,116), denim=(104,96,74), shoe=(78,110,80), hair=(150,116,70))],
         'zombiew_b': [dict(hair=(126,66,36)), dict(tee=(110,150,160), band=(236,206,96), shorts=(70,64,72), shoe=(222,218,206), hair=(40,32,30)), dict(tee=(188,164,96), band=(90,120,84), shorts=(120,104,88), shoe=(92,84,120), hair=(178,140,84))]}

def seg(t, a, b): return np.maximum(a-t, t-b)
def arch(P, c, r, tube): return ln(np.stack([np.hypot((P[:,1]-c[1])/1., (P[:,2]-c[2])/r[1]*r[0])-r[0], P[:,0]], 1))-tube
def short_hair(P, seed=5): return smax(ell(P, (0,1.708,-.02), (.086,.094,.106)), np.maximum(1.655+.75*np.maximum(P[:,2]+.02, 0)-P[:,1], -1), .01)-.004*noise(P, V(70,16,70), seed)-.002*noise(P, V(160,40,160), 6)
def barefoot(Q): return su(.02, cone(Q, (AK[0],.04,-.055), (AK[0]+.012,.03,.09), .034,.03), ell(Q, (AK[0]+.012,.022,.12), (.042,.02,.04)))
def shoe(Q, top=.075):
    a = AK; d = su(.03, cone(Q, (a[0],.05,-.05), (a[0]+.012,.042,.125), .044,.038), cone(Q, (a[0],.06,-.03), (a[0],top,-.024), .046,.045), ell(Q, (a[0]+.012,.045,.12), (.047,.034,.055))); return smax(d, .012-Q[:,1], .008)

def dress(kind, G, P, Q, t, chest, sl, fold, s1):
    """G (skin, eye だけが入っている) に、服、髪、小物を足す。"""
    right = P[:,0] > 0; front = P[:,2] > 0; x = Q[:,0]; z = P[:,2]
    ragged = lambda y, k, s: y+k*noise(P, V(17,0,17), s)+k*.7*noise(P, V(50,8,50), s+1)       # 破れた裾の高さ
    sleeve = lambda l, r, k=.03, s=13: np.where(x > .205, s1-np.where(right, r+k*noise(P, 24, s)+k*.5*noise(P, 80, s), l+k*.25*noise(P, 40, s+1)), -1.)       # 袖口。左右で長さを変える
    body = lambda a, b=0., k=.0065: smin(chest-a, sl-b, .04)-k*(fold-.3)
    G['teeth'] = np.minimum(np.maximum(rbox(Q, (0,1.5975,.077), (.043,.011,.02), .003), .0011-np.abs((x+.0045) % .009-.0045)), np.maximum(rbox(Q, (0,1.560,.071), (.038,.010,.018), .003), .0011-np.abs((x+.0045) % .009-.0045)))
    skirt = lambda y, a, b, sq=1.22: (lambda p: cone(p, (0,1.06,0), (0,y-.05,0), a, b))(P*V(1,1,sq))/1.1
    if kind == 'zombie_fire':       # 消防士: つばの広いヘルメット、反射材の付いた厚い上着、背中の空気ボンベ
        pants = legs(Q, P, .014, 7); G['slacks'] = pants; G['rubber'] = smin(boot(Q, .21)-.004, torus(Q, (AK[0],.2,-.022), .058,.008), .006)
        c = smin(body(.021, .010, .0085), skirt(.84, .158, .19)-.004*(fold-.3), .05); c = smax(c, ragged(.85, .02, 11)-t, .006); c = smax(c, sleeve(.215, .02), .004); c = smin(c, smax(cone(P, (0,1.43,-.02), (0,1.55,-.014), .098,.09), -cone(P, (0,1.4,-.015), (0,1.62,-.005), .076,.08), .006), .02); c = smax(c, t-1.545+.55*np.maximum(z+.03, 0), .008)
        flap = np.abs(P[:,0]-.028)-.03; c = np.where(front, smin(c, smax(c-.005, np.maximum(flap, .86-t), .003), .002), c); G['coat'] = c
        bands = np.minimum(np.minimum(np.abs(t-.915), np.abs(t-1.215))-.024, np.where(x > .2, np.abs(s1-.135)-.022, 1.)); G['trim'] = np.minimum(np.maximum(c-.0035, bands), np.maximum(pants-.0035, np.abs(t-.33)-.024)); 
        dome = smax(ell(P, (0,1.728,-.014), (.106,.122,.126)), 1.712-t, .008); ridge_ = smax(arch(P, (0,1.728,-.014), (.121,.125), .0085), 1.72-t, .004); br = (P-V(0,1.712,-.03))@rot(4,0,0); drop = .12*np.maximum(-br[:,2]-.09, 0)+.9*np.maximum(np.abs(br[:,0])-.1, 0)**1.5; brim = (np.hypot(br[:,0]/.142, br[:,2]/.178)-1)*.14; G['helmet'] = su(.012, dome, ridge_, smax(brim, np.abs(br[:,1]+drop)-.0055, .006))
        G['shield'] = np.minimum(rbox(P, (0,1.785,.108), (.062,.074,.014), .006, rot(-24,0,0)), 1.)
        G['tank'] = smin(cone(P, (0,1.09,-.215), (0,1.36,-.215), .066,.066), cone(P, (0,1.36,-.215), (0,1.43,-.215), .026,.02), .02); G['harness'] = np.minimum(np.minimum(np.maximum(cone(P, (0,1.0,-.215), (0,1.5,-.215), .070,.070), np.minimum(np.abs(t-1.14), np.abs(t-1.32))-.014), rbox(P, (0,1.22,-.155), (.17,.36,.03), .012)), smax(np.minimum(np.maximum(c-.009, np.abs(x-.112)-.021), 9.), seg(t, 1.0, 1.54), .003)); G['harness'] = np.where((z > -.17) | (x < .1), G['harness'], np.maximum(G['harness'], .01)); G['harness'] = np.minimum(G['harness'], np.maximum(c-.008, np.abs(t-1.025)-.02))
        G['hair'] = np.maximum(short_hair(P), t-1.72)
    elif kind == 'zombie_police':   # 警察官: ひさしの付いた帽子、半袖の制服、防刃ベスト、道具の付いたベルト
        pants = legs(Q, P, .003, 7); G['slacks'] = pants; G['rubber'] = boot(Q, .13)
        c = body(.008, .004); c = smax(c, .955-t, .006); c = smax(c, sleeve(-.085, -.15, .022), .003); c = smin(c, smax(cone(P, (0,1.45,-.018), (0,1.512,-.008), .083,.076), -cone(P, (0,1.4,-.015), (0,1.6,-.003), .064,.066), .006), .012); c = smax(c, t-1.512+.25*np.maximum(.03-x, 0)*front, .006); G['uniform'] = c
        v = smax(smax(chest-.024-.004*(fold-.3)*.3, seg(t, 1.045, 1.405), .012), x-.15-.03*ss(1.3,1.1,t)+.075*ss(1.3,1.4,t), .012); pk = np.maximum(np.abs(np.abs(x-.075))-.036, np.abs(t-1.125)-.036); v = np.where(front, smin(v, smax(v-.014, pk, .005), .004), v); G['vest'] = v
        G['belt'] = smax(legs(Q, P, .003, 7)-.013, np.abs(t-.985)-.024, .005); hip = lambda p, s, R=None: rbox(P, p, s, .009, R); G['gear'] = np.minimum(np.minimum(np.minimum(hip((.176,.93,-.005), (.045,.14,.07), rot(0,0,5)), hip((-.165,.985,.045), (.05,.075,.045))), np.minimum(hip((-.155,.97,-.055), (.05,.07,.05)), hip((.06,.985,-.135), (.065,.06,.04)))), np.minimum(rbox(P, (.105,1.365,.112), (.034,.06,.026), .006, rot(-14,18,0)), cone(P, (.11,1.39,.105), (.118,1.44,.085), .005,.004)))
        G['gold'] = np.minimum(ell(P, (-.075,1.315,.137), (.021,.026,.012)), np.minimum(rbox(P, (0,.985,.128), (.046,.034,.012), .004), ell(P, (0,1.79,.112), (.019,.023,.011), rot(-12,0,0))))
        top = ell(P, (0,1.806,-.008), (.126,.032,.136), rot(-7,0,0)); band = np.maximum(np.maximum(np.hypot(P[:,0]/.096, (z+.012)/.112)-1, 0)*.1+np.minimum(np.hypot(P[:,0]/.096, (z+.012)/.112)-1, 0)*.1, seg(t, 1.735, 1.80)); G['cap'] = smin(top, band, .016)
        vp = (P-V(0,1.742,.092))@rot(20,0,0); G['visor'] = np.minimum(smax(np.maximum((np.hypot(vp[:,0]/.082, vp[:,2]/.066)-1)*.07, -vp[:,2]-.02), np.abs(vp[:,1]+.35*vp[:,0]**2/.08)-.005, .004), np.maximum(band-.0035, seg(t, 1.738, 1.756)))
        G['hair'] = np.maximum(short_hair(P), t-1.745)
    elif kind == 'zombie_office':   # サラリーマン: 背広、ゆるんだネクタイ、眼鏡。片方の靴をなくしている
        pants = legs(Q, P, .001, 7); tear = .27+.05*noise(P, 26, 8)+.03*noise(P, 70, 9); G['suit'] = np.where(right, smax(pants, tear-t, .004), pants); G['leather'] = np.where(right, 1., shoe(Q)); G['skin'] = np.minimum(G['skin'], np.where(right, smin(cone(Q, KN, AK, .054,.037), barefoot(Q), .02), 1.))
        sh = smin(chest-.005, sl+.006, .04)-.004*(fold-.3); sh = smax(sh, .97-t, .004); sh = smax(sh, sleeve(.236, .1, .02, 23), .002); sh = smin(sh, smax(smax(cone(P, (0,1.455,-.018), (0,1.525,-.006), .079,.071), -cone(P, (0,1.4,-.015), (0,1.6,-.002), .062,.063), .005), 1.45-t, .004), .008); G['shirt'] = smax(sh, t-1.522+.9*np.maximum(.03-x, 0)*front, .004)
        j = smin(body(.015, .002, .006), skirt(.86, .142, .163)-.003*(fold-.3), .05); j = smax(j, ragged(.875, .012, 11)-t, .005); j = smax(j, sleeve(.205, .0, .03), .003); j = smax(j, -cone(P, (0,1.40,-.004), (0,1.60,-.004), .071,.088), .008); open_ = .012+.235*np.maximum(t-1.115, 0)**.82; low = .55*np.maximum(1.06-t, 0); gap = np.where(front, x-np.where(t > 1.115, open_, np.where(t < 1.06, low, 0)), 1.); lap = np.where(front, smax(j-.0065, np.maximum(gap-.05*ss(1.115,1.2,t)-.012, 1.13-t), .003), 1.); j = smin(j, lap, .002); j = smax(j, np.where(front, np.where(t > 1.115, open_-x, np.where(t < 1.06, low-x, -1.)), -1.), .004); hole = np.where(front, ell(P, (.105,1.19,.1), (.036,.05,.06))+.012*noise(P, 45, 15), 1.); j = smax(j, -hole, .003); G['suit'] = np.minimum(G['suit'], j)
        off = .012*np.sin((1.46-t)*9)+.055*np.maximum(1.4-t, 0); w = .013+.022*ss(1.44,1.12,t); lift = sh-.0085-.012*ss(1.3,1.12,t); G['tie'] = np.where(front, np.minimum(smax(smax(lift, np.abs(P[:,0]-off)-w, .003), np.maximum(t-1.44, 1.085+.9*np.abs(P[:,0]-off)-t), .003), rbox(P, (.004,1.445,.082), (.040,.036,.034), .010, rot(-20,0,8))), 1.)
        G['gold'] = ell(P, (.012,1.09,.137), (.008,.008,.008)); G['belt'] = smax(pants-.008, np.abs(t-.985)-.018, .004)
        gp = (P-V(0,1.66,.1))@rot(3,0,-5); gq = np.abs(gp[:,0]); ring = np.hypot(np.maximum(np.abs(gq-.034)-.012, 0), np.maximum(np.abs(gp[:,1])-.006, 0)); G['glasses'] = np.minimum(np.minimum(np.maximum(np.abs(ring-.0125)-.0032, np.abs(gp[:,2]-.004+.25*np.maximum(gq-.03, 0))-.0035), cone(np.stack([gq, gp[:,1], gp[:,2]], 1), (0,.004,.006), (.01,.004,.006), .0032,.0032)), cone(np.stack([gq, gp[:,1], gp[:,2]], 1), (.058,.004,-.004), (.084,.0,-.1), .0034,.0034))
        hh = smin(short_hair(P), ell(P, (-.028,1.772,.05), (.05,.026,.042), rot(0,0,14)), .03); hh = smax(hh, -cone(P, (.036,1.812,-.06), (.036,1.795,.09), .005,.005), .008); G['hair'] = hh
    elif kind == 'zombie_a':        # 一般人A: フードを下ろしたパーカー、ジーンズ、運動靴
        pants = legs(Q, P, .005, 7); knee = np.where(right & front, ell(P, (.108,.5,.09), (.045,.04,.06))+.015*noise(P, 40, 8), 1.); G['denim'] = smax(pants, -knee, .003); G['skin'] = np.minimum(G['skin'], np.where(right, cone(Q, (.105,.62,.006), KN, .066,.058), 1.)); G['skin'] = np.minimum(G['skin'], np.where(right, cone(Q, KN, (.11,.4,0), .058,.055), 1.)); G['shoe'] = shoe(Q, .085)
        c = body(.013, .006, .0075); hem = .935+.008*noise(P, 9, 2); c = smax(c, hem-t, .012); c = smin(c, smax(torus(P, (0,.955,0), .163,.018,.8), hem-.012-t, .01), .02); c = smax(c, sleeve(.225, .03), .004); c = smin(c, np.where(right, 1., cone(Q, tuple(V(*WR)-AD*.045), tuple(V(*WR)-AD*.02), .055,.052)), .012); hole = np.where(front, ell(P, (-.09,1.2,.115), (.04,.032,.06))+.012*noise(P, 45, 15), 1.); c = smax(c, -hole, .003)
        kang = np.maximum(np.maximum(np.abs(t-1.075)-.055, x-.115+.6*np.maximum(t-1.08, 0)), -z); c = np.where(front, smin(c, smax(c-.007, kang, .004), .003), c); hood = su(.03, smax(torus(P*V(1,1,1), (0,1.475,-.035), .098,.034,.95), -(cone(P, (0,1.42,-.01), (0,1.62,.02), .064,.074)), .01), ell(P, (0,1.44,-.118), (.105,.07,.055)), ell(P, (0,1.385,-.135), (.06,.07,.035)))-.005*(fold-.3); hood = smax(hood, -cone(P, (0,1.6,-.06), (0,1.485,-.085), .062,.03), .012); G['hoodie'] = smin(c, hood, .014)
        G['cord'] = np.where(front, np.minimum(cone(Q, (.032,1.455,.088), (.036,1.36,.136), .0045,.0045), cone(Q, (.036,1.36,.136), (.035,1.33,.139), .0065,.0065)), 1.)
        hh = smin(ell(P, (0,1.714,-.018), (.09,.096,.11)), su(.02, ell(P, (-.03,1.782,.055), (.045,.03,.045)), ell(P, (.04,1.775,.045), (.035,.03,.04))), .02); hh = smax(hh, 1.64+.85*np.maximum(z+.02, 0)-t, .012); G['hair'] = hh-.009*noise(P, V(48,18,48), 5)-.004*noise(P, V(120,36,120), 6)
    else:                           # 一般人B (女性): しま模様のTシャツ、ショートパンツ、運動靴、後ろで結んだ髪とヘアバンド
        leg = smin(cone(Q, HIP, KN, .088,.062), cone(Q, KN, AK, .058,.038), .03); G['skin'] = np.minimum(G['skin'], leg); G['shoe'] = np.where(P[:,0] < 9, shoe(Q, .085), 1.); G['shirt'] = np.maximum(cone(Q, (AK[0],.12,-.018), (AK[0],.075,-.02), .047,.046), seg(t, .07, .135+.01*noise(P, 30, 4)))       # shirt: 白い靴下
        G['shorts'] = smax(legs(Q, P, .010, 7), ragged(.70, .014, 11)-t, .004); c = body(.008, .006); c = smax(c, ragged(.955, .03, 11)-t, .003); c = smax(c, sleeve(-.12, -.2, .02), .003); hole = np.where(front, ell(P, (-.09,1.13,.11), (.05,.034,.06))+.012*noise(P, 45, 15), 1.); c = smax(c, -hole, .003); c = smax(c, -ell(P, (0,1.505,.03), (.078,.05,.09)), .01); G['tee'] = c; G['belt'] = smax(legs(Q, P, .010, 7)-.007, np.abs(t-.975)-.016, .004)
        G['skin'] = np.minimum(G['skin'], np.maximum(chest+.004-.0045*np.cos((t+.25*x)*190)*np.exp(-((P[:,0]+.09)/.06)**2)*front, 1.-t))
        hh = smin(ell(P, (0,1.714,-.018), (.09,.095,.11)), ell(P, (.025,1.768,.05), (.05,.028,.042)), .03); hh = smax(hh, 1.63+.9*np.maximum(z+.03, 0)-t, .012); hh = smin(hh, cone(Q, (.077,1.72,.028), (.088,1.6,.034), .019,.01), .02); tail = su(.03, ell(P, (0,1.765,-.135), (.036,.036,.04)), cone(P, (0,1.755,-.16), (.012,1.62,-.225), .038,.046), cone(P, (.012,1.62,-.225), (.03,1.42,-.2), .045,.014)); G['hair'] = smin(hh, tail, .018)-.0045*noise(P, V(80,8,80), 5)-.0025*noise(P, V(170,14,170), 6)
        bp = (P-V(0,1.7,-.02))@rot(-24,0,0); G['band'] = np.minimum(np.maximum(np.maximum(G['hair']-.0045, np.abs(bp[:,2])-.017), 1.66-t), torus((P-V(0,1.762,-.158))@rot(70,0,0), (0,0,0), .027,.012))
    if kind in ('zombie_a', 'zombiew_b'):
        a = AK; q = Q*V(1,0,1); G['rubbersole'] = smax(su(.03, cone(q, (a[0],0,-.052), (a[0]+.004,0,.02), .049,.044), cone(q, (a[0]+.004,0,.02), (a[0]+.012,0,.122), .044,.05)), np.abs(t-.016)-.016, .006)
    else: s = sole(Q); G['sole'] = np.where(right, 1., s) if kind == 'zombie_office' else s
    return G

def lettering(text, h=96):
    from PIL import Image, ImageDraw, ImageFont; f = ImageFont.truetype('Anton.ttf', h); b = f.getbbox(text); im = Image.new('L', (b[2]-b[0]+8, b[3]-b[1]+8)); ImageDraw.Draw(im).text((4-b[0],4-b[1]), text, 255, font=f); return np.asarray(im)/255.
_text = {}
def print_on(c, p, text, at, w, h, side, color):
    """服の前 (side=1) か背中 (-1) に文字を書く。"""
    a = _text.setdefault(text, lettering(text)); u = -side*(p[:,0]-at[0])/w+.5; v = (at[1]-p[:,1])/h+.5; m = (u > 0) & (u < 1) & (v > 0) & (v < 1) & (p[:,2]*side > 0); k = np.zeros(len(p), F); k[m] = a[(v[m]*a.shape[0]).astype(int), (u[m]*a.shape[1]).astype(int)]; return c+(C(*color)-c)*k[:,None]
def pattern(k, p, n, c):
    """部品ごとの模様。p: 場所、n: 面の向き、c: 塗ってある色。"""
    t = p[:,1]
    if k == 'trim':     # 反射材: 黄緑の帯のまん中に、銀の線
        q = mir(p); s1 = (q-V(*EL))@AD; d = np.where(q[:,0] > .2, np.abs(s1-.135), np.minimum(np.minimum(np.abs(t-.915), np.abs(t-1.215)), np.abs(t-.33))); return np.where((d < .0105)[:,None], C(214,216,212), c)
    if k == 'vest': return print_on(print_on(c, p, 'POLICE', (0,1.315), .215, .066, -1, (226,226,220)), p, 'POLICE', (.055,1.235), .105, .034, 1, (226,226,220))
    if k == 'tee': return np.where((np.sin((t+.01*np.sin(p[:,0]*14))*2*np.pi/.056) > .1)[:,None], c, C(188,70,72) if c[:,0].mean() > c[:,2].mean()*1.02 and c.mean() > .7 else c*.62)
    if k == 'suit': return c*(1+.10*(np.abs((p[:,0]*1.0) % .022-.011) < .0016))[:,None]
    if k == 'tie': return np.where((np.sin((t+p[:,0]*.9)*2*np.pi/.034) > .45)[:,None], c*.45+C(230,214,170)*.55, c)
    if k == 'shield': return np.where((np.hypot(p[:,0], (t-1.79)*1.) < .017)[:,None], C(236,214,140), c)
    return c
