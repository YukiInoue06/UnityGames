"""小物・家具・車などの全モデルを1枚の画像に並べ、色・つや・凹凸を描く。 atlas.py uv | paint i n | ao | pack"""
import sys, math, time, numpy as np
import layout as L, soft, parts; from parts import paint_parts, noise, fbm, ss, V, F
from geo import rot
SZ = 2880; CAM = np.array([-.5417,.6428,-.5417]); mode = sys.argv[1] if __name__ == '__main__' else ''; t0 = time.time(); nrm = lambda v: v/np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
FAC = {'HouseTrim': .75, 'HouseTrimC': .7, 'HouseTrimF': .7, 'StoreTrim': .7, 'SchoolTrim': .6, 'WarehouseTrim': .6, 'MarketTrim': .6, 'ContainerR': .42, 'ContainerB': .42, 'Bus': .5, 'Tent': .6, 'TentB': .6, 'RugBedroom': .6, 'RugDining': .6, 'EdgeLine': .8, 'CrateA': .9, 'CrateB': .9}
def models():
    out = []
    for n, (me, mt) in L.MESH.items():
        if mt not in ('Palette','Soft'): continue
        if mt == 'Soft': d = np.load(f'soft_{me}.npz'); p, nn, t = d['P'].astype(float), d['N'].astype(float), d['T']; a = np.zeros((len(p),4)); a[:,0] = -1
        else: p, nn, _, t = me.arrays(); a = np.concatenate(me.at); assert a[:,0].min() >= 0, n
        out.append(dict(name=n, soft=me if mt == 'Soft' else None, P=p, N=nn, T=np.asarray(t), A=a, inst=[o for o in L.OBJ if o['mesh'] == n]))
    return out
def facevis(m):
    n = nrm(m['N'][m['T']].mean(1)); v = np.full(len(n), -1.)
    for o in m['inst']: v = np.maximum(v, n@rot(o.get('rx',0), o['ry'], 0).T@CAM)
    return v
def raster(U, size):
    """面ごとに画像の点を塗り、面の番号と重みを返す。"""
    I = np.full((size,size), -1, 'i4'); B = np.zeros((size,size,3), F); q = U*size-.5
    for i, t in enumerate(q):
        x0, y0 = np.maximum(np.floor(t.min(0)).astype(int), 0); x1, y1 = np.minimum(np.ceil(t.max(0)).astype(int), size-1); (ax,ay),(bx,by),(cx,cy) = t; d = (bx-ax)*(cy-ay)-(cx-ax)*(by-ay)
        if abs(d) < 1e-9 or x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0,x1+1), np.arange(y0,y1+1)); b = ((X-ax)*(cy-ay)-(cx-ax)*(Y-ay))/d; c = ((bx-ax)*(Y-ay)-(X-ax)*(by-ay))/d; a = 1-b-c; e = -.02; m = (a >= e)&(b >= e)&(c >= e); I[Y[m],X[m]] = i; B[Y[m],X[m]] = np.stack([a[m],b[m],c[m]], 1)
    return I, B
if mode == 'uv':
    import bpy; from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    M = models(); WP, WT, off, cor, f = [], [], 0, 0, []
    for m in M:
        k = np.c_[np.round(m['P'], 5), m['A'][:,0]]; q, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.ravel(); WP.append(q[:,:3]); WT.append(inv[m['T']]+off); off += len(q); f.append(np.where(facevis(m) > -.12, 1, .22)*FAC.get(m['name'], 1.))
    WP, WT, f = np.concatenate(WP), np.concatenate(WT), np.concatenate(f); bpy.ops.wm.read_factory_settings(use_empty=True); me = bpy.data.meshes.new('m'); me.vertices.add(len(WP)); me.vertices.foreach_set('co', WP[:,[0,2,1]].ravel()); me.loops.add(WT.size); me.loops.foreach_set('vertex_index', WT[:,::-1].ravel().astype('i4')); me.polygons.add(len(WT)); me.polygons.foreach_set('loop_start', np.arange(0, WT.size, 3, dtype='i4')); me.update(calc_edges=True); o = bpy.data.objects.new('m', me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); assert len(me.polygons) == len(WT)
    me.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')
    g = lambda: (lambda z: (me.uv_layers['uv'].data.foreach_get('uv', z), z.reshape(-1,3,2)[:,::-1].astype(float))[1])(np.empty(WT.size*2, 'f4')); u = g(); k = np.c_[WT.ravel(), np.round(u.reshape(-1,2), 5)]; _, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.ravel().reshape(-1,3); nv = inv.max()+1; ni, cc = connected_components(coo_matrix((np.ones(len(inv)*2), (np.r_[inv[:,0],inv[:,1]], np.r_[inv[:,1],inv[:,2]])), shape=(nv,nv)), directed=False); isl = cc[inv[:,0]]
    c2 = lambda a, b: a[:,0]*b[:,1]-a[:,1]*b[:,0]; ua = np.abs(c2(u[:,1]-u[:,0], u[:,2]-u[:,0]))/2; wa = np.linalg.norm(np.cross(WP[WT[:,1]]-WP[WT[:,0]], WP[WT[:,2]]-WP[WT[:,0]]), axis=1)/2; A = np.bincount(isl, ua, ni); W = np.bincount(isl, wa, ni); fm = np.bincount(isl, wa*f, ni)/np.maximum(W, 1e-12); sc = np.sqrt(W/np.maximum(A, 1e-12))*fm*.03; ce = np.stack([np.bincount(isl, u[...,i].mean(1), ni)/np.maximum(np.bincount(isl, minlength=ni), 1) for i in (0,1)], 1)
    u = (u-ce[isl][:,None])*sc[isl][:,None,None]+.5; me.uv_layers['uv'].data.foreach_set('uv', u[:,::-1].ravel().astype('f4')); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.context.scene.tool_settings.use_uv_select_sync = True; bpy.ops.uv.pack_islands(rotate=True, rotate_method='CARDINAL', scale=True, margin_method='FRACTION', margin=.001, shape_method='AABB'); bpy.ops.object.mode_set(mode='OBJECT'); u = g(); ua = np.abs(c2(u[:,1]-u[:,0], u[:,2]-u[:,0]))/2; print('tris', len(WT), 'islands', ni, 'fill %.2f' % ua.sum(), 'texel/m %.0f' % (np.median(np.sqrt(ua/np.maximum(wa, 1e-12))[(f == 1) & (wa > 1e-4)])*SZ), u.min(), u.max(), f'{time.time()-t0:.0f}s')
    s = 0; out = {}; TT = []
    for m in M:                      # 頂点を UV の境目で分け、接線を付ける
        T = m['T']; uu = u[s:s+len(T)]; s += len(T); P = m['P'][T]; e1, e2, d1, d2 = P[:,1]-P[:,0], P[:,2]-P[:,0], uu[:,1]-uu[:,0], uu[:,2]-uu[:,0]; r = c2(d1, d2); r = np.where(np.abs(r) < 1e-14, 1e-14, r); tu = (e1*d2[:,1:]-e2*d1[:,1:])/r[:,None]; tv = (e2*d1[:,:1]-e1*d2[:,:1])/r[:,None]; w = np.sign(np.einsum('ij,ij->i', np.cross(m['N'][T].mean(1), tu), tv)); w[w == 0] = 1; ar = np.linalg.norm(np.cross(e1, e2), axis=1)
        k = np.c_[T.ravel(), np.round(uu.reshape(-1,2), 6), np.repeat(w, 3)]; q, fi, inv = np.unique(k, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); X = np.stack([np.bincount(inv, np.repeat(nrm(tu)[:,i]*ar, 3), len(q)) for i in range(3)], 1); vi = q[:,0].astype(int); N = nrm(m['N'][vi]); X = X-N*(X*N).sum(1)[:,None]; bad = np.linalg.norm(X, axis=1) < 1e-12; X[bad] = np.cross(N[bad], [.3,.5,.81]); X = nrm(X); n = m['name']; out |= {n+'/P': m['P'][vi], n+'/N': N, n+'/U': q[:,1:3], n+'/X': np.c_[X, q[:,3]], n+'/T': inv.reshape(-1,3), n+'/A': m['A'][vi]}; TT.append(len(T))
    np.savez('atlas.npz', names=[m['name'] for m in M], soft=[m['soft'] or '' for m in M], cnt=TT, **out); U = np.concatenate([out[m['name']+'/U'][out[m['name']+'/T']] for m in M]); I, B = raster(U, SZ); np.savez('texels.npz', I=I, B=B); print('covered %.2f' % (I >= 0).mean(), f'{time.time()-t0:.0f}s')
elif mode == 'paint':
    me, nj = int(sys.argv[2]), int(sys.argv[3]); models(); d = np.load('atlas.npz'); q = np.load('texels.npz'); I, B = q['I'], q['B']; st = np.r_[0, np.cumsum(d['cnt'])]; res = []
    order = np.argsort(-np.array([((I >= a) & (I < b)).sum()*(8 if s else 1) for a, b, s in zip(st, st[1:], d['soft'])]))
    for j in order[me::nj]:
        n, sf = str(d['names'][j]), str(d['soft'][j]); ys, xs = np.nonzero((I >= st[j]) & (I < st[j+1])); t = d[n+'/T'][I[ys,xs]-st[j]]; b = B[ys,xs][...,None]; g = lambda k: (d[n+'/'+k][t]*b).sum(1); P, N, X, A = g('P').astype(F), nrm(g('N')), g('X'), g('A'); w = d[n+'/X'][t[:,0],3]; X = nrm(X[:,:3]-N*(X[:,:3]*N).sum(1)[:,None]); Bt = np.cross(N, X)*w[:,None]
        if sf:
            gi, K = soft.groups(sf, P); D = np.stack([soft.dist(sf, P+V(*(.004*(i == a) for a in range(3))))-soft.dist(sf, P-V(*(.004*(i == a) for a in range(3)))) for i in range(3)], 1); D = nrm(D); bad = (D*N).sum(1) < .25; D[bad] = N[bad]; col, gl = soft.soft_paint(sf, P, D.astype(F), gi, K); ht = np.zeros(len(P), F)
        else: col, gl, ht, D = paint_parts(P, N.astype(F), A[:,1:].astype(F), d[n+'/A'][t[:,0],0].astype(int), 0.); D = nrm(D)
        H = np.full((SZ,SZ), np.nan, F); H[ys,xs] = ht; Pm = np.full((SZ,SZ,3), np.nan, F); Pm[ys,xs] = P
        def dif(ax):
            a = np.roll(H, -1, ax)-np.roll(H, 1, ax); p = np.roll(Pm, -1, ax)-np.roll(Pm, 1, ax); a, p = a[ys,xs], p[ys,xs]; l2 = (p*p).sum(1); ok = np.isfinite(a) & np.isfinite(l2) & (l2 > 1e-9) & (l2 < 1e-2); r = np.zeros_like(p); r[ok] = (a[ok]/l2[ok])[:,None]*p[ok]; return r
        D = nrm(D-1.0*(dif(0)+dif(1))); ts = np.stack([(D*X).sum(1), (D*Bt).sum(1), np.maximum((D*N).sum(1), .15)], 1); res.append((ys*SZ+xs, np.c_[col, gl].astype(F), nrm(ts).astype(F))); print(n, len(ys), f'{time.time()-t0:.0f}s', flush=True)
    np.savez(f'paint{me}.npz', i=np.concatenate([r[0] for r in res]), c=np.concatenate([r[1] for r in res]), n=np.concatenate([r[2] for r in res]))
elif mode == 'ao':
    import bpy; d = np.load('atlas.npz'); P, N, U, T = [], [], [], []; k = 0
    for j, n in enumerate(d['names']): p = d[n+'/P']; P.append(p+[(j % 7)*14, 0, (j//7)*14]); N.append(d[n+'/N']); U.append(d[n+'/U']); T.append(d[n+'/T']+k); k += len(p)
    P, N, U, T = map(np.concatenate, (P, N, U, T)); bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; me = bpy.data.meshes.new('m'); T = T[:,::-1]; me.vertices.add(len(P)); me.vertices.foreach_set('co', P[:,[0,2,1]].ravel()); me.loops.add(T.size); me.loops.foreach_set('vertex_index', T.ravel().astype('i4')); me.polygons.add(len(T)); me.polygons.foreach_set('loop_start', np.arange(0, T.size, 3, dtype='i4')); me.update(calc_edges=True); me.shade_smooth(); me.normals_split_custom_set_from_vertices(N[:,[0,2,1]]); me.uv_layers.new(name='uv').data.foreach_set('uv', U[T].ravel().astype('f4')); o = bpy.data.objects.new('m', me); s.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    M = bpy.data.materials.new('m'); M.use_nodes = True; im = bpy.data.images.new('ao', SZ, SZ, is_data=True, float_buffer=True); x = M.node_tree.nodes.new('ShaderNodeTexImage'); x.image = im; M.node_tree.nodes.active = x; me.materials.append(M); s.render.engine = 'CYCLES'; w = bpy.data.worlds.new('w'); s.world = w; w.light_settings.distance = .45; s.cycles.samples = 20; s.render.bake.margin = 6; bpy.ops.object.bake(type='AO'); a = np.empty(SZ*SZ*4, 'f4'); im.pixels.foreach_get(a); np.save('atlas_ao.npy', a.reshape(SZ,SZ,4)[...,0]); print('ao', f'{time.time()-t0:.0f}s')
elif mode == 'pack':
    from PIL import Image; from scipy.ndimage import distance_transform_edt, gaussian_filter; C = np.zeros((SZ*SZ,4), F); Nn = np.zeros((SZ*SZ,3), F); Nn[:,2] = 1; m = np.zeros(SZ*SZ, bool)
    for i in range(4): q = np.load(f'paint{i}.npz'); C[q['i']] = q['c']; Nn[q['i']] = q['n']; m[q['i']] = True
    C, Nn, m = C.reshape(SZ,SZ,4), Nn.reshape(SZ,SZ,3), m.reshape(SZ,SZ); ao = np.load('atlas_ao.npy'); k = gaussian_filter(m.astype(F), 1.1); ao = gaussian_filter(np.where(m, ao, 0), 1.1)/np.maximum(k, 1e-3); ao = np.clip(ao*1.08, 0, 1); C[...,:3] *= (.30+.70*ao)[...,None]
    ix = distance_transform_edt(~m, return_distances=False, return_indices=True); C, Nn = C[ix[0],ix[1]], Nn[ix[0],ix[1]]; sv = lambda a, p: Image.fromarray((np.clip(a, 0, 1)*255+.5).astype('u1')[::-1]).save(p, optimize=True); sv(C, 'Props.png'); sv(Nn*.5+.5, 'PropsN.png'); Image.open('Props.png').convert('RGB').resize((1400,1400)).save('atlas_view.png'); print('pack', f'{time.time()-t0:.0f}s')
