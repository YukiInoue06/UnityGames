"""作ったモデル・テクスチャ・配置を、Unityのファイルに書き出す。使い方: unity.py Assetsフォルダ"""
import hashlib, math, re, shutil, sys, subprocess
from pathlib import Path
import numpy as np
import json, zlib
import layout as L, geo, anims
from rig import NAMES, PARENT as PAR, J, BAT, GUN, PISTOL
import evolve, weapon, items, minimap, music, sounds, wave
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
    """streams: 流れごとに [(場所の番号, 数値の種類, 配列)] を並べたもの。場所: 0位置 1法線 2接線 3色 4UV 5UV2 12重み 13骨。tをリストにすると、材質ごとに分ける。"""
    split = t if isinstance(t, list) else [t]; t = np.concatenate(split)
    n = len(streams[0][0][2]); ch = [(0,0,0,0)]*14; data = b''
    if name.startswith('Town'): slot, k, q = streams[0][0]; streams[0][0] = (slot, k, np.round(np.asarray(q)*1024)/1024) # 1mmより細かい端数は、見た目に出ないのに、ダウンロードを大きくする
    for s, at in enumerate(streams):
        data += b'\0'*(-len(data) % 16); o = 0; cols = []
        for slot, k, a in at: a = np.asarray(a); assert len(a) == n; ch[slot] = (s, o, FMT[k][0], a.shape[1]); e = enc(a, k).reshape(n, -1); cols.append(np.frombuffer(e.tobytes(), 'u1').reshape(n, -1)); o += cols[-1].shape[1]; assert o % 4 == 0
        data += np.concatenate(cols, 1).tobytes()
    p = np.asarray(streams[0][0][2], 'f4'); t = np.asarray(t); big = n > 65535; lo, hi = p.min(0), p.max(0); aabb = lambda i: f'{i}m_Center: {v3((lo+hi)/2)}\n{i}m_Extent: {v3((hi-lo)/2)}\n'; chs = ''.join(f'    - stream: {s}\n      offset: {o}\n      format: {f_}\n      dimension: {d}\n' for s, o, f_, d in ch); bones = '  m_BindPose: []\n  m_BoneNameHashes: \n  m_RootBoneNameHash: 0\n  m_BonesAABB: []\n'
    if skin:
        B, paths, bb = skin; bones = '  m_BindPose:\n'+''.join('  - '+'\n    '.join(f'e{i}{j}: {f(M[i,j])}' for i in range(4) for j in range(4))+'\n' for M in B)+'  m_BoneNameHashes: '+b''.join(zlib.crc32(q.encode()).to_bytes(4, 'little') for q in paths).hex()+f'\n  m_RootBoneNameHash: {zlib.crc32(paths[0].encode())}\n  m_BonesAABB:\n'+''.join(f'  - m_Min: {v3(a)}\n    m_Max: {v3(b)}\n' for a, b in bb)
    def sub(i): q = split[i]; a, b = int(q.min()), int(q.max()); lo, hi = p[a:b+1].min(0), p[a:b+1].max(0); return f'  - serializedVersion: 2\n    firstByte: {sum(x.size for x in split[:i])*(4 if big else 2)}\n    indexCount: {q.size}\n    topology: 0\n    baseVertex: 0\n    firstVertex: {a}\n    vertexCount: {b-a+1}\n    localAABB:\n      m_Center: {v3((lo+hi)/2)}\n      m_Extent: {v3((hi-lo)/2)}\n'
    num = lambda k, r=True: f'    {k}:\n      m_NumItems: 0\n'+('      m_Range: 0\n      m_Start: 0\n' if r else '')+'      m_Data: \n      m_BitSize: 0\n'
    w(f'Models/{name}.asset', f'%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!43 &4300000\nMesh:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {name}\n  serializedVersion: 11\n  m_SubMeshes:\n'+''.join(sub(i) for i in range(len(split)))
      +'  m_Shapes:\n    vertices: []\n    shapes: []\n    channels: []\n    fullWeights: []\n'+bones+'  m_VariableBoneCountWeights:\n    m_Data: \n'
      +f'  m_MeshCompression: 0\n  m_IsReadable: 0\n  m_KeepVertices: 0\n  m_KeepIndices: 0\n  m_IndexFormat: {int(big)}\n  m_IndexBuffer: {t.astype("<u4" if big else "<u2").tobytes().hex()}\n  m_VertexData:\n    serializedVersion: 3\n    m_VertexCount: {n}\n    m_Channels:\n{chs}    m_DataSize: {len(data)}\n    _typelessdata: {data.hex()}\n'
      +'  m_CompressedMesh:\n'+num('m_Vertices')+num('m_UV')+num('m_Normals')+num('m_Tangents')+num('m_Weights', False)+num('m_NormalSigns', False)+num('m_TangentSigns', False)+num('m_FloatColors')+num('m_BoneIndices', False)+num('m_Triangles', False)
      +'    m_UVInfo: 0\n  m_LocalAABB:\n'+aabb('    ')+'  m_MeshUsageFlags: 0\n  m_CookingOptions: 30\n  m_BakedConvexCollisionMesh: \n  m_BakedTriangleCollisionMesh: \n  m_MeshMetrics[0]: 1\n  m_MeshMetrics[1]: 1\n  m_MeshOptimizationFlags: 1\n  m_StreamData:\n    serializedVersion: 2\n    offset: 0\n    size: 0\n    path: \n')
    meta(f'Models/{name}.asset', extra='  mainObjectFileID: 4300000\n'); stats[0] += n; stats[1] += len(t)

shutil.rmtree(A/'Models', ignore_errors=True); shutil.rmtree(A/'Textures', ignore_errors=True); meta('Models', 'DefaultImporter', folder=True); mref = lambda n: f'{{fileID: 4300000, guid: {guid(n+".asset")}, type: 2}}'
TOWN = np.load('town_out.npz'); CH = [tuple(map(str, r)) for r in TOWN['list']]
for n, mt, k in CH:
    g = lambda c: TOWN[f'{n}/{c}']; at = [(0,'f4',g('P')), (1,'n1',np.c_[g('N'), g('G')])]       # 法線の4つ目の数は、地面の印
    if mt == 'Foliage': at += [(3,'u1',np.c_[g('C')[:,:3]/1.5, g('C')[:,3]]), (4,'u2',g('U'))]
    elif mt == 'Props': at += [(2,'n1',g('X')), (4,'u2',g('U')), (5,'u2',g('V'))]
    else: at += [(4,'f4',g('U')), (5,'u2',g('V'))]
    write_mesh('Town'+n, [at], g('T'))
# 人物: 骨の付いた1つの体。骨の並びはすべての体で同じ
# ロビーで選べる5人のゾンビ: 名前、モデル、原型、服の数 (最初の1つは遊ぶ人が使い、残りはほかのゾンビが使う)、体力、攻撃力、速さ (%)、スキル (Skill.cs の SkillKind)、日本語の名前。
# プレイヤーも、ほかのゾンビも、必ずこの強さになる。1対1を総当たりで模擬して、だれを選んでも勝ち目が同じくらいになるように決めた。
# 倒すのに必要な攻撃の回数が1回変わるだけで、ほとんど必ず片方が勝つようになるので、少しだけ変えるときも確かめること
CHARACTERS = [('FIREFIGHTER', 'ZombieFirefighter', 'zombie_fire', 2, 165, 31, 95, 'Axe', '消防士'), ('POLICE OFFICER', 'ZombiePolice', 'zombie_police', 2, 145, 36, 100, 'Pistol', '警察官'), ('OFFICE WORKER', 'ZombieOffice', 'zombie_office', 2, 145, 35, 105, 'Cards', 'サラリーマン'),
              ('CIVILIAN A', 'ZombieCivilianA', 'zombie_a', 3, 150, 34, 100, 'Spit', '一般人A'), ('CIVILIAN B', 'ZombieCivilianB', 'zombiew_b', 3, 147, 34, 103, 'Scream', '一般人B')]
EVOLVE = {2: 3, 3: 6}; EVOLVED = [f'Level{EVOLVE[s]}' for s in evolve.STAGES]      # 見た目が進化する段階 (evolve.py) と、そのレベル
BODY = {'HumanMan': 'man', 'HumanWoman': 'woman', **{c[1]: c[2] for c in CHARACTERS}}; LOC = [J[i]-(J[p] if p >= 0 else 0) for i, p in enumerate(PAR)]; path = anims.path
for n, k, stage in [(n, k, 1) for n, k in BODY.items()]+[(c[1]+e, c[2], s) for c in CHARACTERS for e, s in zip(EVOLVED, evolve.STAGES)]:
    d = dict(np.load(k+'_lo.npz')); assert [str(x) for x in d['names']] == NAMES and np.allclose(d['J'], J); grown = [d['T']]
    if stage > 1:       # 太らせた体に、骨や爪をつなげる。材質は2つになる
        g = evolve.growth(stage); m = len(d['P']); grown.append(g['T']+m); d.update(P=np.r_[evolve.bulk(d['P'], stage), g['P']], N=np.r_[d['N'], g['N']], U=np.r_[d['U'], g['U']], X=np.r_[d['X'], np.zeros((len(g['P']),4))], B=np.r_[d['B'], g['B']], W=np.r_[d['W'], g['W']], T=np.concatenate(grown))
    P, W, B = d['P'], d['W'], d['B']; W = np.where(W < .004, 0, W); W = W/W.sum(1, keepdims=True); inv = [np.block([[np.eye(3), -j[:,None]], [np.zeros((1,3)), np.ones((1,1))]]) for j in J]; bb = []
    for i in range(len(NAMES)): m = ((B == i) & (W > 0)).any(1); q = P[m]@inv[i][:3,:3].T+inv[i][:3,3]; bb.append((q.min(0), q.max(0)) if m.any() else (np.zeros(3), np.zeros(3)))
    N, X, T = d['N'].astype(float).copy(), d['X'].astype(float).copy(), d['T']; fn = np.cross(P[T[:,1]]-P[T[:,0]], P[T[:,2]]-P[T[:,0]]); s = np.zeros_like(N); [np.add.at(s, T[:,i], fn) for i in range(3)]; ln = lambda a: np.linalg.norm(a, axis=1, keepdims=True); m = ln(N)[:,0] < .5; N[m] = s[m]; N[ln(N)[:,0] < 1e-12] = [0,1,0]; N /= ln(N)      # つぶれた面だけに使われる頂点は、法線を周りの面から決める
    x = X[:,:3]-N*(X[:,:3]*N).sum(1)[:,None]; m = ln(x)[:,0] < 1e-3; x[m] = np.cross(N[m], [.31,.52,.79]); X[:,:3] = x/ln(x); X[:,3] = np.where(X[:,3] < 0, -1, 1); write_mesh(n, [[(0,'f4',P),(1,'f4',N),(2,'f4',X)],[(4,'f4',d['U'])],[(12,'f4',W),(13,'i4',B)]], grown if stage > 1 else d['T'], (inv, [path(i) for i in range(len(NAMES))], bb))

# 武器
for n in ('Bat','Gun','Axe','Pistol'): P, N, T = getattr(weapon, n.lower())(); write_mesh(n, [[(0,'f4',P),(1,'f4',N)]], T)

# 落ちている物: (種類、戻る体力かもらえる経験値か効いている秒数、1試合に町のどこかへ置く数、そのほかに人間が守っている建物の中へ置く数)。場所は layout.py の ITEMS と GUARDED から選ぶ
ITEMS = [('Tonic', 50, 15, 7), ('Brain', 5, 17, 5), ('Syringe', 30, 3, 5), ('Shield', 30, 3, 5)]; ITEMKIND = [k.strip() for k in re.search(r'enum ItemKind\s*\{(.*?)\}', (A/'Scripts/Item.cs').read_text(encoding='utf-8'))[1].split(',')]
for n, *_ in ITEMS: P, N, C, U, T = items.model(n); write_mesh(n, [[(0,'f4',P),(1,'n1',np.c_[N, np.zeros(len(N))]),(3,'u1',C),(4,'f4',U)]], T)

# ---- テクスチャ ----
def smoke(n=256):
    """ガスのもやの模様。上下左右がつながる、白黒のむら。"""
    g = np.random.default_rng(8); q = np.hypot(*np.meshgrid(np.fft.fftfreq(n)*n, np.fft.fftfreq(n)*n)); a = np.real(np.fft.ifft2(np.fft.fft2(g.standard_normal((n,n)))*np.where((q >= 1) & (q < 60), np.maximum(q, 1)**-1.55, 0))); lo, hi = np.percentile(a, (1, 99)); return Image.fromarray((np.clip((a-lo)/(hi-lo), 0, 1)*255+.5).astype('u1'))
# ガスがせまくなる予定: (動き出すまでの秒数、せまくなる秒数、終わったときの安全な範囲の半径m、中にいると1秒に減る体力)。全部足した時間に、必ず終わる。たいていは、それより1分ほど早く決着がつく
GAS = [(55,50,56,3), (35,40,36,5), (30,35,22,8), (20,30,10,12), (15,35,0,20)]
WEBTEX = '''  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {size}
    resizeAlgorithm: 0
    textureFormat: {web}
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
'''
# npot: 2の累乗でない絵の扱い。1=近い大きさへ縮める 2=大きいほうへ広げる。0 (そのまま) にすると圧縮されず、1枚で42MBになる
def texture(n, src, repeat=False, alpha=False, normal=False, srgb=True, mips=True, cover=False, size=2048, aniso=4, quality=1, npot=1, web=None):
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
  nPOTScale: {npot}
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
{'' if web is None else WEBTEX.format(size=size, web=web)}  userData: 
  assetBundleName: 
  assetBundleVariant: 
''')
meta('Textures', 'DefaultImporter', folder=True); OLD = lambda n: Image.open(f'tiles/{n}.png')
texture('Props', 'Props.png', size=4096, npot=2, web=51); texture('PropsNormal', 'PropsN.png', normal=True);   # 51 = ASTC 8x8
texture('Foliage', 'Foliage.png', alpha=True, cover=True, aniso=2); texture('LightGround', 'LightGround.png', mips=False, aniso=1, size=4096, npot=0); texture('LightProps', 'LightProps.png', mips=False, aniso=1, size=4096, npot=0)
for n in ('Grass','Asphalt','Concrete','WoodFloor','Siding','Wallpaper'): texture(n, f'tiles/{n}.png', repeat=True)
texture('Smoke', smoke(), repeat=True, srgb=False, size=256); texture('MiniMap', minimap.draw(), aniso=1, web=50); texture('Title', 'Title.png', alpha=True, mips=False, size=1024, aniso=1, quality=2)
Image.open('Title.png').save(A/'WebGLTemplates/Landscape/logo.webp', quality=86, method=6); meta('WebGLTemplates/Landscape/logo.webp', 'DefaultImporter')     # 読み込み中のページに出す
TOWNMAT = list(dict.fromkeys(mt for _, mt, _ in CH if mt != 'Foliage')); LIT = lambda n: 'LightProps' if L.tile(n) in ('Siding','Wallpaper','Props') else 'LightGround'
a = np.asarray(OLD('Decals')).astype(float).copy(); h = a.shape[0]//2; b = a[:h,h:]; b[...,:3] = b[...,:3]*[.62,.55,.55]; texture('Decals', Image.fromarray(np.clip(a, 0, 255).astype('u1')), alpha=True)
SKIN = [('HumanMan','man',(1,2,3,4,5)),('HumanWoman','woman',(1,2,3))]+[(m, k, range(1, n+1)) for _, m, k, n, *_ in CHARACTERS]      # HumanMan4はバット、HumanMan5は銃を持った人間
for n, k, looks in SKIN:
    s = 512; texture(n+'Normal', Image.open(k+'_n.png').convert('RGB').resize((s,s), Image.LANCZOS), normal=True, size=s, aniso=2)
    for i in looks: c = np.asarray(Image.open(f'{k}{i}.png')).astype(float); c = c[...,:3]*(.35+.65*c[...,3:]/255); texture(n+str(i), Image.fromarray(np.clip(c, 0, 255).astype('u1')).resize((s,s), Image.LANCZOS), size=s, aniso=2)

for a, k in zip(evolve.textures(), ('','Glow')): texture(evolve.TEX+k, Image.fromarray(a), size=256, aniso=2)          # 進化した体に生える物と、その光る所

# ---- 陰影の計算 (シェーダー) と素材 ----
meta('Shaders', 'DefaultImporter', folder=True)
meta('Shaders/Sight.hlsl', 'ShaderIncludeImporter'); meta('Shaders/Bars.hlsl', 'ShaderIncludeImporter')
for n in ('Town','Foliage','Glow','Gas','GasMap','Item','Bars'): meta(f'Shaders/{n}.shader', 'ShaderImporter', '  defaultTextures: []\n  nonModifiableTextures: []\n  preprocessorOverride: 0\n')
for p in (A/'Materials').iterdir(): p.unlink()
base = subprocess.run(['git','-C',REPO,'show','8d84162:ZombieGame/Assets/Materials/Jacket.mat'], capture_output=True, text=True, check=True).stdout; tref = lambda n: f'{{fileID: 2800000, guid: {guid(n+".png")}, type: 3}}' if n else '{fileID: 0}'
def custom(n, sh, tex, fl, kw=(), queue=-1, colors={}):
    b = base[base.index('--- !u!21'):]; b = b.replace('m_Name: Jacket', 'm_Name: '+n); b = re.sub(r'm_Shader: .*', f'm_Shader: {{fileID: 4800000, guid: {guid(sh+".shader")}, type: 3}}', b); b = re.sub(r'  stringTagMap:\n(    .*\n)+  disabledShaderPasses:\n(  - .*\n)+', '  stringTagMap: {}\n  disabledShaderPasses: []\n', b); kw and (b := b.replace('m_ValidKeywords: []', 'm_ValidKeywords:'+''.join('\n  - '+k for k in kw))); b = b.replace('m_CustomRenderQueue: -1', f'm_CustomRenderQueue: {queue}')
    b = b[:b.index('    m_TexEnvs:')]+('    m_TexEnvs:\n' if tex else '    m_TexEnvs: []\n')+''.join(f'    - {k}:\n        m_Texture: {tref(v)}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n' for k, v in sorted(tex.items()))+'    m_Ints: []\n    m_Floats:'+('\n' if fl else ' []\n')+''.join(f'    - {k}: {v}\n' for k, v in sorted(fl.items()))+('    m_Colors:\n'+''.join(f'    - {k}: {{r: {c[0]}, g: {c[1]}, b: {c[2]}, a: 1}}\n' for k, c in colors.items()) if colors else '    m_Colors: []\n')+'  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n'
    w(f'Materials/{n}.mat', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+b); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
for n in TOWNMAT:
    bump = n == 'Props'; clear = n == 'Decals'; custom(n, 'Town', {'_BaseMap': L.tile(n), '_BumpMap': 'PropsNormal' if bump else None, '_LightTex': LIT(n)}, {'_UseBump': int(bump), '_LightScale': 1.5, '_SrcBlend': 5 if clear else 1, '_DstBlend': 10 if clear else 0, '_ZWrite': int(not clear)}, ['_NORMALMAP'] if bump else [], queue=3000 if clear else -1, colors={'_Tint': L.TINT[n][1] if n in L.TINT else (1,1,1)})
custom('Foliage', 'Foliage', {'_BaseMap': 'Foliage'}, {'_Cutoff': .45, '_Wind': .035}); custom('Glow', 'Glow', {}, {'_Intensity': 1.6}); custom('Item', 'Item', {}, {'_Glow': .5, '_Turn': 1.3, '_Bob': .05})
custom('Gas', 'Gas', {'_BaseMap': 'Smoke'}, {'_Density': .34, '_WallHeight': 3.4}, queue=3050, colors={'_BaseColor': (.36,.34,.12), '_TopColor': (.86,.80,.46), '_EdgeColor': (.95,.86,.3)}); custom('GasMap', 'GasMap', {}, {}, colors={'_BaseColor': (.86,.72,.16), '_EdgeColor': (1,1,1)}); custom('Bars', 'Bars', {}, {})
def person(n, tex, nm):
    s = base.replace('m_Name: Jacket', 'm_Name: '+n).replace('&-927252573079854391', '&-'+str(int(guid(n+'/v')[:14], 16)))
    def one(a, b): nonlocal s; k = re.subn(a, b, s, flags=re.M); assert k[1] == 1, (n, a, k[1]); s = k[0]
    for t, v in (('_BaseMap', tex), ('_MainTex', tex), ('_BumpMap', nm)): one(rf'(    - {t}:\n        m_Texture: )\{{fileID: 0\}}', rf'\g<1>{tref(v)}')
    for c in ('_BaseColor', '_Color'): one(rf'- {c}: \{{.*?\}}', f'- {c}: {{r: 1, g: 1, b: 1, a: 1}}')
    one(r'- _Smoothness: .*', '- _Smoothness: 0.15'); one(r'm_ValidKeywords: \[\]', 'm_ValidKeywords:\n  - _NORMALMAP'); w(f'Materials/{n}.mat', s); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
for n, k, looks in SKIN: [person(n+str(i), n+str(i), n+'Normal') for i in looks]
mat = lambda n: f'{{fileID: 2100000, guid: {guid(n+".mat")}, type: 2}}'
def plain(n, c, smooth):
    """1色だけの、武器の材質。"""
    s = base.replace('m_Name: Jacket', 'm_Name: '+n).replace('&-927252573079854391', '&-'+str(int(guid(n+'/v')[:14], 16))); s = re.sub(r'- (_BaseColor|_Color): \{.*?\}', lambda m: '- %s: {r: %s, g: %s, b: %s, a: 1}' % (m[1], *c), s); s = re.sub(r'- _Smoothness: .*', f'- _Smoothness: {smooth}', s); w(f'Materials/{n}.mat', s); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
plain('Bat', (.62,.42,.24), .3); plain('GunWood', (.44,.27,.15), .4); plain('GunIron', (.17,.18,.2), .55)
def growth_material(n):
    """進化した体に生える物。こぶと目が、自分で光る。"""
    s = base.replace('m_Name: Jacket', 'm_Name: '+n).replace('&-927252573079854391', '&-'+str(int(guid(n+'/v')[:14], 16)))
    def one(a, b): nonlocal s; k = re.subn(a, b, s, flags=re.M); assert k[1] == 1, (n, a, k[1]); s = k[0]
    for t, v in (('_BaseMap', n), ('_MainTex', n), ('_EmissionMap', n+'Glow')): one(rf'(    - {t}:\n        m_Texture: )\{{fileID: 0\}}', rf'\g<1>{tref(v)}')
    for c, v in (('_BaseColor', 1), ('_Color', 1), ('_EmissionColor', 1.1)): one(rf'- {c}: \{{.*?\}}', f'- {c}: {{r: {v}, g: {v}, b: {v}, a: 1}}')
    one(r'- _Smoothness: .*', '- _Smoothness: 0.35'); one(r'm_ValidKeywords: \[\]', 'm_ValidKeywords:\n  - _EMISSION'); one(r'm_LightmapFlags: .*', 'm_LightmapFlags: 2'); w(f'Materials/{n}.mat', s); meta(f'Materials/{n}.mat', extra='  mainObjectFileID: 2100000\n')
growth_material(evolve.TEX)
WEAPON = {'Bat': (BAT, ('Bat',)), 'Gun': (GUN, ('GunWood','GunIron')), 'Axe': (BAT, ('GunWood','GunIron')), 'Pistol': (PISTOL, ('GunWood','GunIron'))}          # 右手から見た位置と向き、材質
BACK = {'Gun': ((-.09,-.15,-.345), (-60,90,0)), 'Axe': ((-.125,-.19,-.345), (-60,90,0))}          # 背負っているときの、胸から見た位置と向き。荷物の上に、斜めに掛ける
HOLSTER = ((.178,.055,-.03), (90,0,0))          # 腰に下げた拳銃の、腰の骨から見た位置と向き

anims.write(w, meta, guid)

# ---- 効果音 ----
meta('Sounds', 'DefaultImporter', folder=True); KINDS = [k.strip() for k in re.search(r'enum SoundKind\s*\{(.*?)\}', (A/'Scripts/SoundPlayer.cs').read_text(encoding='utf-8'), re.S)[1].split(',')]; assert set(KINDS) == set(sounds.LOUD); kind = KINDS.index
for p in (A/'Sounds').glob('*.wav'): w(f'Sounds/{p.name}.meta', f'fileFormatVersion: 2\nguid: {guid(p.name)}\nAudioImporter:\n  externalObjects: {{}}\n  serializedVersion: 8\n  defaultSettings:\n    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 1\n    quality: 1\n    conversionMode: 0\n    preloadAudioData: 1\n  platformSettingOverrides: {{}}\n  forceToMono: 0\n  normalize: 1\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 1\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
meta('Fonts', 'DefaultImporter', folder=True); meta('Fonts/OFL.txt', 'TextScriptImporter'); w('Fonts/Japanese.ttf.meta', f'''fileFormatVersion: 2
guid: {guid('Japanese.ttf')}
TrueTypeFontImporter:
  externalObjects: {{}}
  serializedVersion: 4
  fontSize: 16
  forceTextureCase: -2
  characterSpacing: 0
  characterPadding: 1
  includeFontData: 1
  fontNames:
  - M PLUS 1p ExtraBold
  fallbackFontReferences: []
  customCharacters: 
  fontRenderingMode: 0
  ascentCalculationMode: 1
  useLegacyBoundsCalculation: 0
  shouldRoundAdvanceValue: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
''')
meta('Music', 'DefaultImporter', folder=True); w('Music/Lobby.ogg.meta', (A/'Sounds/Begin.wav.meta').read_text().replace(guid('Begin.wav'), guid('Lobby.ogg')).replace('preloadAudioData: 1', 'preloadAudioData: 0').replace('normalize: 1', 'normalize: 0').replace('loadInBackground: 0', 'loadInBackground: 1').replace('3D: 1', '3D: 0'))       # 曲は、試合の間はメモリに置かない
def recording(p):
    with wave.open(str(p)) as r: return np.frombuffer(r.readframes(r.getnframes()), '<i2')/32767
def sound(k):
    """1種類の音: 録音の一覧と、ちょうどよい大きさ (sounds.played) で聞こえるようにする音量。"""
    ps = sorted(p for p in (A/'Sounds').glob(k+'*.wav') if re.fullmatch(k+r'\d*', p.stem)); assert ps, k; v = 10**((sounds.played(k)-max(sounds.loudness(recording(p)) for p in ps))/20); return f'  - kind: {kind(k)}\n    clips:\n'+''.join(f'    - {{fileID: 8300000, guid: {guid(p.name)}, type: 3}}\n' for p in ps)+f'    volume: {f(min(v, 1))}\n'
def areas(*names):
    """地面の四角を、できるだけ大きくつなげた一覧。足音を変えるために使う。"""
    R = []
    for n in names: P = np.round(np.asarray(L.MESH[n][0].arrays()[0], float), 3); R += [(*np.minimum(P[i], P[i+2])[[0,2]], *np.maximum(P[i], P[i+2])[[0,2]]) for i in range(0, len(P), 4)]
    def join(a, b): return (*np.minimum(a[:2], b[:2]), *np.maximum(a[2:], b[2:])) if (a[0] == b[0] and a[2] == b[2] and (a[1] <= b[3] and b[1] <= a[3])) or (a[1] == b[1] and a[3] == b[3] and (a[0] <= b[2] and b[0] <= a[2])) else None
    while (hit := next(((a, b, c) for i, a in enumerate(R) for b in R[:i] if (c := join(a, b))), None)): R.remove(hit[0]); R.remove(hit[1]); R.append(hit[2])
    return ''.join(f'\n  - serializedVersion: 2\n    x: {f(a)}\n    y: {f(b)}\n    width: {f(c-a)}\n    height: {f(d-b)}' for a, b, c, d in sorted(R))

# ---- シーンとプレハブの部品 ----
HEAD = '  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n'
scene = (A/'Scenes/Main.unity').read_text(encoding='utf-8'); RD = subprocess.run(['git','-C',REPO,'show','731c172:ZombieGame/Assets/Scenes/Main.unity'], capture_output=True, text=True, check=True).stdout
rend = re.search(r'^--- !u!23 &100022\n(.*?)(?=^--- )', RD, re.M|re.S)[1]; boxy = re.search(r'^--- !u!65 &\d+\n(.*?)(?=^--- )', RD, re.M|re.S)[1]; capy = re.search(r'^--- !u!136 &\d+\n(.*?)(?=^--- )', RD, re.M|re.S)[1]
def comp(cls, i, body): return f'--- !u!{cls} &{i}\n{body}'
def gobj(i, name, comps, layer=0, static=0, tag='Untagged', active=1): return comp(1, i, f'GameObject:\n{HEAD}  serializedVersion: 6\n  m_Component:\n'+''.join(f'  - component: {{fileID: {c}}}\n' for c in comps)+f'  m_Layer: {layer}\n  m_Name: {name}\n  m_TagString: {tag}\n  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: {static}\n  m_IsActive: {active}\n')
def trans(i, g, pos, r, kids, father, scale=1.): return comp(4, i, f'Transform:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  serializedVersion: 2\n  m_LocalRotation: {quat(*r)}\n  m_LocalPosition: {v3(pos)}\n  m_LocalScale: {v3((scale,)*3)}\n  m_ConstrainProportionsScale: 0\n'+('  m_Children:\n'+''.join(f'  - {{fileID: {k}}}\n' for k in kids) if kids else '  m_Children: []\n')+f'  m_Father: {{fileID: {father}}}\n  m_LocalEulerAnglesHint: {v3(r)}\n')
def mfilter(i, g, n): return comp(33, i, f'MeshFilter:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  m_Mesh: {mref(n)}\n')
def mrender(i, g, mt, shadow=True): s = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', rend); s = re.sub(r'm_Materials:\n  - \{.*?\}', 'm_Materials:'+''.join(f'\n  - {mat(q)}' for q in ((mt,) if isinstance(mt, str) else mt)), s); return comp(23, i, s.replace('m_CastShadows: 1', f'm_CastShadows: {int(shadow)}'))
def collider(i, g, c):
    k, s, ce = c; b = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', boxy if k == 'box' else capy); b = re.sub(r'm_Center: \{.*?\}', 'm_Center: '+v3(ce), b)
    if k == 'box': return comp(65, i, re.sub(r'm_Size: \{.*?\}', 'm_Size: '+v3(s), b))
    return comp(136, i, re.sub(r'm_Height: .*', 'm_Height: '+f(s[1]), re.sub(r'm_Radius: .*', 'm_Radius: '+f(s[0]), b)))
def mono(i, g, sg, fields): return comp(114, i, f'MonoBehaviour:\n{HEAD}  m_GameObject: {{fileID: {g}}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {{fileID: 11500000, guid: {sg}, type: 3}}\n  m_Name: \n  m_EditorClassIdentifier: \n{fields}')
r1 = lambda i: f'{{fileID: {i}}}'
def skinned(i, g, n, mt, bones, root): b = re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', rend); b = re.sub(r'(m_Materials:\n  - )\{.*?\}', rf'\g<1>{mat(mt)}', b); b = b.replace('MeshRenderer:\n', 'SkinnedMeshRenderer:\n', 1); b = re.sub(r'  m_AdditionalVertexStreams: .*\n', '', b); return comp(137, i, b+f'  serializedVersion: 2\n  m_Quality: 0\n  m_UpdateWhenOffscreen: 0\n  m_SkinnedMotionVectors: 1\n  m_Mesh: {mref(n)}\n  m_Bones:\n'+''.join(f'  - {r1(k)}\n' for k in bones)+f'  m_BlendShapeWeights: []\n  m_RootBone: {r1(root)}\n  m_AABB:\n    m_Center: {{x: 0, y: 0, z: 0}}\n    m_Extent: {{x: 1.3, y: 1.3, z: 1.3}}\n  m_DirtyAABB: 0\n')
def body(ids, father, mesh_, mt, ctrl, arm=None, spare=None, tools=False):
    """関節の階層と、それに合わせて曲がる体を書き出す。armは手に持つ武器、spareは背負っていて、armと持ち替える武器。toolsなら、ゾンビがスキルで使う道具を付ける。どれを見せるかは、キャラクターに合わせてゲームが決める。"""
    carried = [(arm, arm, 'Right Hand', WEAPON[arm][0], 1)] if arm else []          # (名前, 形, 骨, 位置と向き, 最初から見えるか)
    if spare: carried += [(spare, spare, 'Right Hand', WEAPON[spare][0], 0), (arm+' Back', arm, 'Chest', BACK[arm], 0), (spare+' Back', spare, 'Chest', BACK[spare], 1)]
    if tools: carried += [('Axe', 'Axe', 'Right Hand', WEAPON['Axe'][0], 0), ('Axe Back', 'Axe', 'Chest', BACK['Axe'], 0), ('Pistol', 'Pistol', 'Right Hand', WEAPON['Pistol'][0], 0), ('Pistol Holster', 'Pistol', 'Hips', HOLSTER, 0)]
    o = [gobj(ids('Body'), 'Body', [ids('Body/T'), ids('Body/A')], 2), trans(ids('Body/T'), ids('Body'), (0,0,0), (0,0,0), [ids('Hips/T'), ids('Model/T')], father), anims.animator(ids('Body/A'), ids('Body'), guid(ctrl+'.controller'))]
    for i, j in enumerate(NAMES): o += [gobj(ids(j), j, [ids(j+'/T')], 2), trans(ids(j+'/T'), ids(j), LOC[i], (0,0,0), [ids(NAMES[k]+'/T') for k in range(len(NAMES)) if PAR[k] == i]+[ids(q[0]+'/T') for q in carried if q[2] == j], ids((NAMES[PAR[i]] if PAR[i] >= 0 else 'Body')+'/T'))]
    for q, shape, bone, at, on in carried:
        tip = {'Gun': weapon.MUZZLE, 'Pistol': weapon.PISTOL_MUZZLE}.get(q); o += [gobj(ids(q), q, [ids(f'{q}/{x}') for x in 'TFR'], 2, active=on), trans(ids(q+'/T'), ids(q), *at, [ids('Muzzle/T')]*bool(tip), ids(bone+'/T')), mfilter(ids(q+'/F'), ids(q), shape), mrender(ids(q+'/R'), ids(q), WEAPON[shape][1])]
        if tip: o += [gobj(ids('Muzzle'), 'Muzzle', [ids('Muzzle/T')], 2), trans(ids('Muzzle/T'), ids('Muzzle'), tip, (0,0,0), [], ids(q+'/T'))]
    return ''.join(o+[gobj(ids('Model'), 'Model', [ids('Model/T'), ids('Model/R')], 2), trans(ids('Model/T'), ids('Model'), (0,0,0), (0,0,0), [], ids('Body/T')), skinned(ids('Model/R'), ids('Model'), mesh_, mt, [ids(j+'/T') for j in NAMES], ids('Hips/T'))])
def animfields(ids, slow, fast, style): return fields(animator=r1(ids('Body/A')), model=r1(ids('Model/R')), hips=r1(ids('Hips/T')), chest=r1(ids('Chest/T')), neck=r1(ids('Neck/T')), head=r1(ids('Head/T')), toes=''.join(f'\n  - {r1(ids(s+" Toes/T"))}' for s in ('Left','Right')), slowestSpeed=slow, fastestSpeed=fast, style=style)

# ---- 人間とゾンビのプレハブ ----
pre = subprocess.run(['git','-C',REPO,'show','731c172:ZombieGame/Assets/Prefabs/Zombie.prefab'], capture_output=True, text=True, check=True).stdout; D = {int(i): (c, b) for c, i, b in re.findall(r'^--- !u!(\d+) &(-?\d+)\n(.*?)(?=^--- |\Z)', pre, re.M|re.S)}; old = lambda k: int(guid('Zombie.prefab/'+k)[:15], 16)
fields = lambda **k: ''.join(f'  {a}: {b}\n' for a, b in k.items())
def health(team, hp): return fields(team=('Zombie','Human').index(team), maxHealth=hp)
def fighter(ids, g, team, hp, attack, style=-1, arm=None, leap=None, skills=None, chosen=False, size=(1, 1)):
    """戦う全員に共通の部品: 体の動き、体力、殴る攻撃、倒れる動き、音。ゾンビはキャラクター、飛びつき、全部のスキル、レベル、吸い取りも。"""
    blow = 'Claw' if team == 'Zombie' else 'Bat' if arm else 'Punch'
    return mono(ids('anim'), g, guid('BodyAnimator.cs'), animfields(ids, *((.8, 5) if team == 'Zombie' else (1.3, 3.6)), style))+mono(ids('health'), g, guid('Health.cs'), health(team, hp))+mono(ids('attack'), g, guid('MeleeAttack.cs'), fields(**attack))+mono(ids('fall'), g, guid('DeathFall.cs'), fields(body=r1(ids('anim')), weapon=r1(ids(arm+'/T') if arm else 0)))+mono(ids('sounds'), g, guid('BodySounds.cs'), fields(body=r1(ids('anim')), chest=r1(ids('Chest/T')), weapon=r1(ids(arm+'/T') if arm else 0), swing=kind(blow+'Swing'), hit=kind(blow+'Hit')))+(mono(ids('leap'), g, guid('LeapAttack.cs'), fields(**leap))+''.join(mono(ids('skill'+k), g, guid(SKILLS[k]+'.cs'), fields(**skills[k], effect=r1(ids('glow')), held=r1(ids(k) if k in HUNG else 0), carried=r1(ids(HUNG[k]) if k in HUNG else 0), **({'head': r1(ids('Head/T'))} if k == 'Spit' else {'muzzle': r1(ids('Muzzle/T'))} if k == 'Pistol' else {}))) for k in SKILLS)+glow(ids, g)+mono(ids('level'), g, guid('ZombieLevel.cs'), fields(**LEVEL))+mono(ids('absorber'), g, guid('Absorber.cs'), fields(body=r1(ids('anim')), chest=r1(ids('Chest/T')), range=2.3, duration=1.6, healRate=1.5))+mono(ids('power'), g, guid('PowerUp.cs'), fields(attackRate=1.5, damageRate=.5))+mono(ids('character'), g, guid('ZombieBody.cs'), fields(roster=f'{{fileID: 11400000, guid: {guid("ZombieCharacters.asset")}, type: 2}}', isChosen=int(chosen), body=r1(ids('Body/T')), model=r1(ids('Model/R')), minScale=size[0], maxScale=size[1])) if leap else '')
SKILLS = {'Spit': 'SpitAttack', 'Axe': 'AxeRampage', 'Pistol': 'PistolAttack', 'Cards': 'CardThrow', 'Scream': 'ScreamAttack'}; HUNG = {'Axe': 'Axe Back', 'Pistol': 'Pistol Holster'}          # スキルの部品と、使っていない間に道具を掛けておく所
SKILLKIND = [k.strip() for k in re.search(r'enum SkillKind\s*\{(.*?)\}', (A/'Scripts/Skill.cs').read_text(encoding='utf-8'))[1].split(',')]; assert set(SKILLKIND) == set(SKILLS)
PARTS = ('anim','health','attack','fall','sounds'); LEAP = ('leap',*('skill'+k for k in SKILLS),'glow','level','absorber','power','character')       # ゾンビだけの部品: 飛びつき、スキルとその光、レベル、吸い取り、拾った物で強くなる、キャラクター
def remains(ids, g, exp): return mono(ids('remains'), g, guid('HumanRemains.cs'), fields(experience=exp, body=r1(ids('Body/T')), hips=r1(ids('Hips/T')), head=r1(ids('Head/T')), model=r1(ids('Model/R'))))
def prefab(name, looks, hp, npc, attack, team=None, arm=None, spare=None, gun=None, exp=0, leap=None, skills=None, size=(.94, 1.06)):
    team = team or name; parts = PARTS+('look',)*(not leap)+('noise',)+('remains',)*(exp > 0)+LEAP*bool(leap)+('gun','glow')*bool(gun)+('weapons',)*bool(spare)
    ids = lambda k: int(guid(f'{name}.prefab/{k}')[:15], 16); g = ids(name); take = lambda k: re.sub(r'm_GameObject: \{fileID: \d+\}', f'm_GameObject: {{fileID: {g}}}', D[old(k)][1]); ag = take('agent').replace('m_BaseOffset: 0\n', 'm_BaseOffset: -0.05\n'); assert '-0.05' in ag
    first = looks[0]; s = body(ids, ids('T'), first[0], first[1][0], name, arm, spare, tools=bool(leap))
    w(f'Prefabs/{name}.prefab', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+gobj(g, name, [ids(k) for k in ('T','cap','rb','agent','script')+parts], 2)+trans(ids('T'), g, (0,0,0), (0,0,0), [ids('Body/T')], 0)+comp(136, ids('cap'), take('cap'))+comp(54, ids('rb'), take('rb'))+comp(195, ids('agent'), ag)
      +mono(ids('script'), g, guid(team+'.cs'), fields(**npc, body=r1(ids('anim'))))+fighter(ids, g, team, hp, attack, arm=arm, leap=leap, skills=skills, size=size)+(remains(ids, g, exp) if exp else '')
      +mono(ids('noise'), g, guid('NoiseMaker.cs'), fields(body=r1(ids('anim')), walkRange=7, runRange=12, attackRange=18, shotRange=60))+(mono(ids('gun'), g, guid('GunAttack.cs'), fields(**gun, muzzle=r1(ids('Muzzle/T')), effect=r1(ids('glow'))))+glow(ids, g) if gun else '')+(mono(ids('weapons'), g, guid('WeaponSwitch.cs'), fields(duration=.45, gunInHands=r1(ids(arm)), gunOnBack=r1(ids(arm+' Back')), bladeInHands=r1(ids(spare)), bladeOnBack=r1(ids(spare+' Back')))) if spare else '')
      +('' if leap else mono(ids('look'), g, guid('BodyLook.cs'), f'  body: {r1(ids("Body/T"))}\n  model: {r1(ids("Model/R"))}\n  bodies:\n'+''.join(f'  - mesh: {mref(m)}\n    isWoman: {int("Woman" in m)}\n    outfits:\n'+''.join(f'    - {mat(q)}\n' for q in o) for m, o in looks)+f'  minScale: {size[0]}\n  maxScale: {size[1]}\n'))+s)
    meta(f'Prefabs/{name}.prefab', 'PrefabImporter'); return g, ids('T')
looks = lambda *n: [(k, [k+str(i) for i in (1,2,3)]) for k in n]; HUMAN = dict(hearing=.4, shoutDistance=8, waryTime=12, warySpeed=2, followRange=10, refugeDistance=16, moveDistance=45, viewDistance=9, viewAngle=150, senseDistance=2.5, wanderSpeed=1.3, wanderRadius=6, lungeSpeed=1.5, fleeBelow=1, fightSpeed=1.6, fleeSpeed=3.6, fleeDistance=7, fleeInterval=.3, calmTime=3, attackInterval=2, keepDistance=4.5, tooCloseToShoot=2.4, farEnoughToShoot=5.5)
glow = lambda ids, g: mono(ids('glow'), g, guid('GlowEffect.cs'), fields(material=mat('Glow')))
# キャラクターの一覧。だれになるかは、試合が始まるときに ZombieBody が決める
w('Prefabs/ZombieCharacters.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+comp(114, 11400000, f'MonoBehaviour:\n{HEAD}  m_GameObject: {{fileID: 0}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {{fileID: 11500000, guid: {guid("CharacterRoster.cs")}, type: 3}}\n  m_Name: ZombieCharacters\n  m_EditorClassIdentifier: \n  characters:\n'+''.join(f'  - name: {t}\n    japaneseName: {json.dumps(jp)}\n    mesh: {mref(m)}\n    evolved:\n'+''.join(f'    - {mref(m+e)}\n' for e in EVOLVED)+f'    isWoman: {int(k.startswith("zombiew"))}\n    outfits:\n'+''.join(f'    - {mat(m+str(i+1))}\n' for i in range(n))+f'    skill: {SKILLKIND.index(sk)}\n    health: {hp}\n    attack: {atk}\n    speed: {spd}\n' for t, m, k, n, hp, atk, spd, sk, jp in CHARACTERS)+'  evolveLevels:\n'+''.join(f'  - {v}\n' for v in EVOLVE.values())+'  evolveSizes:\n'+''.join(f'  - {evolve.SIZE[s]:g}\n' for s in EVOLVE)+f'  growth: {mat(evolve.TEX)}\n')); meta('Prefabs/ZombieCharacters.asset', extra='  mainObjectFileID: 11400000\n')
# ゾンビの体の強さ。体力と攻撃力は、キャラクターのもの (CHARACTERS) に置き換わる。ほかは、プレイヤーもほかのゾンビも必ず同じ物を使う。違うのは、動く速さと、攻撃のための長さだけ。人間の体力は、これより多くする
HP = 150; DAMAGE = 34; LEAP_POWER = 1.5; LEVEL = dict(goals=''.join(f'\n  - {v}' for v in (15, 20, 30, 40, 50)), healthGain=20, damageGain=16, speedGain=.05)
def skillset(player):
    """スキルの数値。威力、広さ、たまる回数は、遊ぶ人も敵ゾンビも同じ。敵ゾンビは、よける時間ができるように、放つまでを長くしてある。"""
    p = lambda a, b: a if player else b; one = lambda range, closest, windup, recovery, power, cooldown, stock=1, noise=0, **own: dict(range=range, closest=closest, windup=windup, recovery=recovery, power=power, cooldown=cooldown, stock=stock, noiseRange=noise, **own)
    return dict(Spit=one(p(8.5, 7.5), 3, p(.22, .5), p(.3, .55), 1, p(5, 6), speed=p(12, 9.5), lead=p(1, .5)),
                Axe=one(3.5, 0, p(.25, .7), 0, .8, p(14, 22), noise=18, duration=5, interval=p(.4, .7), reach=1.9, runRate=p(1.15, 1.1), damageRate=.6),
                Pistol=one(p(9, 8), 2.5, p(.14, .55), p(.24, .4), .65, p(5.5, 7), stock=3, noise=35, reach=12),
                Cards=one(p(7, 6), 1.3, p(.18, .5), p(.28, .5), .4, p(6, 5), cards=5, spread=26, speed=p(14, 11)),
                Scream=one(p(3.5, 3.2), 0, p(.3, .5), p(.25, .4), .6, p(8, 10), noise=28, radius=4.5, stunTime=1.2))
PRE = {'Zombie': prefab('Zombie', [(CHARACTERS[0][1], [CHARACTERS[0][1]+'2'])], HP, dict(viewDistance=9, viewAngle=120, senseDistance=1.5, wanderSpeed=.8, wanderRadius=5, lungeSpeed=3.6, chaseSpeed=4, memoryTime=6, angerTime=5, smellInterval=15, smellSpeed=1.6, quarrelDistance=2.5, huntDistance=6, leapDistance=2.2, skillDelay=2, foodDistance=8, tonicDistance=12, bonusDistance=5, safeDistance=4.5, alarmDistance=3), dict(range=1.2, windup=.5, duration=1, damage=DAMAGE), leap=dict(range=4, freeDistance=3, crouch=.45, flight=.45, recovery=.7, power=LEAP_POWER, cooldown=5.5, homing=0), skills=skillset(False)),
       'Human': prefab('Human', looks('HumanMan','HumanWoman'), 204, HUMAN, dict(range=1.2, windup=.4, duration=.9, damage=5), exp=10),
       'StrongHuman': prefab('StrongHuman', [('HumanMan', ['HumanMan4'])], 290, {**HUMAN, 'fleeBelow': .3, 'attackInterval': 1.4}, dict(range=1.5, windup=.45, duration=.95, damage=15), team='Human', arm='Bat', exp=20, size=(1.08, 1.12)),
       'Gunner': prefab('Gunner', [('HumanMan', ['HumanMan5'])], 204, {**HUMAN, 'viewDistance': 10, 'fleeBelow': .35, 'attackInterval': 1.4}, dict(range=1.5, windup=.45, duration=.95, damage=13), team='Human', arm='Gun', spare='Axe', gun=dict(range=9, reach=14, aimTime=1.1, lockTime=.3, reloadTime=.8, interval=3, damage=30), exp=20, size=(1, 1.04))}
t = (A/'Scripts/GameInput.cs.meta').read_text(); og = re.search(r'guid: (\w+)', t)[1]
for p in (A/'Scripts').glob('*.cs'): (A/f'Scripts/{p.name}.meta').exists() or w(f'Scripts/{p.name}.meta', t.replace(og, guid(p.name)))

# ---- シーン: 地形とプレイヤーの見た目を入れ替える ----
hd = re.match(r'%YAML.*?\n%TAG.*?\n', RD)[0]; docs = re.findall(r'^--- !u!(\d+) &(-?\d+)( stripped)?\n(.*?)(?=^--- |\Z)', RD, re.M|re.S); T = {i: b for c, i, s, b in docs if c == '4'}; gof = lambda b: re.search(r'm_GameObject: \{fileID: (\d+)', b)[1]
def under(i): r = []; [r.extend([k]+under(k)) for k, b in T.items() if re.search(rf'm_Father: \{{fileID: {i}\}}', b)]; return r
dead = {gof(T[i]) for i in under('100028')+under('100011')}|{'200001','200020','200021'}; keep = [(c, i, s, b) for c, i, s, b in docs if i not in dead and c != '1001' and not s and not ((g := re.search(r'm_GameObject: \{fileID: (\d+)', b)) and g[1] in dead)]
nid = [300000]; idmap = {}; CUT = 6      # 低く切って描いた壁のレイヤー (Cut Wall)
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
        kids.append(tr); out += [gobj(i, o['name'], cs, CUT*o['cut'], static=0), trans(tr, i, o['pos'], (o.get('rx', 0), o['ry'], 0), [], ti, o['scale'])]+parts
    out += [gobj(gi, g, [ti]), trans(ti, gi, (0,0,0), (0,0,0), kids, 100028)]
gi, ti = new(), new(); gids.append(ti); kids = []        # 見た目: 材質と場所ごとにまとめたメッシュ
for n, mt, k in CH: i, tr, a, b = new(), new(), new(), new(); kids.append(tr); out += [gobj(i, n, [tr, a, b]), trans(tr, i, (0,0,0), (0,0,0), [], ti), mfilter(a, i, 'Town'+n), mrender(b, i, mt, k in ('solid','tree'))]
out += [gobj(gi, 'Visuals', [ti]), trans(ti, gi, (0,0,0), (0,0,0), kids, 100028)]
# 登場人物
def instance(i, tr, pre, name, x, z, ry, father):
    g, t = PRE[pre]; ref = lambda k: f'{{fileID: {k}, guid: {guid(pre+".prefab")}, type: 3}}'; Q = [x.split(': ')[1] for x in quat(0, ry, 0).strip('{}').split(', ')]
    mods = [(g, 'm_Name', name)]+[(t, 'm_LocalPosition.'+a, f(v)) for a, v in zip('xyz', (x, 0, z))]+[(t, 'm_LocalRotation.'+a, v) for a, v in zip('xyzw', Q)]+[(t, 'm_LocalEulerAnglesHint.'+a, f(v)) for a, v in zip('xyz', (0, ry, 0))]
    return f'--- !u!1001 &{i}\nPrefabInstance:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_Modification:\n    serializedVersion: 3\n    m_TransformParent: {{fileID: {father}}}\n    m_Modifications:\n'+''.join(f'    - target: {ref(k)}\n      propertyPath: {p}\n      value: {v}\n      objectReference: {{fileID: 0}}\n' for k, p, v in mods)+f'    m_RemovedComponents: []\n    m_RemovedGameObjects: []\n    m_AddedGameObjects: []\n    m_AddedComponents: []\n  m_SourcePrefab: {{fileID: 100100000, guid: {guid(pre+".prefab")}, type: 3}}\n--- !u!4 &{tr} stripped\nTransform:\n  m_CorrespondingSourceObject: {ref(t)}\n  m_PrefabInstance: {{fileID: {i}}}\n  m_PrefabAsset: {{fileID: 0}}\n'
EXTRA = ('sight',)
def player_extra(ids, g): return mono(ids('sight'), g, guid('PlayerSight.cs'), fields(town=r1(100028)))
crowds = []
for name, spots in (('Humans', L.HUMANS), ('Zombies', L.ZOMBIES)):
    gi, ti = new(), new(); crowds.append(ti); ks = [(new(), new()) for _ in spots]; out += [gobj(gi, name, [ti]), trans(ti, gi, (0,0,0), (0,0,0), [q for _, q in ks], 0)]+[instance(a, b, pre, f'{re.sub("(?<=[a-z])(?=[A-Z])", " ", pre)} {n+1}', *p, ti) for n, ((a, b), (pre, *p)) in enumerate(zip(ks, spots))]
gi, ti = new(), new(); crowds.append(ti); ks = []; v3s = lambda P: '\n'+'\n'.join('  - '+v3(q) for q in P)          # 立てこもる家と、外を歩く人の行き先
for h in L.SHELTERS:
    i, tr, k = new(), new(), new(); ks.append(tr); x0, z0, x1, z1 = h['box']; mid = ((x0+x1)/2, (z0+z1)/2); at = lambda p: (p[0]-mid[0], 0, p[1]-mid[1])
    out += [gobj(i, h['name'], [tr, k]), trans(tr, i, (mid[0], 0, mid[1]), (0,0,0), [], ti), mono(k, i, guid('Shelter.cs'), fields(size=f'{{x: {f(x1-x0)}, y: {f(z1-z0)}}}', door=v3(at(h['door'])), porch=v3(at(h['porch'])), posts=v3s(map(at, h['posts']))))]
out += [gobj(gi, 'Shelters', [ti]), trans(ti, gi, (0,0,0), (0,0,0), ks, 0)]
gi, ti, k = new(), new(), new(); crowds.append(ti); out += [gobj(gi, 'Walk Places', [ti, k]), trans(ti, gi, (0,0,0), (0,0,0), [], 0), mono(k, gi, guid('WalkPlaces.cs'), fields(places=v3s((x, 0, z) for x, z in L.WALKS)))]
pg, pt, pv = new(), new(), new(); out += [body(pl, 100011, CHARACTERS[0][1], CHARACTERS[0][1]+'1', 'Zombie', tools=True), fighter(pl, 100010, 'Zombie', HP, dict(range=1.5, windup=.2, duration=.6, damage=DAMAGE), style=0, leap=dict(range=4.5, freeDistance=3, crouch=.2, flight=.4, recovery=.35, power=LEAP_POWER, cooldown=4, homing=1), skills=skillset(True), chosen=True), player_extra(pl, 100010), gobj(pg, 'Post Processing', [pt, pv]), trans(pt, pg, (0,0,0), (0,0,0), [], 0), mono(pv, pg, '172515602e62fb746b5d573b38a5fe58', f'  m_IsGlobal: 1\n  priority: 0\n  blendDistance: 0\n  weight: 1\n  sharedProfile: {{fileID: 11400000, guid: {guid("TownVolumeProfile.asset")}, type: 2}}\n')]
opening, pace, gas, tune, field = new(), new(), new(), new(), new(); out += [mono(opening, 200010, guid('LobbyScreen.cs'), fields(player=r1(100013), view=r1(100014), hud=r1(200012), pace=r1(pace), gas=r1(gas), items=r1(field), music=r1(tune), logo=tref('Title'), japanese=f"{{fileID: 12800000, guid: {guid('Japanese.ttf')}, type: 3}}")), mono(tune, 200010, guid('LobbyMusic.cs'), fields(clip=f"{{fileID: 8300000, guid: {guid('Lobby.ogg')}, type: 3}}", loopTime='%g' % music.LOOP)), mono(pace, 200010, guid('MatchPace.cs'), fields(length=sum(s[0]+s[1] for s in GAS), slack=4, lastFew=3)), mono(gas, 200010, guid('GasZone.cs'), fields(startRadius=115, townSize=L.HALF, stages=''.join('\n  - wait: %g\n    shrink: %g\n    radius: %g\n    damage: %g' % s for s in GAS), material=mat('Gas'))), mono(field, 200010, guid('ItemField.cs'), fields(stocks=''.join(f'\n  - kind: {ITEMKIND.index(k)}\n    mesh: {mref(k)}\n    amount: {a}\n    count: {n}\n    guarded: {m}' for k, a, n, m in ITEMS), materials=''.join(f'\n  - {mat(q)}' for q in ('Item','Glow')), places=v3s((x, 0, z) for x, z in L.ITEMS), guardedPlaces=v3s((x, 0, z) for x, z in L.GUARDED), placesPerHouse=L.PER_HOUSE))]
ears = new(); out.append(mono(ears, 100001, guid('SoundPlayer.cs'), fields(listener=r1(100011), sounds='\n'+''.join(map(sound, KINDS)).rstrip('\n'), hardGrounds=areas('Road','Sidewalk','Parking',*(n for n, (_, mt) in L.MESH.items() if mt == 'StoreFloor')), woodFloors=areas(*(n for n, (_, mt) in L.MESH.items() if mt == 'WoodFloor')))))
def fix(c, i, s, b):
    def one(a, r): nonlocal b; k = re.subn(a, r, b, flags=re.M); assert k[1] == 1, (i, a, k[1]); b = k[0]
    ch = lambda ks: '  m_Children:\n'+''.join(f'  - {{fileID: {k}}}\n' for k in ks)
    if i == '100028': one(r'  m_Children:\n(  - .*\n)+', ch(gids))
    if i == '100011': one(r'  m_Children:\n(  - .*\n)+', ch([pl('Body/T')]))
    if i == '100010': one(r'  - component: \{fileID: 200001\}\n', ''.join(f'  - component: {r1(pl(q))}\n' for q in PARTS+LEAP+EXTRA))
    if i == '100013': one(r'  aimSpeed: .*\n', '  lungeSpeed: 5\n  aimDistance: 2.4\n  aimAngle: 220\n  leapAngle: 140\n  skillAngle: 110\n'); one(r'(  viewCamera: .*\n)', rf'\g<1>  body: {r1(pl("anim"))}\n')
    if 'aimLookAhead' in b: one(r'  aimLookAhead: .*\n', '')
    if i == '200012': one(r'  player: \{fileID: 200001\}', f'  player: {r1(pl("health"))}\n  map: {tref("MiniMap")}\n  mapSize: {minimap.SIZE}\n  gasMap: {mat("GasMap")}\n  bars: {mat("Bars")}')
    if i == '100001': one(r'(  - component: \{fileID: 100004\}\n)', rf'\g<1>  - component: {r1(ears)}\n')
    if i == '100014': b = re.sub(r'  close\w+: .*\n', '', b); one(r'(  zoomTime: .*\n)', r'\g<1>  closeZoom: 1.4\n  closePitch: 17\n  closeSide: 0.45\n')
    if i == '200010': one(r'(  - component: \{fileID: 200012\}\n)', rf'\g<1>  - component: {r1(opening)}\n  - component: {r1(pace)}\n  - component: {r1(gas)}\n  - component: {r1(tune)}\n  - component: {r1(field)}\n')
    if i == '100003': one(r'm_BackGroundColor: .*', 'm_BackGroundColor: {r: 0.09, g: 0.11, b: 0.07, a: 1}')
    if i == '100007': one(r'm_LocalRotation: .*', 'm_LocalRotation: '+quat(40,-28,0)); one(r'm_LocalEulerAnglesHint: .*', 'm_LocalEulerAnglesHint: {x: 40, y: -28, z: 0}')
    if i == '100008': one(r'^  m_Color: .*', '  m_Color: {r: 1, g: 0.94, b: 0.855, a: 1}'); one(r'^  m_Intensity: .*', '  m_Intensity: 1.15'); one(r'm_UseColorTemperature: .*', 'm_UseColorTemperature: 0')
    if c == '104': one(r'm_AmbientMode: .*', 'm_AmbientMode: 1'); one(r'm_AmbientSkyColor: .*', 'm_AmbientSkyColor: {r: 0.585, g: 0.63, b: 0.695, a: 1}'); one(r'm_AmbientEquatorColor: .*', 'm_AmbientEquatorColor: {r: 0.56, g: 0.565, b: 0.56, a: 1}'); one(r'm_AmbientGroundColor: .*', 'm_AmbientGroundColor: {r: 0.5, g: 0.48, b: 0.42, a: 1}')
    if c == '1660057539': one(r'  - \{fileID: 200021\}\n', ''.join(f'  - {{fileID: {q}}}\n' for q in crowds+[pt]))
    return f'--- !u!{c} &{i}{s}\n{b}'
k = [fix(*d) for d in keep]; w('Scenes/Main.unity', hd+''.join(k[:-1])+''.join(out)+k[-1])

# ---- 色調 ----
vol = (A/'Settings/DefaultVolumeProfile.asset').read_text(); par = lambda k, v: f'  {k}:\n    m_OverrideState: 1\n    m_Value: {v}\n'; comps = [('Tonemapping','97c23e3b12dc18c42a140437e53d3951',[('mode',1)]),('ColorAdjustments','66f335fb1ffd8684294ad653bf1c7564',[('postExposure',.12),('contrast',16),('saturation',25)]),('Vignette','899c54efeace73346a0a16faa3afe726',[('intensity',.26),('smoothness',.45)])]
vid = lambda n: int(guid('vol/'+n)[:15], 16); MB = lambda g, n, hide=0: f'MonoBehaviour:\n  m_ObjectHideFlags: {hide}\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: 0}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {{fileID: 11500000, guid: {g}, type: 3}}\n  m_Name: {n}\n  m_EditorClassIdentifier: \n'
w('Settings/TownVolumeProfile.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+comp(114, 11400000, MB('d7fd9488000d3734a9e00ee676215985', 'TownVolumeProfile')+'  components:\n'+''.join(f'  - {{fileID: {vid(n)}}}\n' for n, _, _ in comps))+''.join(comp(114, vid(n), MB(g, n, 3)+'  active: 1\n'+''.join(par(*q) for q in ps)) for n, g, ps in comps)); meta('Settings/TownVolumeProfile.asset', extra='  mainObjectFileID: 11400000\n')
p = A/'Settings/Mobile_RPAsset.asset'; s = p.read_text(); s = re.sub(r'm_SoftShadowsSupported: 0', 'm_SoftShadowsSupported: 1', s); s = re.sub(r'm_ShadowDepthBias: 1\n', 'm_ShadowDepthBias: 0.3\n', s); s = re.sub(r'm_ShadowNormalBias: 1\n', 'm_ShadowNormalBias: 0.5\n', s); p.write_text(s, newline='\n')
print('verts', stats[0], 'tris', stats[1], 'scene objects', len(re.findall(r'^--- !u!1 ', hd+''.join(k)+''.join(out), re.M)))
