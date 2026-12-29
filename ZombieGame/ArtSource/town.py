"""町全体を1つに組み立て、光を焼き付ける。 town.py build | bake ground|props sky|bounce | pack"""
import os, sys, math, time, numpy as np
mode = sys.argv[1]; t0 = time.time(); W2 = 52.; GS, PS = 2048, 2048; TEX = os.path.join(os.getcwd(), 'tiles', ''); HERE = os.path.join(os.getcwd(), '')
CAM = np.array([-.5417,.6428,-.5417]); SUN = np.array([.3596,.6428,-.6764]); nrm = lambda v: v/np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); FLAT = ('Grass','Asphalt','Concrete','WoodFloor','StoreFloor','Decals'); from layout import tile
if mode == 'build':
    import layout as L, leaf; from geo import rot; from sdf import noise, V
    d = np.load('atlas.npz'); parts = []       # (材質, 物の番号, P,N,U,X,T)
    for k, o in enumerate(L.OBJ):
        if not o['mesh']: continue
        n = o['mesh']; mt = L.MESH[n][1]; R = rot(o.get('rx',0), o['ry'], 0); s = o['scale']
        if mt in ('Palette','Soft'): P, N, U, X, T = (d[f'{n}/{c}'] for c in 'PNUXT'); X = np.c_[X[:,:3]@R.T, X[:,3]]; mt = 'Props'
        else: P, N, U, T = L.MESH[n][0].arrays(); X = np.zeros((len(P),4)); T = np.asarray(T)
        parts.append((mt, P*s@R.T+np.array(o['pos']), np.asarray(N)@R.T, np.asarray(U), X, T))
    KIND = {'Tree1': leaf.tree(1), 'Tree2': leaf.tree(2, 4.6, 1.9), 'Tree3': leaf.tree(3, 4.8, 1.95, ('leafC','leafC','leafA')), 'Pine1': leaf.pine(1), 'Pine2': leaf.pine(2, 6.8), 'Bush1': leaf.bush(1), 'Bush2': leaf.bush(2, .7)}; fol = []
    for name, k, x, z, ry, s in L.TREES: P, N, U, C, T = KIND[k]; R = rot(0, ry, 0); g = np.random.default_rng(int(abs(x*31+z*17))); C = C.copy(); C[:,:3] *= g.uniform(.86,1.1)*(1+np.array([.06,0,-.05])*g.uniform(-1,1)); fol.append((P*s@R.T+np.array([x,0,z]), N@R.T, U, C, T))
    nt = sum(len(f[-1]) for f in fol); g = np.random.default_rng(77); solid = [(o['pos'][0], o['pos'][2], o['ry'], c) for o in L.OBJ for c in o['col'] if o['name'] != 'Grass' and o['group'] != 'Ground']; pts = 0
    def free(x, z):
        if not L.clear(x, z): return False
        for px, pz, ry, (k, s, c) in solid:
            a = math.radians(ry); dx, dz = x-px, z-pz; u = dx*math.cos(a)-dz*math.sin(a)-c[0]; v = dx*math.sin(a)+dz*math.cos(a)-c[2]; hx, hz = (s[0]/2, s[2]/2) if k == 'box' else (s[0], s[0])
            if abs(u) < hx+.03 and abs(v) < hz+.03: return False
        return True
    q = g.uniform(-58, 58, (34000,2)); f = noise(np.c_[q[:,0], q[:,0]*0, q[:,1]].astype('f4'), .22, 5); 
    for (x, z), n in zip(q, f):
        far = max(abs(x), abs(z)); near = min([math.hypot(x-t[2], z-t[3]) for t in L.TREES])
        if g.uniform() > np.clip(.20+.55*n+.25*(near < 1.3), .05, .8)*(1 if far < 46 else .5) or not free(x, z): continue
        k = g.choice(['grassA','grassB','grassB','dry','flowerA','flowerB'], p=[.33,.26,.2,.14,.04,.03]); t = np.array([1.42,1.36,1.1])*g.uniform(.85,1.12); fol.append(leaf.tuft(g, x, z, k, g.uniform(.30,.58)*(1.15 if n > .3 else 1), t)); pts += 1
        if pts >= 5200: break
    for px, pz, ry, (k, s, c) in solid:                    # 物の根元に生えた草
        if k != 'box' or s[1] < .3: continue
        for _ in range(3): a = math.radians(ry); u, v = (g.choice([-1,1])*(s[0]/2+.07), g.uniform(-.5,.5)*s[2]) if g.uniform() < .5 else (g.uniform(-.5,.5)*s[0], g.choice([-1,1])*(s[2]/2+.07)); u += c[0]; v += c[2]; x, z = px+u*math.cos(a)+v*math.sin(a), pz-u*math.sin(a)+v*math.cos(a); free(x, z) and max(abs(x), abs(z)) < 50 and fol.append(leaf.tuft(g, x, z, g.choice(['grassA','dry','grassB']), g.uniform(.28,.46), np.array([1.3,1.25,1.05])*g.uniform(.85,1.05)))
    out = {'nt': nt}
    def cat(ps): k = np.cumsum([0]+[len(p[0]) for p in ps]); return [np.concatenate([p[i] for p in ps]) for i in range(len(ps[0])-1)]+[np.concatenate([p[-1]+a for p, a in zip(ps, k)])]
    for mt in dict.fromkeys(p[0] for p in parts): P, N, U, X, T = cat([p[1:] for p in parts if p[0] == mt]); out |= {mt+'/P': P, mt+'/N': nrm(N), mt+'/U': U, mt+'/X': X, mt+'/T': T}; print(mt, len(T), end='; ')
    P, N, U, C, T = cat(fol); out |= dict(zip(('Foliage/P','Foliage/N','Foliage/U','Foliage/C','Foliage/T'), (P, N, U, C, T))); print('Foliage', len(T), 'tufts', pts, end='; '); mats = list(dict.fromkeys(p[0] for p in parts))
    # 光の画像の UV: 種類ごとに1回だけ展開し、置いた物ごとに場所を割り当てる。カメラに見えない面は1点にまとめる
    import bpy; from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    c2 = lambda a, b: a[:,0]*b[:,1]-a[:,1]*b[:,0]; sol = [m for m in mats if m not in FLAT]; seen = {}; off = 0; WP, WT = [], []
    for k, o in enumerate(L.OBJ):
        n = o['mesh']
        if not n or L.MESH[n][1] in FLAT or n in seen: continue
        P, T = (d[n+'/P'], d[n+'/T']) if n+'/P' in d else (lambda a: (a[0], np.asarray(a[3])))(L.MESH[n][0].arrays()); A = d[n+'/A'][:,0] if n+'/A' in d else np.zeros(len(P)); q, inv = np.unique(np.c_[np.round(P, 5), A], axis=0, return_inverse=True); WP.append(q[:,:3]); WT.append(inv.ravel()[T]+off); seen[n] = [sum(map(len, WT[:-1])), len(T)]; off += len(q)
    WP, WT = map(np.concatenate, (WP, WT)); bpy.ops.wm.read_factory_settings(use_empty=True); me = bpy.data.meshes.new('m'); me.vertices.add(len(WP)); me.vertices.foreach_set('co', WP[:,[0,2,1]].astype('f4').ravel()); me.loops.add(WT.size); me.loops.foreach_set('vertex_index', WT[:,::-1].ravel().astype('i4')); me.polygons.add(len(WT)); me.polygons.foreach_set('loop_start', np.arange(0, WT.size, 3, dtype='i4')); me.update(calc_edges=True); o = bpy.data.objects.new('m', me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); me.uv_layers.new(name='uv')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT'); print('\nsmart', f'{time.time()-t0:.0f}s'); z = np.empty(WT.size*2, 'f4'); me.uv_layers['uv'].data.foreach_get('uv', z); u = z.reshape(-1,3,2)[:,::-1].astype(float)
    k = np.c_[WT.ravel(), np.round(u.reshape(-1,2), 5)]; _, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.ravel().reshape(-1,3); nv = inv.max()+1; ni, cc = connected_components(coo_matrix((np.ones(len(inv)*2), (np.r_[inv[:,0],inv[:,1]], np.r_[inv[:,1],inv[:,2]])), shape=(nv,nv)), directed=False); isl = cc[inv[:,0]]; ua = np.abs(c2(u[:,1]-u[:,0], u[:,2]-u[:,0]))/2; wa = np.linalg.norm(np.cross(WP[WT[:,1]]-WP[WT[:,0]], WP[WT[:,2]]-WP[WT[:,0]]), axis=1)/2; u *= np.sqrt(np.bincount(isl, wa, ni)/np.maximum(np.bincount(isl, ua, ni), 1e-12))[isl][:,None,None]
    UU, VV, II, FF, at = {m: [] for m in sol}, {m: [] for m in sol}, [], [], 0; order = []
    pos_ = {m: 0 for m in sol}
    for k, o in enumerate(L.OBJ):
        n = o['mesh']
        if not n or L.MESH[n][1] in FLAT: continue
        m = 'Props' if L.MESH[n][1] in ('Palette','Soft') else L.MESH[n][1]; a, c = seen[n]; t = out[m+'/T'][pos_[m]:pos_[m]+c]; pos_[m] += c; vis = (out[m+'/N'][t]@CAM).max(1) > -.06; far = max(abs(o['pos'][0]), abs(o['pos'][2])); f = o['scale']*(1.35 if o['group'] in ('House','Furniture') else .9)*(.5 if far > 44 else 1); UU[m].append(u[a:a+c]*f); VV[m].append(vis); order.append((m, len(UU[m])-1)); II.append(isl[a:a+c]+k*ni)
    X = np.concatenate([UU[m][i] for m, i in order]); vis = np.concatenate([VV[m][i] for m, i in order]); _, isl = np.unique(np.concatenate(II)[vis], return_inverse=True); ni = isl.max()+1; u = X[vis]; lo = np.full((ni,2), 9e9); hi = -lo; np.minimum.at(lo, isl, u.min(1)); np.maximum.at(hi, isl, u.max(1)); tt = ((hi-lo)[:,1] > (hi-lo)[:,0])[isl]; u[tt] = u[tt][:,:,::-1]*[1,-1]; lo[:], hi[:] = 9e9, -9e9; np.minimum.at(lo, isl, u.min(1)); np.maximum.at(hi, isl, u.max(1)); sz = hi-lo; od = np.lexsort((-sz[:,0], -sz[:,1]))
    def shelf(k):         # 高さ順に棚へ並べる。大きさは画素の整数倍にそろえる
        px = np.ceil(sz*k)+3; pos = np.zeros((ni,2)); x = y = rh = 0
        for i in od:
            if x+px[i,0] > PS: x = 0; y += rh; rh = 0
            pos[i] = x, y; x += px[i,0]; rh = max(rh, px[i,1])
        return pos, y+rh, px[:,0].max()
    a, b = 1., 1e4
    for _ in range(20):
        k = math.sqrt(a*b); _, hh, mw = shelf(k); a, b = (k, b) if hh <= PS and mw <= PS else (a, k)
    pos, hh, _ = shelf(a); X[:] = .5/PS; X[vis] = ((u-lo[isl][:,None])*a+(pos[isl]+1.5)[:,None])/PS; s = 0; print('solid', len(X), 'visible', vis.sum(), 'islands', ni, 'texel/m %.0f' % (a*.9), 'fill %.2f' % (np.abs(c2(X[:,1]-X[:,0], X[:,2]-X[:,0])).sum()/2))
    for m, i in order: c = len(UU[m][i]); UU[m][i] = X[s:s+c]; s += c
    for m in sol: out[m+'/V'] = np.concatenate(UU[m]); out[m+'/vis'] = np.concatenate(VV[m])
    np.savez('world.npz', mats=mats, **out); print(f'{time.time()-t0:.0f}s')
elif mode == 'bake':
    import bpy; what, light, spp = sys.argv[2], sys.argv[3], int(sys.argv[4]); d = np.load('world.npz'); mats = [str(m) for m in d['mats']]; bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; SZ = GS if what == 'ground' else PS; im = bpy.data.images.new('lm', SZ, SZ, float_buffer=True, is_data=True)
    def mesh(name, P, N, T, uv, mat, lm=None):
        me = bpy.data.meshes.new(name); T = T[:,::-1]; me.vertices.add(len(P)); me.vertices.foreach_set('co', P[:,[0,2,1]].astype('f4').ravel()); me.loops.add(T.size); me.loops.foreach_set('vertex_index', T.ravel().astype('i4')); me.polygons.add(len(T)); me.polygons.foreach_set('loop_start', np.arange(0, T.size, 3, dtype='i4')); me.update(calc_edges=True); me.shade_smooth(); me.normals_split_custom_set_from_vertices(N[:,[0,2,1]]); me.uv_layers.new(name='uv').data.foreach_set('uv', uv[T].ravel().astype('f4')); lm is not None and me.uv_layers.new(name='lm').data.foreach_set('uv', lm.ravel().astype('f4')); me.materials.append(mat); o = bpy.data.objects.new(name, me); s.collection.objects.link(o); return o
    def mat(name, path, target=False, alpha=False):
        M = bpy.data.materials.new(name); M.use_nodes = True; T = M.node_tree; T.nodes.clear(); o = T.nodes.new('ShaderNodeOutputMaterial'); df = T.nodes.new('ShaderNodeBsdfDiffuse'); x = T.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(path, check_existing=True); un = T.nodes.new('ShaderNodeUVMap'); un.uv_map = 'uv'; T.links.new(un.outputs[0], x.inputs[0]); T.links.new(x.outputs[0], df.inputs[0]); last = df
        if alpha: x.image.alpha_mode = 'CHANNEL_PACKED'; tr = T.nodes.new('ShaderNodeBsdfTransparent'); mx = T.nodes.new('ShaderNodeMixShader'); th = T.nodes.new('ShaderNodeMath'); th.operation = 'GREATER_THAN'; th.inputs[1].default_value = .45; T.links.new(x.outputs[1], th.inputs[0]); T.links.new(th.outputs[0], mx.inputs[0]); T.links.new(tr.outputs[0], mx.inputs[1]); T.links.new(df.outputs[0], mx.inputs[2]); last = mx
        elif name == 'Props': x.image.alpha_mode = 'CHANNEL_PACKED'
        T.links.new(last.outputs[0], o.inputs[0])
        if target: n = T.nodes.new('ShaderNodeTexImage'); n.image = im; u = T.nodes.new('ShaderNodeUVMap'); u.uv_map = 'lm'; T.links.new(u.outputs[0], n.inputs[0]); T.nodes.active = n
        return M
    from PIL import Image; import layout as L; avg = lambda n: np.asarray(Image.open(TEX+n+'.png').convert('RGB')).reshape(-1,3).mean(0); K = 1248; G = np.tile(avg('Grass'), (K,K,1)); ix = lambda v: int(round((v+W2)/(2*W2)*K))
    for m in [m for m in mats if tile(m) in ('Asphalt','Concrete','WoodFloor')]:
        P, T = d[m+'/P'], d[m+'/T']
        for a in range(0, len(T), 2): q = P[T[a:a+2]].reshape(-1,3); x0, x1, z0, z1 = [min(max(ix(v), 0), K) for v in (q[:,0].min(), q[:,0].max(), q[:,2].min(), q[:,2].max())]; G[z0:z1,x0:x1] = avg(tile(m))
    Image.fromarray(G.astype('u1')[::-1]).save(f'ground_{what}_{light}.png'); gp = np.array([[-W2,.001,-W2],[W2,.001,-W2],[W2,.001,W2],[-W2,.001,W2]]); gu = np.array([[0,0],[1,0],[1,1],[0,1.]]); up = np.tile([0,1.,0], (4,1)); gt = np.array([[0,2,1],[0,3,2]]); tgt = []
    o = mesh('ground', gp, up, gt, gu, mat('ground', HERE+f'ground_{what}_{light}.png', what == 'ground'), gu[gt[:,::-1]]); what == 'ground' and tgt.append(o); far = gp*np.array([3,0,3])+np.array([0,-.01,0]); mesh('far', far, up, gt, gu*0+.99, mat('far', HERE+f'ground_{what}_{light}.png'))
    for m in mats:
        if m in FLAT: continue
        tg = what == 'props'; o = mesh(m, d[m+'/P'], d[m+'/N'], d[m+'/T'], d[m+'/U'], mat(m, HERE+'Props.png' if m == 'Props' else TEX+tile(m)+'.png', tg), d[m+'/V'][:,::-1]); tg and tgt.append(o)
    P, T = d['Foliage/P'], d['Foliage/T']; big = d['Foliage/C'][:,0] > -1; tall = P[T].max(1)[:,1]-P[T].min(1)[:,1]; mesh('fol', P, d['Foliage/N'], T, d['Foliage/U'], mat('fol', HERE+'Foliage.png', alpha=True))
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; T = w.node_tree; b = T.nodes['Background']; g = T.nodes.new('ShaderNodeTexCoord'); sp = T.nodes.new('ShaderNodeSeparateXYZ'); mx = T.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mr = T.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value = -1; T.links.new(g.outputs['Generated'], sp.inputs[0]); T.links.new(sp.outputs[2], mr.inputs[0]); T.links.new(mr.outputs[0], mx.inputs[0]); mx.inputs[6].default_value = (.30,.27,.22,1); mx.inputs[7].default_value = (.50,.60,.78,1); T.links.new(mx.outputs[2], b.inputs[0]); b.inputs[1].default_value = .72
    if light == 'bounce': LL = bpy.data.lights.new('s','SUN'); LL.energy = 3.5; LL.color = (1,.87,.70); LL.angle = .02; so = bpy.data.objects.new('s', LL); from mathutils import Vector; so.rotation_euler = Vector((-SUN[0], -SUN[2], -SUN[1])).to_track_quat('-Z','Y').to_euler(); s.collection.objects.link(so)
    s.render.engine = 'CYCLES'; s.cycles.samples = spp; s.cycles.max_bounces = 3; s.cycles.transparent_max_bounces = 12; s.render.threads_mode = 'FIXED'; s.render.threads = int(sys.argv[5]); k = s.render.bake; k.margin = 5; k.use_pass_color = False; k.use_pass_direct = light == 'sky'; k.use_pass_indirect = light == 'bounce'
    for o in tgt: o.select_set(True); o.data.uv_layers.active = o.data.uv_layers['lm']
    bpy.context.view_layer.objects.active = tgt[0]; bpy.ops.object.bake(type='DIFFUSE'); a = np.empty(SZ*SZ*4, 'f4'); im.pixels.foreach_get(a); np.save(f'tl_{what}_{light}.npy', a.reshape(SZ,SZ,4)[...,:3]); print('bake', what, light, a.max(), f'{time.time()-t0:.0f}s')
elif mode == 'pack':
    from scipy.ndimage import median_filter, gaussian_filter; from PIL import Image; d = np.load('world.npz'); rough = len(sys.argv) > 2; opn = None; srgb = lambda a: np.where(a <= .0031308, a*12.92, 1.055*np.maximum(a, 1e-6)**(1/2.4)-.055)
    for w in ('ground','props'):
        a = 0
        for l, g in (('sky',.8),('bounce',1.4)): r = np.load(f'tl_{w}_{l}.npy'); r = np.stack([median_filter(r[...,c], 3) for c in range(3)], -1); a = a+gaussian_filter(r, (g,g,0))
        if w == 'ground':
            opn = np.median(a.reshape(-1,3), 0); x = (np.arange(GS)+.5)/GS*2*W2-W2; e = np.clip((np.maximum(np.abs(x)[None], np.abs(x)[:,None])-(W2-3.5))/3, 0, 1); e = (e*e*(3-2*e))[...,None]; a = a+(opn-a)*e
        else: a[:2,:2] = opn
        Image.fromarray((np.clip(srgb(np.clip(a/1.5, 0, 1)), 0, 1)*255+.5).astype('u1')[::-1]).save(f'Light{w.capitalize()}.png', optimize=True)
    # 24mごとに分け、画面の外の組を描かずに済ませる
    out = []; cell = lambda P, T: (lambda c: c[:,0]*6+c[:,2])(np.clip(P[T].mean(1)//24+3, 0, 5).astype(int)); res = {}
    def emit(name, mt, P, N, U, X, C, V, T, k, low):       # low: 地面の一部なら1。見えない所で黒くなる
        key = np.concatenate([np.repeat(T.reshape(-1)[:,None], 1, 1), np.round(V.reshape(-1,2)*65535)], 1); q, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel().reshape(-1,3); first = np.full(len(q), 1 << 60); np.minimum.at(first, inv.ravel(), np.arange(inv.size)); od = np.argsort(first); rk = np.empty(len(q), int); rk[od] = np.arange(len(q)); q = q[od]; i = q[:,0].astype(int); assert len(q) < 65536, (name, len(q)); res.update({f'{name}/P': P[i], f'{name}/N': N[i], f'{name}/U': U[i], f'{name}/V': q[:,1:]/65535, f'{name}/T': rk[inv], f'{name}/X': X[i] if X is not None else np.zeros(0), f'{name}/C': C[i] if C is not None else np.zeros(0), f'{name}/G': np.broadcast_to(low, len(P))[i].astype(float)}); out.append((name, mt, k))
    for m in [str(x) for x in d['mats']]:
        P, N, U, X, T = (d[f'{m}/{c}'] for c in 'PNUXT')
        if m in FLAT: V = ((P[:,[0,2]]+W2)/(2*W2)).clip(.0005, .9995)[T]; 
        else: V = d[m+'/V']; keep = d[m+'/vis'] | ((N[T]@SUN).max(1) > -.05); T, V = T[keep], V[keep]
        if m in ('Grass','Asphalt','Concrete') :         # 光の画像の範囲の境目で面を分ける
            Q, UU, TT, VV, NN = [], [], [], [], []; ed = lambda a, b: [a]+[c for c in (-W2, W2) if a < c < b]+[b]
            for a in range(0, len(T), 2):
                t = T[a:a+2].ravel(); p, u = P[t], U[t]; x0, x1, z0, z1 = p[:,0].min(), p[:,0].max(), p[:,2].min(), p[:,2].max(); A = np.linalg.lstsq(np.c_[p[:,0], p[:,2], np.ones(6)], u, rcond=None)[0]
                for xa, xb in zip(ed(x0, x1), ed(x0, x1)[1:]):
                    for za, zb in zip(ed(z0, z1), ed(z0, z1)[1:]): c = np.array([[xa,za],[xb,za],[xb,zb],[xa,zb]]); k = len(Q)*4; Q.append(np.c_[c[:,0], np.full(4, p[0,1]), c[:,1]]); UU.append(np.c_[c, np.ones(4)]@A); TT += [(k,k+2,k+1),(k,k+3,k+2)]
            P, U, T = np.concatenate(Q), np.concatenate(UU), np.array(TT); N = np.tile([0,1.,0], (len(P),1)); V = ((P[:,[0,2]]+W2)/(2*W2)).clip(.0005, .9995)[T]; X = None
        if m == 'Props':
            import layout as L; at = np.load('atlas.npz'); low = np.concatenate([np.full(len(at[o['mesh']+'/P']), o['group'] == 'Ground' or o['mesh'].startswith('Rug')) for o in L.OBJ if o['mesh'] and L.MESH[o['mesh']][1] in ('Palette','Soft')]); assert len(low) == len(P)      # 縁石、道の線、マンホール、じゅうたんは地面の一部
            c = cell(P, T); [emit(f'Props{i:02d}', m, P, N, U, X, None, V[c == i], T[c == i], 'solid', low) for i in np.unique(c)]
        else: emit(m, m, P, N, U, None, None, V, T, 'flat' if m in FLAT else 'solid', m in FLAT)
    P, N, U, C, T = (d['Foliage/'+c] for c in 'PNUCT'); nt = int(d['nt']); c = cell(P, T); z = np.zeros((len(T),3,2))
    for i in np.unique(c): s = (c == i) & (np.arange(len(T)) < nt); g = (c == i) & (np.arange(len(T)) >= nt); s.any() and emit(f'Trees{i:02d}', 'Foliage', P, N, U, None, C, z[s], T[s], 'tree', 0); g.any() and emit(f'Weeds{i:02d}', 'Foliage', P, N, U, None, C, z[g], T[g], 'weed', 1)
    np.savez('town_out.npz', list=np.array(out), open=opn, **res); print('chunks', len(out), 'verts', sum(len(res[n+'/P']) for n, _, _ in out), 'tris', sum(len(res[n+'/T']) for n, _, _ in out), 'max', max(len(res[n+'/P']) for n, _, _ in out), 'open', opn, f'{time.time()-t0:.0f}s')
