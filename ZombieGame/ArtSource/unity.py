"""作ったモデル・テクスチャ・配置を、Unityのファイルに書き出す。使い方: unity.py Assetsフォルダ"""
import hashlib, math, re, shutil, sys, subprocess
from pathlib import Path
import numpy as np
import json, zlib
import layout as L, geo
from sdf import JOINTS
from PIL import Image
A = Path(sys.argv[1]); REPO = str(Path(__file__).resolve().parents[2])
guid = lambda k: hashlib.md5(('unitygames/ZombieGame/'+k).encode()).hexdigest()
def w(p, s): p = A/p; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(s, encoding='utf-8', newline='\n')
TAIL = '  externalObjects: {}\n%s  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
def meta(p, imp='NativeFormatImporter', extra='', folder=False): w(p+'.meta', f'fileFormatVersion: 2\nguid: {guid(Path(p).name)}\n'+('folderAsset: yes\n' if folder else '')+imp+':\n'+TAIL % extra)
f = lambda v: ('%.6g' % (v+0.)) if abs(v) > 1e-7 else '0'
v3 = lambda t: '{x: %s, y: %s, z: %s}' % tuple(map(f, t))
def quat(x, y, z):
    R = geo.rot(x, y, z); q = np.zeros(4); t = np.trace(R)
    if t > 0: s = math.sqrt(t+1)*2; q[:] = (R[2,1]-R[1,2])/s, (R[0,2]-R[2,0])/s, (R[1,0]-R[0,1])/s, s/4
    else: i = int(np.argmax(np.diag(R))); j, k = (i+1) % 3, (i+2) % 3; s = math.sqrt(1+R[i,i]-R[j,j]-R[k,k])*2; q[i] = s/4; q[j] = (R[j,i]+R[i,j])/s; q[k] = (R[k,i]+R[i,k])/s; q[3] = (R[k,j]-R[j,k])/s
    return '{x: %s, y: %s, z: %s, w: %s}' % tuple(map(f, q))

# ---- メッシュ ----
stats = [0, 0]; FMT = {'f4': (0,4), 'n1': (3,1), 'u1': (2,1), 'u2': (4,2), 'i4': (10,4)}
def enc(a, k): return a.astype('<f4') if k == 'f4' else np.round(np.clip(a, -1, 1)*127).astype('i1') if k == 'n1' else np.round(np.clip(a, 0, 1)*255).astype('u1') if k == 'u1' else np.round(np.clip(a, 0, 1)*65535).astype('<u2') if k == 'u2' else a.astype('<u4')
def write_mesh(name, streams, t, skin=None):
    """streams: 流れごとに [(場所の番号, 数値の種類, 配列)] を並べたもの。場所: 0位置 1法線 2接線 3色 4UV 5UV2 12重み 13骨。"""
    n = len(streams[0][0][2]); ch = [(0,0,0,0)]*14; data = b''
    for s, at in enumerate(streams):
        data += b'\0'*(-len(data) % 16); o = 0; cols = []
        for slot, k, a in at: a = np.asarray(a); assert len(a) == n; ch[slot] = (s, o, FMT[k][0], a.shape[1]); e = enc(a, k).reshape(n, -1); cols.append(np.frombuffer(e.tobytes(), 'u1').reshape(n, -1)); o += cols[-1].shape[1]; assert o % 4 == 0
        data += np.concatenate(cols, 1).tobytes()
    p = np.asarray(streams[0][0][2], 'f4'); t = np.asarray(t); big = n > 65535; lo, hi = p.min(0), p.max(0); aabb = lambda i: f'{i}m_Center: {v3((lo+hi)/2)}\n{i}m_Extent: {v3((hi-lo)/2)}\n'; chs = ''.join(f'    - stream: {s}\n      offset: {o}\n      format: {f_}\n      dimension: {d}\n' for s, o, f_, d in ch); bones = '  m_BindPose: []\n  m_BoneNameHashes: \n  m_RootBoneNameHash: 0\n  m_BonesAABB: []\n'
    if skin:
        B, paths, bb = skin; bones = '  m_BindPose:\n'+''.join('  - '+'\n    '.join(f'e{i}{j}: {f(M[i,j])}' for i in range(4) for j in range(4))+'\n' for M in B)+'  m_BoneNameHashes: '+b''.join(zlib.crc32(q.encode()).to_bytes(4, 'little') for q in paths).hex()+f'\n  m_RootBoneNameHash: {zlib.crc32(paths[0].encode())}\n  m_BonesAABB:\n'+''.join(f'  - m_Min: {v3(a)}\n    m_Max: {v3(b)}\n' for a, b in bb)
    num = lambda k, r=True: f'    {k}:\n      m_NumItems: 0\n'+('      m_Range: 0\n      m_Start: 0\n' if r else '')+'      m_Data: \n      m_BitSize: 0\n'
    w(f'Models/{name}.asset', f'%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!43 &4300000\nMesh:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {name}\n  serializedVersion: 11\n  m_SubMeshes:\n  - serializedVersion: 2\n    firstByte: 0\n    indexCount: {t.size}\n    topology: 0\n    baseVertex: 0\n    firstVertex: 0\n    vertexCount: {n}\n    localAABB:\n'+aabb('      ')
      +'  m_Shapes:\n    vertices: []\n    shapes: []\n    channels: []\n    fullWeights: []\n'+bones+'  m_VariableBoneCountWeights:\n    m_Data: \n'
      +f'  m_MeshCompression: 0\n  m_IsReadable: 0\n  m_KeepVertices: 0\n  m_KeepIndices: 0\n  m_IndexFormat: {int(big)}\n  m_IndexBuffer: {t.astype("<u4" if big else "<u2").tobytes().hex()}\n  m_VertexData:\n    serializedVersion: 3\n    m_VertexCount: {n}\n    m_Channels:\n{chs}    m_DataSize: {len(data)}\n    _typelessdata: {data.hex()}\n'
      +'  m_CompressedMesh:\n'+num('m_Vertices')+num('m_UV')+num('m_Normals')+num('m_Tangents')+num('m_Weights', False)+num('m_NormalSigns', False)+num('m_TangentSigns', False)+num('m_FloatColors')+num('m_BoneIndices', False)+num('m_Triangles', False)
      +'    m_UVInfo: 0\n  m_LocalAABB:\n'+aabb('    ')+'  m_MeshUsageFlags: 0\n  m_CookingOptions: 30\n  m_BakedConvexCollisionMesh: \n  m_BakedTriangleCollisionMesh: \n  m_MeshMetrics[0]: 1\n  m_MeshMetrics[1]: 1\n  m_MeshOptimizationFlags: 1\n  m_StreamData:\n    serializedVersion: 2\n    offset: 0\n    size: 0\n    path: \n')
    meta(f'Models/{name}.asset', extra='  mainObjectFileID: 4300000\n'); stats[0] += n; stats[1] += len(t)

shutil.rmtree(A/'Models', ignore_errors=True); shutil.rmtree(A/'Textures', ignore_errors=True); meta('Models', 'DefaultImporter', folder=True); mref = lambda n: f'{{fileID: 4300000, guid: {guid(n+".asset")}, type: 2}}'
TOWN = np.load('town_out.npz'); CH = [tuple(map(str, r)) for r in TOWN['list']]
for n, mt, k in CH:
    g = lambda c: TOWN[f'{n}/{c}']; pad = lambda a, v: np.c_[a, np.full(len(a), v)]; at = [(0,'f4',g('P')), (1,'n1',pad(g('N'), 0.))]
    if mt == 'Foliage': at += [(3,'u1',np.c_[g('C')[:,:3]/1.5, g('C')[:,3]]), (4,'u2',g('U'))]
    elif mt == 'Props': at += [(2,'n1',g('X')), (4,'u2',g('U')), (5,'u2',g('V'))]
    else: at += [(4,'f4',g('U')), (5,'u2',g('V'))]
    write_mesh('Town'+n, [at], g('T'))
# 人物: 骨の付いた1つの体。骨の並びはすべての体で同じ
BODY = {'Player': 'player', 'ZombieMan': 'zombie', 'ZombieWoman': 'zombiew'}; NAMES = list(JOINTS); PAR = [NAMES.index(JOINTS[k][0]) if JOINTS[k][0] else -1 for k in NAMES]; ARM = math.radians(38); BIND = []
for k in NAMES: a = (ARM if 'Right' in k else -ARM) if 'Arm' in k else 0; M = np.eye(4); M[:2,:2] = [[math.cos(a),-math.sin(a)],[math.sin(a),math.cos(a)]]; M[:3,3] = JOINTS[k][1]; BIND.append(M)
LOC = [np.array(JOINTS[k][1], float) if p < 0 else (np.linalg.inv(BIND[p])@np.append(JOINTS[k][1], 1))[:3] for k, p in zip(NAMES, PAR)]; path = lambda i: ('' if PAR[i] < 0 else path(PAR[i])+'/')+NAMES[i]
for n, k in BODY.items():
    d = np.load(k+'_lo.npz'); assert [str(x) for x in d['names']] == NAMES and np.allclose(d['J'], [JOINTS[q][1] for q in NAMES]); P, W, B = d['P'], d['W'], d['B']; W = np.where(W < .004, 0, W); W = W/W.sum(1, keepdims=True); inv = [np.linalg.inv(b) for b in BIND]; bb = []
    for i in range(len(NAMES)): m = ((B == i) & (W > 0)).any(1); q = P[m]@inv[i][:3,:3].T+inv[i][:3,3]; bb.append((q.min(0), q.max(0)) if m.any() else (np.zeros(3), np.zeros(3)))
    N, X, T = d['N'].astype(float).copy(), d['X'].astype(float).copy(), d['T']; fn = np.cross(P[T[:,1]]-P[T[:,0]], P[T[:,2]]-P[T[:,0]]); s = np.zeros_like(N); [np.add.at(s, T[:,i], fn) for i in range(3)]; ln = lambda a: np.linalg.norm(a, axis=1, keepdims=True); m = ln(N)[:,0] < .5; N[m] = s[m]; N[ln(N)[:,0] < 1e-12] = [0,1,0]; N /= ln(N)      # つぶれた面だけに使われる頂点は、法線を周りの面から決める
    x = X[:,:3]-N*(X[:,:3]*N).sum(1)[:,None]; m = ln(x)[:,0] < 1e-3; x[m] = np.cross(N[m], [.31,.52,.79]); X[:,:3] = x/ln(x); X[:,3] = np.where(X[:,3] < 0, -1, 1); write_mesh(n, [[(0,'f4',P),(1,'f4',N),(2,'f4',X)],[(4,'f4',d['U'])],[(12,'f4',W),(13,'i4',B)]], d['T'], (inv, [path(i) for i in range(len(NAMES))], bb))

# ---- テクスチャ ----
def texture(n, src, repeat=False, alpha=False, normal=False, srgb=True, mips=True, cover=False, size=2048, aniso=4, quality=1):
    (A/'Textures').mkdir(exist_ok=True); src.save(A/f'Textures/{n}.png', optimize=True) if isinstance(src, Image.Image) else shutil.copy(src, A/f'Textures/{n}.png')
    w(f'Textures/{n}.png.meta', f'''fileFormatVersion: 2
guid: {guid(n+'.png')}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: {int(mips)}
    sRGBTexture: {int(srgb and not normal)}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: {int(cover)}
    alphaTestReferenceValue: {0.45 if cover else 0.5}
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: {aniso}
    mipBias: 0
    wrapU: {int(not repeat)}
    wrapV: {int(not repeat)}
    wrapW: {int(not repeat)}
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  alphaUsage: 1
  alphaIsTransparency: {int(alpha)}
  textureType: {int(normal)}
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {quality}
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
''')
meta('Textures', 'DefaultImporter', folder=True); OLD = lambda n: Image.open(f'tiles/{n}.png')
texture('Props', 'Props.png'); texture('PropsNormal', 'PropsN.png', normal=True); texture('Foliage', 'Foliage.png', alpha=True, cover=True, aniso=2); texture('LightGround', 'LightGround.png', aniso=1); texture('LightProps', 'LightProps.png', mips=False, aniso=1)
for n in ('Grass','Asphalt','Concrete','WoodFloor','Siding','Wallpaper'): texture(n, f'tiles/{n}.png', repeat=True)
a = np.asarray(OLD('Decals')).astype(float).copy(); h = a.shape[0]//2; b = a[:h,h:]; b[...,:3] = b[...,:3]*[.62,.55,.55]; texture('Decals', Image.fromarray(np.clip(a, 0, 255).astype('u1')), alpha=True)
SKIN = [('Player','player',(1,)),('ZombieMan','zombie',(1,2,3)),('ZombieWoman','zombiew',(1,2,3))]
for n, k, looks in SKIN:
    s = 1024 if n == 'Player' else 512; texture(n+'Normal', Image.open(k+'_n.png').convert('RGB').resize((s,s), Image.LANCZOS), normal=True, size=s, aniso=2)
    for i in looks: c = np.asarray(Image.open(f'{k}{i}.png')).astype(float); c = c[...,:3]*(.35+.65*c[...,3:]/255); texture(n+(str(i) if len(looks) > 1 else ''), Image.fromarray(np.clip(c, 0, 255).astype('u1')).resize((s,s), Image.LANCZOS), size=s, aniso=2)

# ---- 陰影の計算 (シェーダー) と素材 ----
meta('Shaders', 'DefaultImporter', folder=True)
for n in ('Town','Foliage'): meta(f'Shaders/{n}.shader', 'ShaderImporter', '  defaultTextures: []\n  nonModifiableTextures: []\n  preprocessorOverride: 0\n')
for p in (A/'Materials').iterdir(): p.unlink()
base = subprocess.run(['git','-C',REPO,'show','8d84162:ZombieGame/Assets/Materials/Jacket.mat'], capture_output=True, text=True, check=True).stdout; tref = lambda n: f'{{fileID: 2800000, guid: {guid(n+".png")}, type: 3}}' if n else '{fileID: 0}'
def custom(n, sh, tex, fl, kw=(), tag=None, queue=-1):
    b = base[base.index('--- !u!21'):]; b = b.replace('m_Name: Jacket', 'm_Name: '+n); b = re.sub(r'm_Shader: .*', f'm_Shader: {{fileID: 4800000, guid: {guid(sh+".shader")}, type: 3}}', b); b = re.sub(r'  stringTagMap:\n(    .*\n)+  disabledShaderPasses:\n(  - .*\n)+', '  stringTagMap: {}\n  disabledShaderPasses: []\n', b); kw and (b := b.replace('m_ValidKeywords: []', 'm_ValidKeywords:'+''.join('\n  - '+k for k in kw))); b = b.replace('m_CustomRenderQueue: -1', f'm_CustomRenderQueue: {queue}')
    b = b[:b.index('    m_TexEnvs:')]+'    m_TexEnvs:\n'+''.join(f'    - {k}:\n        m_Texture: {tref(v)}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n' for k, v in sorted(tex.items()))+'    m_Ints: []\n    m_Floats:\n'+''.join(f'    - {k}: {v}\n' for k, v in sorted(fl.items()))+'    m_Colors: []\n  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n'
    w(f'Materials/{n}.mat', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+b); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
for n in ('Grass','Asphalt','Concrete','WoodFloor','Decals','Siding','Wallpaper','Props'):
    bump = n == 'Props'; clear = n == 'Decals'; custom(n, 'Town', {'_BaseMap': n, '_BumpMap': 'PropsNormal' if bump else None, '_LightTex': 'LightProps' if n in ('Siding','Wallpaper','Props') else 'LightGround'}, {'_UseBump': int(bump), '_LightScale': 1.5, '_SrcBlend': 5 if clear else 1, '_DstBlend': 10 if clear else 0, '_ZWrite': int(not clear)}, ['_NORMALMAP'] if bump else [], queue=3000 if clear else -1)
custom('Foliage', 'Foliage', {'_BaseMap': 'Foliage'}, {'_Cutoff': .45, '_Wind': .035})
def person(n, tex, nm):
    s = base.replace('m_Name: Jacket', 'm_Name: '+n).replace('&-927252573079854391', '&-'+str(int(guid(n+'/v')[:14], 16)))
    def one(a, b): nonlocal s; k = re.subn(a, b, s, flags=re.M); assert k[1] == 1, (n, a, k[1]); s = k[0]
    for t, v in (('_BaseMap', tex), ('_MainTex', tex), ('_BumpMap', nm)): one(rf'(    - {t}:\n        m_Texture: )\{{fileID: 0\}}', rf'\g<1>{tref(v)}')
    for c in ('_BaseColor', '_Color'): one(rf'- {c}: \{{.*?\}}', f'- {c}: {{r: 1, g: 1, b: 1, a: 1}}')
    one(r'- _Smoothness: .*', '- _Smoothness: 0.15'); one(r'm_ValidKeywords: \[\]', 'm_ValidKeywords:\n  - _NORMALMAP'); w(f'Materials/{n}.mat', s); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
for n, k, looks in SKIN: [person(n+(str(i) if len(looks) > 1 else ''), n+(str(i) if len(looks) > 1 else ''), n+'Normal') for i in looks]
mat = lambda n: f'{{fileID: 2100000, guid: {guid(n+".mat")}, type: 2}}'

# ---- シーンとプレハブの部品 ----
HEAD = '  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n'
scene = (A/'Scenes/Main.unity').read_text(encoding='utf-8'); RD = subprocess.run(['git','-C',REPO,'show','731c172:ZombieGame/Assets/Scenes/Main.unity'], capture_output=True, text=True, check=True).stdout
rend = re.search(r'^--- !u!23 &100022\n(.*?)(?=^--- )', RD, re.M|re.S)[1]; boxy = re.search(r'^--- !u!65 &\d+\n(.*?)(?=^--- )', RD, re.M|re.S)[1]; capy = re.search(r'^--- !u!136 &\d+\n(.*?)(?=^--- )', RD, re.M|re.S)[1]
def comp(cls, i, body): return f'--- !u!{cls} &{i}\n{body}'
def gobj(i, name, comps, layer=0, static=0, tag='Untagged', active=1): return comp(1, i, f'GameObject:\n{HEAD}  serializedVersion: 6\n  m_Component:\n'+''.join(f'  - component: {{fileID: {c}}}\n' for c in comps)+f'  m_Layer: {layer}\n  m_Name: {name}\n  m_TagString: {tag}\n  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: {static}\n  m_IsActive: {active}\n')
def trans(i, g, pos, r, kids, father, scale=1.): return comp(4, i, f'Transform:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  serializedVersion: 2\n  m_LocalRotation: {quat(*r)}\n  m_LocalPosition: {v3(pos)}\n  m_LocalScale: {v3((scale,)*3)}\n  m_ConstrainProportionsScale: 0\n'+('  m_Children:\n'+''.join(f'  - {{fileID: {k}}}\n' for k in kids) if kids else '  m_Children: []\n')+f'  m_Father: {{fileID: {father}}}\n  m_LocalEulerAnglesHint: {v3(r)}\n')
def mfilter(i, g, n): return comp(33, i, f'MeshFilter:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  m_Mesh: {mref(n)}\n')
def mrender(i, g, mt, shadow=True): s = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', rend); s = re.sub(r'(m_Materials:\n  - )\{.*?\}', rf'\g<1>{mat(mt)}', s); return comp(23, i, s.replace('m_CastShadows: 1', f'm_CastShadows: {int(shadow)}'))
def collider(i, g, c):
    k, s, ce = c; b = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', boxy if k == 'box' else capy); b = re.sub(r'm_Center: \{.*?\}', 'm_Center: '+v3(ce), b)
    if k == 'box': return comp(65, i, re.sub(r'm_Size: \{.*?\}', 'm_Size: '+v3(s), b))
    return comp(136, i, re.sub(r'm_Height: .*', 'm_Height: '+f(s[1]), re.sub(r'm_Radius: .*', 'm_Radius: '+f(s[0]), b)))
def mono(i, g, sg, fields): return comp(114, i, f'MonoBehaviour:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {{fileID: 11500000, guid: {sg}, type: 3}}\n  m_Name: \n  m_EditorClassIdentifier: \n{fields}')
r1 = lambda i: f'{{fileID: {i}}}'
def skinned(i, g, n, mt, bones, root): b = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', rend); b = re.sub(r'(m_Materials:\n  - )\{.*?\}', rf'\g<1>{mat(mt)}', b); b = b.replace('MeshRenderer:\n', 'SkinnedMeshRenderer:\n', 1); b = re.sub(r'  m_AdditionalVertexStreams: .*\n', '', b); return comp(137, i, b+f'  serializedVersion: 2\n  m_Quality: 0\n  m_UpdateWhenOffscreen: 0\n  m_SkinnedMotionVectors: 1\n  m_Mesh: {mref(n)}\n  m_Bones:\n'+''.join(f'  - {r1(k)}\n' for k in bones)+f'  m_BlendShapeWeights: []\n  m_RootBone: {r1(root)}\n  m_AABB:\n    m_Center: {{x: 0, y: 0, z: 0}}\n    m_Extent: {{x: 1.3, y: 1.3, z: 1.3}}\n  m_DirtyAABB: 0\n')
def body(ids, father, mesh_, mt):
    """関節の階層と、それに合わせて曲がる体を書き出す。"""
    o = [gobj(ids('Body'), 'Body', [ids('Body/T')], 2), trans(ids('Body/T'), ids('Body'), (0,0,0), (0,0,0), [ids('Hips/T'), ids('Model/T')], father)]
    for i, j in enumerate(NAMES): o += [gobj(ids(j), j, [ids(j+'/T')], 2), trans(ids(j+'/T'), ids(j), LOC[i], (0,0,0), [ids(NAMES[k]+'/T') for k in range(len(NAMES)) if PAR[k] == i], ids((NAMES[PAR[i]] if PAR[i] >= 0 else 'Body')+'/T'))]
    return ''.join(o+[gobj(ids('Model'), 'Model', [ids('Model/T'), ids('Model/R')], 2), trans(ids('Model/T'), ids('Model'), (0,0,0), (0,0,0), [], ids('Body/T')), skinned(ids('Model/R'), ids('Model'), mesh_, mt, [ids(j+'/T') for j in NAMES], ids('Hips/T'))])
def animfields(ids): two = lambda n: ''.join(f'  - {r1(ids(s+" "+n+"/T"))}\n' for s in ('Left','Right')); return f'  hips: {r1(ids("Hips/T"))}\n  torso: {r1(ids("Torso/T"))}\n  head: {r1(ids("Head/T"))}\n  upperArms:\n{two("Upper Arm")}  lowerArms:\n{two("Lower Arm")}  upperLegs:\n{two("Upper Leg")}  lowerLegs:\n{two("Lower Leg")}  sharpness: 16\n'

# ---- ゾンビのプレハブ ----
pid = lambda k: int(guid('Zombie.prefab/'+k)[:15], 16); pre = subprocess.run(['git','-C',REPO,'show','731c172:ZombieGame/Assets/Prefabs/Zombie.prefab'], capture_output=True, text=True, check=True).stdout; D = {int(i): (c, b) for c, i, b in re.findall(r'^--- !u!(\d+) &(-?\d+)\n(.*?)(?=^--- |\Z)', pre, re.M|re.S)}
root = D[pid('Zombie')][1].replace(f'  - component: {{fileID: {pid("script")}}}\n', f'  - component: {{fileID: {pid("script")}}}\n  - component: {{fileID: {pid("anim")}}}\n  - component: {{fileID: {pid("look")}}}\n')
sc = re.sub(r'  model: .*\n  arms: .*\n', f'  body: {r1(pid("anim"))}\n', D[pid('script')][1]); assert '  body:' in sc
ag = D[pid('agent')][1].replace('m_BaseOffset: 0\n', 'm_BaseOffset: -0.05\n'); assert '-0.05' in ag
w('Prefabs/Zombie.prefab', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+comp(1, pid('Zombie'), root)+trans(pid('Zombie/T'), pid('Zombie'), (0,0,0), (0,0,0), [pid('Body/T')], 0)+comp(136, pid('cap'), D[pid('cap')][1])+comp(54, pid('rb'), D[pid('rb')][1])+comp(195, pid('agent'), ag)+comp(114, pid('script'), sc)
  +mono(pid('anim'), pid('Zombie'), guid('BodyAnimator.cs'), animfields(pid))+mono(pid('look'), pid('Zombie'), guid('ZombieLook.cs'), f'  body: {r1(pid("Body/T"))}\n  model: {r1(pid("Model/R"))}\n  bodies:\n'+''.join(f'  - mesh: {mref(n)}\n    outfits:\n'+''.join(f'    - {mat(n+str(q))}\n' for q in (1,2,3)) for n in ('ZombieMan','ZombieWoman'))+'  minScale: 0.94\n  maxScale: 1.06\n')+body(pid, pid('Zombie/T'), 'ZombieMan', 'ZombieMan1'))
t = (A/'Scripts/GameInput.cs.meta').read_text(); og = re.search(r'guid: (\w+)', t)[1]
for n in ('BodyAnimator','ZombieLook'): w(f'Scripts/{n}.cs.meta', t.replace(og, guid(n+'.cs')))

# ---- シーン: 地形とプレイヤーの見た目を入れ替える ----
hd = re.match(r'%YAML.*?\n%TAG.*?\n', RD)[0]; docs = re.findall(r'^--- !u!(\d+) &(-?\d+)( stripped)?\n(.*?)(?=^--- |\Z)', RD, re.M|re.S); T = {i: b for c, i, s, b in docs if c == '4'}; gof = lambda b: re.search(r'm_GameObject: \{fileID: (\d+)', b)[1]
def under(i): r = []; [r.extend([k]+under(k)) for k, b in T.items() if re.search(rf'm_Father: \{{fileID: {i}\}}', b)]; return r
dead = {gof(T[i]) for i in under('100028')+under('100011')}; keep = [(c, i, s, b) for c, i, s, b in docs if i not in dead and not ((g := re.search(r'm_GameObject: \{fileID: (\d+)', b)) and g[1] in dead)]
nid = [300000]; idmap = {}
def new(): nid[0] += 1; return nid[0]
def pl(k): return idmap.setdefault('P/'+k, None) or idmap.__setitem__('P/'+k, new()) or idmap['P/'+k]
out = []; groups = {}
for o in L.OBJ: o['col'] and groups.setdefault(o['group'], []).append(o)
gids = []
for g, objs in groups.items():
    gi, ti = new(), new(); gids.append(ti); kids = []
    for o in objs:
        i, tr = new(), new(); cs = [tr]; parts = []
        for c in o['col']: k = new(); cs.append(k); parts.append(collider(k, i, c))
        kids.append(tr); out += [gobj(i, o['name'], cs, static=0), trans(tr, i, o['pos'], (o.get('rx', 0), o['ry'], 0), [], ti, o['scale'])]+parts
    out = out+[gobj(gi, g, [ti]), trans(ti, gi, (0,0,0), (0,0,0), kids, 100028)]
gi, ti = new(), new(); gids.append(ti); kids = []        # 見た目: 材質と場所ごとにまとめたメッシュ
for n, mt, k in CH: i, tr, a, b = new(), new(), new(), new(); kids.append(tr); out += [gobj(i, n, [tr, a, b]), trans(tr, i, (0,0,0), (0,0,0), [], ti), mfilter(a, i, 'Town'+n), mrender(b, i, mt, k in ('solid','tree'))]
out += [gobj(gi, 'Visuals', [ti]), trans(ti, gi, (0,0,0), (0,0,0), kids, 100028)]
an, pg, pt, pv = new(), new(), new(), new(); out += [body(pl, 100011, 'Player', 'Player'), mono(an, 100010, guid('BodyAnimator.cs'), animfields(pl)), gobj(pg, 'Post Processing', [pt, pv]), trans(pt, pg, (0,0,0), (0,0,0), [], 0), mono(pv, pg, '172515602e62fb746b5d573b38a5fe58', f'  m_IsGlobal: 1\n  priority: 0\n  blendDistance: 0\n  weight: 1\n  sharedProfile: {{fileID: 11400000, guid: {guid("TownVolumeProfile.asset")}, type: 2}}\n')]
def fix(c, i, s, b):
    def one(a, r): nonlocal b; k = re.subn(a, r, b, flags=re.M); assert k[1] == 1, (i, a, k[1]); b = k[0]
    ch = lambda ks: '  m_Children:\n'+''.join(f'  - {{fileID: {k}}}\n' for k in ks)
    if i == '100028': one(r'  m_Children:\n(  - .*\n)+', ch(gids))
    if i == '100011': one(r'  m_Children:\n(  - .*\n)+', ch([pl('Body/T')]))
    if i == '100010': one(r'(  - component: \{fileID: 200001\}\n)', rf'\g<1>  - component: {{fileID: {an}}}\n')
    if i == '100013': one(r'(  viewCamera: .*\n)', rf'\g<1>  body: {{fileID: {an}}}\n')
    if i == '100003': one(r'm_BackGroundColor: .*', 'm_BackGroundColor: {r: 0.09, g: 0.11, b: 0.07, a: 1}')
    if i == '100007': one(r'm_LocalRotation: .*', 'm_LocalRotation: '+quat(40,-28,0)); one(r'm_LocalEulerAnglesHint: .*', 'm_LocalEulerAnglesHint: {x: 40, y: -28, z: 0}')
    if i == '100008': one(r'^  m_Color: .*', '  m_Color: {r: 1, g: 0.94, b: 0.855, a: 1}'); one(r'^  m_Intensity: .*', '  m_Intensity: 1.15'); one(r'm_UseColorTemperature: .*', 'm_UseColorTemperature: 0')
    if c == '104': one(r'm_AmbientMode: .*', 'm_AmbientMode: 1'); one(r'm_AmbientSkyColor: .*', 'm_AmbientSkyColor: {r: 0.585, g: 0.63, b: 0.695, a: 1}'); one(r'm_AmbientEquatorColor: .*', 'm_AmbientEquatorColor: {r: 0.56, g: 0.565, b: 0.56, a: 1}'); one(r'm_AmbientGroundColor: .*', 'm_AmbientGroundColor: {r: 0.5, g: 0.48, b: 0.42, a: 1}')
    if c == '1660057539': b = b.rstrip('\n')+f'\n  - {{fileID: {pt}}}\n'
    return f'--- !u!{c} &{i}{s}\n{b}'
k = [fix(*d) for d in keep]; w('Scenes/Main.unity', hd+''.join(k[:-1])+''.join(out)+k[-1])

# ---- 色調 ----
vol = (A/'Settings/DefaultVolumeProfile.asset').read_text(); par = lambda k, v: f'  {k}:\n    m_OverrideState: 1\n    m_Value: {v}\n'; comps = [('Tonemapping','97c23e3b12dc18c42a140437e53d3951',[('mode',1)]),('ColorAdjustments','66f335fb1ffd8684294ad653bf1c7564',[('postExposure',.12),('contrast',16),('saturation',25)]),('Vignette','899c54efeace73346a0a16faa3afe726',[('intensity',.26),('smoothness',.45)])]
vid = lambda n: int(guid('vol/'+n)[:15], 16); MB = lambda g, n, hide=0: f'MonoBehaviour:\n  m_ObjectHideFlags: {hide}\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: 0}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {{fileID: 11500000, guid: {g}, type: 3}}\n  m_Name: {n}\n  m_EditorClassIdentifier: \n'
w('Settings/TownVolumeProfile.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+comp(114, 11400000, MB('d7fd9488000d3734a9e00ee676215985', 'TownVolumeProfile')+'  components:\n'+''.join(f'  - {{fileID: {vid(n)}}}\n' for n, _, _ in comps))+''.join(comp(114, vid(n), MB(g, n, 3)+'  active: 1\n'+''.join(par(*q) for q in ps)) for n, g, ps in comps)); meta('Settings/TownVolumeProfile.asset', extra='  mainObjectFileID: 11400000\n')
p = A/'Settings/Mobile_RPAsset.asset'; s = p.read_text(); s = re.sub(r'm_SoftShadowsSupported: 0', 'm_SoftShadowsSupported: 1', s); s = re.sub(r'm_ShadowDepthBias: 1\n', 'm_ShadowDepthBias: 0.3\n', s); s = re.sub(r'm_ShadowNormalBias: 1\n', 'm_ShadowNormalBias: 0.5\n', s); p.write_text(s, newline='\n')
print('verts', stats[0], 'tris', stats[1], 'scene objects', len(re.findall(r'^--- !u!1 ', hd+''.join(k)+''.join(out), re.M)))
