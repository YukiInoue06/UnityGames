"""丸みのある物 (車・ソファ・ベッド・岩・ゴミ袋) を距離関数で彫り、軽いモデルにする。"""
import sys, math, numpy as np
from sdf import *; from parts import RGB, RUST, RUST2, DUST, lerp
mx = np.maximum; mn = np.minimum
def ip(x, xs, ys): return np.interp(x, xs, ys).astype(F)
def cylx(P, c, r, h): q = P-V(*c); return smax(np.hypot(q[:,1], q[:,2])-r, np.abs(q[:,0])-h/2, .02)
def car(P, wreck=False):
    x, y, z = np.abs(P[:,0]), P[:,1], P[:,2]; Q = np.stack([x,y,z], 1); G = {}
    dent = (.05*np.exp(-ln((P-V(.62,.72,2.0))/V(.35,.3,.35))**2)+.035*np.exp(-ln((P-V(-.9,.6,-.6))/V(.2,.22,.45))**2)+.03*np.exp(-ln((P-V(.2,.95,1.3))/V(.4,.15,.3))**2))*(1+.5*noise(P, 7, 2)) if wreck else 0
    top = ip(z, [-2.3,-2.12,-1.9,-1.2,.7,1.5,1.95,2.18,2.3], [.80,.90,.945,.965,.985,.945,.87,.76,.62]); hw = .875-.085*np.abs(z/2.2)**4-.10*np.clip(np.abs(y-.62)-.05, 0, 1)**1.4-.02*ss(.7,.72,y)*0; shl = .012*np.exp(-((y-.80)/.02)**2)
    b = smax(smax(x-hw+shl*0, y-top+.035*(x/.8)**2*1.2, .1), smax(np.abs(z)-2.17+.13*(x/.85)**3+.05*np.abs(y-.55), .24-y, .06), .11)
    fz = .98-(y-.95)*1.35; rz = -1.62+(y-.95)*1.0; sx = .735-(y-.95)*.34; c = smax(smax(smax(z-fz, rz-z, .06), .80-y, .02), smax(x-sx, y-1.45+.05*(x/.6)**2+.03*(z+.35)**2, .10), .07); body = smin(b, c, .05)
    arch = mn(cylx(Q, (.86,.33,1.36), .385, .62), cylx(Q, (.86,.33,-1.33), .385, .62)); fl = mn(np.abs(np.hypot(y-.33, z-1.36)-.40), np.abs(np.hypot(y-.33, z+1.33)-.40)); body = body-.012*np.exp(-(fl/.02)**2)*(y > .3)*(x > .7)
    line = lambda a, w=.006: np.exp(-(a/w)**2); seams = (line(z-.62)*(y < .97)+line(z+.42)+line(z+1.22-.28*np.clip(.97-y, 0, .5))*(y < .97))*(x > .6)*(y > .32)*(y < 1.40)+line(z-1.02)*(y > .8)*(x < .74)*(np.abs(z) < 2)+line(x-.74)*(z > 1.02)*(z < 2.05)*(y > .75)+(line(z+1.66)*(x < .70)+line(x-.70)*(z < -1.66)*(z > -2.1))*(y > .75)+line(y-.36)*(x > .6)*.7
    body = smax(body, -arch, .015)+.007*np.clip(seams, 0, 1)+dent; G['paint'] = body
    win = mx(mx(x-1, .985-y), y-1.385); side = mx(mx(z-(fz-.13), rz+.16-z), mx(.56-x, np.minimum(np.abs(z+.42)-9, 0)+.045-np.abs(z+.42))); fr = mx(x-sx+.10, np.abs(z-fz)-.09); re = mx(x-sx+.10, np.abs(z-rz)-.09); G['glass'] = mx(body-.0025, mx(win, mn(side, mn(fr, re))))
    G['tire'] = mn(cylx(Q, (.775,.325,1.36), .325, .2), cylx(Q, (.775,.325,-1.33), .325, .2))+.006*(np.cos(np.arctan2(y-.325, z-np.where(z > 0, 1.36, -1.33))*46) > .3)*(np.abs(x-.775) > .03)*(np.hypot(y-.325, z-np.where(z > 0, 1.36, -1.33)) > .29)
    rr = np.hypot(y-.325, z-np.where(z > 0, 1.36, -1.33)); an = np.arctan2(y-.325, z-np.where(z > 0, 1.36, -1.33)); G['rim'] = mx(rr-.215, np.abs(x-.79)-.095+.02*ss(.05,.18,rr)*(rr < .19)+.02*(np.cos(an*8) > .2)*(rr > .08)*(rr < .17))
    G['bumper'] = mn(rbox(Q, (0,.44,2.13), (1.62,.15,.17), .05), rbox(Q, (0,.47,-2.15), (1.62,.15,.17), .05)); G['trim'] = mn(mn(rbox(Q, (0,.64,2.13), (.86,.11,.12), .02)+.006*(np.sin(y*170) > 0), rbox(Q, (.905,1.0,.60), (.17,.11,.08), .03)), mn(rbox(Q, (.835,.80,-.27), (.05,.025,.13), .01), rbox(Q, (.86,.56,.05), (.05,.045,1.9), .02)))
    G['trim'] = mn(G['trim'], mx(rbox(P, (0,.47,2.225), (.44,.11,.02), .005), -1)); G['lampf'] = rbox(Q, (.60,.66,2.095), (.30,.13,.12), .035); G['lampb'] = rbox(Q, (.63,.76,-2.115), (.32,.12,.09), .03); G['plate'] = mn(rbox(P, (0,.475,2.235), (.40,.09,.012), .004), rbox(P, (0,.70,-2.17), (.40,.10,.03), .004)); return {k: v.astype(F) for k, v in G.items()}
def car_paint(P, N, g, K, c, wreck=False):
    n = len(P); col = np.zeros((n,3), F); gl = np.full(n, .2, F); big, mid = fbm(P, 2.2, 3, 3), fbm(P, 11, 4, 5); y = P[:,1]; k = np.array(K)[g]; low = ss(.75,.25,y); A = lambda s: k == s; ru = ss(.36,.52, fbm(P, V(5,4,5), 5, 14)*(1.05 if wreck else .8)+.30*low*(1.4 if wreck else 1)+.08*wreck)
    C = np.tile(c, (n,1))*(1+.10*big+.05*mid)[:,None]; C = lerp(C, V(.62,.60,.56), np.clip(N[:,1], 0, 1)*.25*(.6+big)); C = lerp(C, DUST, np.clip(low*.8*(.55+mid), 0, .75)+.20*np.clip(N[:,1], 0, 1)*(.5+mid)); st = np.clip(noise(P, V(26,2.2,26), 6)*1.7-.9, 0, .5)*(np.abs(N[:,1]) < .6); C = lerp(C, RUST2, st*.7); C = lerp(C, (RUST*(1+.4*fbm(P, 30, 2, 8))[:,None]).astype(F), ru); m = A('paint'); col[m] = C[m]; gl[m] = np.where(ru > .4, .08, .72-.35*low)[m]
    m = A('glass'); C = lerp(np.tile(V(.075,.10,.12), (n,1)), V(.20,.26,.29), .5+.5*np.sin(P[:,0]*3+P[:,1]*5+P[:,2]*2)); C = lerp(C, V(.40,.37,.31), np.clip(mid*.8+.05, 0, .5)); gg = np.full(n, .92, F)
    if wreck: q = P-V(-.22,1.2,.62); r = ln(q); a = np.arctan2(q[:,0], q[:,1]+1e-6); cr = mx((np.abs(noise(np.stack([a*4.4+noise(P, 9, 3)*.3, r*0, r*0], 1), 1., 9)) < .05)*(r < .55), (np.abs(np.sin(r*46+noise(P, 8, 7)*2)) < .10)*(r < .30)); C = lerp(C, V(.62,.68,.68), cr*.85*(P[:,2] > .3)); C = lerp(C, V(.02,.02,.02), ss(.06,.03,r))
    col[m] = C[m]; gl[m] = gg[m]
    for s, c2, q in (('tire', V(.055,.053,.05), .15), ('rim', V(.42,.43,.43), .55), ('bumper', V(.30,.31,.32) if wreck else V(.40,.41,.42), .45), ('trim', V(.05,.05,.055), .3), ('lampf', V(.80,.78,.66), .9), ('lampb', V(.46,.05,.04), .85), ('plate', V(.72,.70,.60), .4)): m = A(s); C = np.tile(c2, (n,1))*(1+.18*mid+.1*big)[:,None]; C = lerp(C, DUST*.8, np.clip(low*.55*(.5+mid), 0, .6)); C = lerp(C, RUST, ss(.5,.7,fbm(P, 9, 3, 15)*1.3+.2*low)*(s in ('rim','bumper'))*.8); col[m] = C[m]; gl[m] = q
    m = A('plate'); col[m] = np.where(((np.sin(P[m,0]*115) > -.2) & (np.abs(P[m,1]-np.where(P[m,2] > 0, .475, .70)) < .024) & (np.abs(P[m,0]) < .165))[:,None], V(.12,.16,.28), col[m]); ug = (y < .3) & (N[:,1] < -.5); col[ug] *= .3; return col, gl
def cushion(P, c, s, r=.06, puff=.02, seed=0, R=None):
    q = P-V(*c); q = q if R is None else q@R; h = V(*s)/2; e = np.clip(1-(q/h)**2, 0, 1); bulge = puff*np.sqrt(np.sort(e, 1)[:,0]*np.sort(e, 1)[:,1]+1e-6); return rbox(q, (0,0,0), s, r)-bulge*.0-puff*np.clip(np.partition(e, 1, axis=1)[:,1], 0, 1)*.8-.005*ridge(noise(q, V(9,9,9), seed))*np.exp(-np.abs(np.min(h-np.abs(q), 1))/.08)
def sofa(P):
    Q = mir(P); G = {}; b = rbox(Q, (0,.25,.0), (1.84,.30,.84), .05); b = su(.03, b, rbox(Q, (0,.58,.32), (1.84,.56,.24), .10)); arm = smin(rbox(Q, (.85,.40,-.01), (.22,.36,.86), .06), cone(Q, (.86,.58,-.42), (.86,.58,.36), .115,.115), .03); G['frame'] = smin(b, arm, .02)-.003*ridge(noise(P, V(8,14,8), 3)); G['cushion'] = mn(cushion(P, (-.375,.485,-.10), (.74,.17,.64), .055, .03, 5), cushion(P, (.375,.48,-.10), (.74,.17,.64), .055, .025, 6)); R = rot(-13); G['back'] = mn(cushion(P, (-.375,.745,.175), (.72,.40,.15), .06, .045, 7, R), cushion(P, (.37,.735,.175), (.72,.40,.15), .06, .04, 8, R)); G['pillow'] = cushion(P, (-.50,.725,.0), (.38,.38,.09), .045, .055, 9, rot(-24,16,9)); G['leg'] = rbox(Q, (.82,.05,-.33), (.07,.12,.07), .01); return {k: v.astype(F) for k, v in G.items()}
def bed(P):
    Q = mir(P); G = {}; G['wood'] = mn(mn(rbox(Q, (0,.22,-.02), (1.52,.20,2.06), .02), smin(rbox(Q, (0,.52,1.04), (1.54,.86,.07), .025), rbox(Q, (0,.95,1.04), (1.58,.06,.11), .025), .01)), mn(rbox(Q, (.70,.10,-.98), (.09,.22,.09), .015), rbox(Q, (0,.30,-1.04), (1.54,.32,.06), .02))); G['sheet'] = cushion(P, (0,.42,.0), (1.45,.22,1.98), .06, .015, 3)-.004*ridge(noise(P, V(7,7,16), 4))
    w = noise(P, V(1.6,2,2.6), 11); f = ridge(noise(P+.05*w[:,None], V(4,4,9), 12)); hang = .30+.05*noise(P, V(3,0,3), 13); bl = smax(rbox(P, (0,.44,-.36), (1.56,.27,1.42), .07)-.012*f-.012*w, hang-P[:,1], .012); bl = smax(bl, P[:,2]-.26-.10*noise(P, V(2,0,2), 14), .02); G['blanket'] = bl; fold = smax(rbox(P, (0,.565,.24), (1.50,.05,.30), .024)-.006*f-.01*w, np.abs(P[:,2]-.24-.10*noise(P, V(2,0,2), 14))-.10, .02); G['fold'] = fold
    G['pillow'] = mn(cushion(P, (-.35,.585,.74), (.60,.10,.38), .045, .06, 5, rot(-9,-5,0)), cushion(P, (.36,.58,.72), (.60,.10,.38), .045, .055, 6, rot(-7,8,0))); return {k: v.astype(F) for k, v in G.items()}
def rock(P, s=0): q = P/V(1.2,.8,1.); d = (ln(q-V(0,.16,0))-.29)*.85; d = mn(d, (ln(P-V(.33,.03,.08))-.13)*.9); d = d-.07*fbm(P, 3.2, 2, 4+s*7)-.018*fbm(P, 11, 3, 9+s*5); return {'rock': d.astype(F)}
def bag(P): a = np.arctan2(P[:,0], P[:,2]); y = P[:,1]; r = ln((P-V(0,.2,0))/V(1.02,.86,.95)); d = (r-.27)-.02*fbm(P, 6, 3, 3)-.010*ridge(noise(np.stack([np.cos(a)*2.2, y*3, np.sin(a)*2.2], 1), 1., 5))*1.6; nk = cone(P, (0,.36,0), (.02,.50,0), .055,.035)-.008*np.cos(a*9); fl = smax(cone(P, (.02,.49,0), (.03,.57,.01), .03,.085)-.012*np.cos(a*7), y-.565, .01); return {'bag': su(.05, d, smin(nk, fl, .02)).astype(F)}
def cloth(P, c, seed=0, dirt=.5, sc=1.): M, B = fbm(P, 13, 3, seed+2), fbm(P, 3, 3, seed+1); C = np.tile(c, (len(P),1))*(1+.10*M+.12*B+.07*noise(P, 90, 3))[:,None]; return lerp(C, V(.30,.24,.17), np.clip((M+B*.6)*dirt-.08, 0, .55))
def soft_paint(name, P, N, g, K):
    k = np.array(K)[g]; col = np.zeros((len(P),3), F); gl = np.full(len(P), .06, F); M = fbm(P, 12, 3, 2)
    if name.startswith('Car'): return car_paint(P, N, g, K, V(.44,.14,.10) if name == 'Car' else V(.24,.34,.42), name != 'Car')
    if name == 'Sofa': cc = {'frame': V(.30,.36,.31), 'cushion': V(.38,.44,.38), 'back': V(.37,.43,.37), 'pillow': V(.52,.23,.17), 'leg': V(.18,.12,.08)}
    if name == 'Bed': cc = {'sheet': V(.70,.68,.62), 'blanket': V(.42,.18,.17), 'fold': V(.66,.64,.58), 'pillow': V(.76,.75,.70)}
    if name in ('Sofa','Bed'):
        for a, c in cc.items(): m = k == a; col[m] = cloth(P[m], c, 1, .8)
        if name == 'Sofa': st = ln((P-V(.35,.57,-.12))*V(1,.6,1))+.05*M; m = (k == 'cushion'); col[m] = lerp(col[m], V(.22,.07,.05), ss(.17,.12,st)[m]*.75)
        else:
            m = k == 'wood'; q = P[m]; w = noise(q, V(2.5,26,30), 5); col[m] = V(.36,.23,.14)*(1+.3*w+.12*noise(q, V(8,60,60), 6))[:,None]; gl[m] = .2; m = k == 'blanket'; pl = (np.abs(np.sin(P[m,0]*13)) < .10) | (np.abs(np.sin(P[m,2]*13)) < .10); col[m] = lerp(col[m], V(.62,.50,.36), pl*.35)
        return np.clip(col, 0, 1), gl
    if name.startswith('Rock'): C = np.tile(V(.40,.39,.36), (len(P),1))*(1+.22*M+.2*fbm(P, 4, 3, 7)+.08*noise(P, 70, 1))[:,None]; C = lerp(C, V(.26,.31,.15), ss(.0,.35,fbm(P, 7, 3, 21)+.55*np.clip(N[:,1], 0, 1)-.28)*.75); C = lerp(C, V(.16,.14,.10), ss(.12,.0,P[:,1])*.6); return np.clip(C, 0, 1), gl+.06
    C = np.tile(V(.035,.036,.04), (len(P),1))*(1+.3*M)[:,None]; return lerp(C, DUST, np.clip(M*.5-.05, 0, .3)), np.full(len(P), .75, F)
SOFT = {'Car': (lambda P: car(P), (-1.05,.0,-2.35), (1.05,1.55,2.35), .013, 3600), 'CarWreck': (lambda P: car(P, True), (-1.05,.0,-2.35), (1.05,1.55,2.35), .013, 3800), 'Sofa': (sofa, (-1.05,-.02,-.55), (1.05,1.1,.55), .009, 1500), 'Bed': (bed, (-.9,-.02,-1.2), (.9,1.1,1.2), .010, 1900), 'Rock1': (lambda P: rock(P, 0), (-.6,-.2,-.6), (.7,.7,.6), .012, 260), 'Rock2': (lambda P: rock(P, 1), (-.6,-.2,-.6), (.7,.7,.6), .012, 260), 'TrashBag': (bag, (-.45,-.1,-.45), (.45,.7,.45), .009, 420)}
BLEND = {'Bed': .035, 'Sofa': .012}
def blend(name, P):
    G = list(SOFT[name][0](P).values()); d = G[0]
    for g in G[1:]: d = smin(d, g, BLEND[name]) if name in BLEND else mn(d, g)
    return d
def groups(name, P, chunk=400000):
    out = []; K = None
    for s in range(0, len(P), chunk): G = SOFT[name][0](P[s:s+chunk]); K = list(G); out.append(np.argmin(np.stack(list(G.values())), 0))
    return np.concatenate(out), K
def dist(name, P, chunk=400000): return np.concatenate([blend(name, P[s:s+chunk]) for s in range(0, len(P), chunk)])
if __name__ == '__main__':
    import bpy, time
    for name in sys.argv[1:]:
        t0 = time.time(); fn, lo, hi, h, tris = SOFT[name]; lo = tuple(q-e for q, e in zip(lo, (.00371,.00213,.00437))); v, f, n = sculpt((lambda P: {'a': blend(name, P)}) if name in BLEND else fn, lo, hi, h)
        from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
        _, cc = connected_components(coo_matrix((np.ones(len(f)*2), (np.r_[f[:,0],f[:,1]], np.r_[f[:,1],f[:,2]])), shape=(len(v),)*2), directed=False); vol = np.bincount(cc[f[:,0]], np.einsum('ij,ij->i', v[f[:,0]], np.cross(v[f[:,1]], v[f[:,2]]))/6); ok = vol*np.sign(vol[np.argmax(np.abs(vol))]) > 1e-5; keep = ok[cc]; ix = np.cumsum(keep)-1; f = ix[f[keep[f[:,0]]]]; v = v[keep]
        bpy.ops.wm.read_factory_settings(use_empty=True); m = bpy.data.meshes.new('m'); m.from_pydata(v.tolist(), [], f.tolist()); o = bpy.data.objects.new('m', m); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; wd = o.modifiers.new('w','WELD'); wd.merge_threshold = h*.08; bpy.ops.object.modifier_apply(modifier='w'); md = o.modifiers.new('d','DECIMATE'); md.ratio = tris/len(f); bpy.ops.object.modifier_apply(modifier='d'); p = np.empty(len(m.vertices)*3, 'f4'); m.vertices.foreach_get('co', p); m.calc_loop_triangles(); t = np.empty(len(m.loop_triangles)*3, 'i4'); m.loop_triangles.foreach_get('vertices', t); p = p.reshape(-1,3); e = h*.7; g = np.stack([dist(name, p+V(*(e*(i == a) for a in range(3))))-dist(name, p-V(*(e*(i == a) for a in range(3)))) for i in range(3)], 1); np.savez(f'soft_{name}.npz', P=p, T=t.reshape(-1,3), N=g/mx(ln(g)[:,None], 1e-9)); q = p[t.reshape(-1,3)].mean(1); print(name, len(f), '->', len(m.loop_triangles), 'ずれ %.4f 最大 %.3f' % (np.abs(dist(name, q)).mean(), np.abs(dist(name, q)).max()), f'{time.time()-t0:.0f}s', flush=True)
