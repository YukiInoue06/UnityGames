"""work/clips.npz の動きを、Unityのアニメーションクリップと Animator Controller に書き出す。unity.py から呼ばれる。"""
import re, zlib
import numpy as np
from rig import NAMES, PARENT, J
FPS = 60; HEAD = '  m_ObjectHideFlags: %d\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n'; TOP = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'
path = lambda i: ('' if PARENT[i] < 0 else path(PARENT[i])+'/')+NAMES[i]; num = lambda v: '0' if abs(v) < 5e-6 else f'{v:.5g}'; vec = lambda v: '{'+', '.join(f'{a}: {num(x)}' for a, x in zip('xyzw', v))+'}'

# ---- クリップ ----
def keys(v, loop, tol):
    """コマごとの値を、少ない数の点と傾きで表す。元の動きからのずれは、どのコマでもtol以下。"""
    n = len(v)-1; d = np.gradient(v, axis=0)*FPS
    if loop: s = -1. if (v[0]*v[-1]).sum() < 0 and v.shape[1] == 4 else 1.; d[0] = (v[1]-v[-2]*s)*FPS/2; d[-1] = d[0]*s
    if (abs(v-v[0]).max() < tol): return [0, n], np.zeros_like(d)
    k = [0, n]
    while True:
        i = np.clip(np.searchsorted(k, np.arange(n+1), 'right')-1, 0, len(k)-2); a, b = np.array(k)[i], np.array(k)[i+1]; h = (b-a)/FPS; t = ((np.arange(n+1)-a)/(b-a))[:,None]; h = h[:,None]
        e = np.linalg.norm((2*t**3-3*t*t+1)*v[a]+(t**3-2*t*t+t)*h*d[a]+(3*t*t-2*t**3)*v[b]+(t**3-t*t)*h*d[b]-v, axis=1); add = [a0+int(e[a0:b0+1].argmax()) for a0, b0 in zip(k, k[1:]) if e[a0:b0+1].max() > tol]
        if not add: return k, d
        k = sorted(set(k+add))
def curve(v, loop, tol, p):
    ks, d = keys(v, loop, tol); w = '{'+', '.join(f'{a}: 0.33333334' for a in 'xyzw'[:v.shape[1]])+'}'
    return len(ks), '  - curve:\n      serializedVersion: 2\n      m_Curve:\n'+''.join(f'      - serializedVersion: 3\n        time: {num(i/FPS)}\n        value: {vec(v[i])}\n        inSlope: {vec(d[i])}\n        outSlope: {vec(d[i])}\n        tangentMode: 0\n        weightedMode: 0\n        inWeight: {w}\n        outWeight: {w}\n' for i in ks)+f'      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: {p}\n'
def clip(name, q, hips, loop):
    if loop: q, hips = np.concatenate([q, q[:1]]), np.concatenate([hips, hips[:1]])
    q = q.copy()
    for t in range(1, len(q)): q[t] *= np.where((q[t]*q[t-1]).sum(1, keepdims=True) < 0, -1, 1)
    rot = [curve(q[:,i], loop, .003, path(i)) for i in range(len(NAMES))]; pos = curve(hips, loop, .0015, path(0)); bind = ''.join(f'    - serializedVersion: 2\n      path: {zlib.crc32(path(i).encode())}\n      attribute: {a}\n      script: {{fileID: 0}}\n      typeID: 4\n      customType: 0\n      isPPtrCurve: 0\n      isIntCurve: 0\n      isSerializeReferenceCurve: 0\n' for a, r in ((1, range(1)), (2, range(len(NAMES)))) for i in r)
    s = TOP+'--- !u!74 &7400000\nAnimationClip:\n'+HEAD % 0+f'  m_Name: {name}\n  serializedVersion: 6\n  m_Legacy: 0\n  m_Compressed: 0\n  m_UseHighQualityCurve: 1\n  m_RotationCurves:\n'+''.join(r[1] for r in rot)+'  m_CompressedRotationCurves: []\n  m_EulerCurves: []\n  m_PositionCurves:\n'+pos[1]+f'  m_ScaleCurves: []\n  m_FloatCurves: []\n  m_PPtrCurves: []\n  m_SampleRate: {FPS}\n  m_WrapMode: 0\n  m_Bounds:\n    m_Center: {{x: 0, y: 0, z: 0}}\n    m_Extent: {{x: 0, y: 0, z: 0}}\n  m_ClipBindingConstant:\n    genericBindings:\n{bind}    pptrCurveMapping: []\n  m_AnimationClipSettings:\n    serializedVersion: 2\n    m_AdditiveReferencePoseClip: {{fileID: 0}}\n    m_AdditiveReferencePoseTime: 0\n    m_StartTime: 0\n    m_StopTime: {num((len(q)-1)/FPS)}\n    m_OrientationOffsetY: 0\n    m_Level: 0\n    m_CycleOffset: 0\n    m_HasAdditiveReferencePose: 0\n    m_LoopTime: {int(loop)}\n    m_LoopBlend: 0\n    m_LoopBlendOrientation: 0\n    m_LoopBlendPositionY: 0\n    m_LoopBlendPositionXZ: 0\n    m_KeepOriginalOrientation: 0\n    m_KeepOriginalPositionY: 1\n    m_KeepOriginalPositionXZ: 0\n    m_HeightFromFeet: 0\n    m_Mirror: 0\n  m_EditorCurves: []\n  m_EulerEditorCurves: []\n  m_HasGenericRootTransform: 0\n  m_HasMotionFloatCurves: 0\n  m_Events: []\n'
    return s, sum(r[0] for r in rot)+pos[0]

# ---- Animator Controller ----
def mask(name, on): return TOP+'--- !u!319 &31900000\nAvatarMask:\n'+HEAD % 0+f'  m_Name: {name}\n  m_Mask: {"01000000"*13}\n  m_Elements:\n  - m_Path: \n    m_Weight: 1\n'+''.join(f'  - m_Path: {path(i)}\n    m_Weight: {int(on in path(i).split("/"))}\n' for i in range(len(NAMES)))
class Tree:
    """速さなどの数値1つに合わせて、いくつかの動きを混ぜる。"""
    def __init__(s, by, *kids): s.by, s.kids = by, kids          # kids: (数値, 動きの名前かTree)
def controller(name, guid, params, layers):
    """layers: (名前, マスク, {状態: (動き, 速さのパラメーター, 時刻のパラメーター)})。最初の状態から始まる。状態の切り替えはスクリプトが行う。"""
    fid = lambda k: int(guid(f'{name}.controller/{k}')[:15], 16); docs = []; me = '{fileID: 9100000}'
    def motion(m, key):
        if m is None: return '{fileID: 0}'
        if isinstance(m, str): return f'{{fileID: 7400000, guid: {guid(m+".anim")}, type: 2}}'
        kids = ''.join(f'  - serializedVersion: 2\n    m_Motion: {motion(k, f"{key}/{i}")}\n    m_Threshold: {num(t)}\n    m_Position: {{x: 0, y: 0}}\n    m_TimeScale: 1\n    m_CycleOffset: 0\n    m_DirectBlendParameter: {m.by}\n    m_Mirror: 0\n' for i, (t, k) in enumerate(m.kids))
        docs.append(f'--- !u!206 &{fid(key)}\nBlendTree:\n'+HEAD % 1+f'  m_Name: {key.split("/")[-1] if key.count("/") < 2 else m.by}\n  m_Childs:\n{kids}  m_BlendParameter: {m.by}\n  m_BlendParameterY: {m.by}\n  m_MinThreshold: {num(m.kids[0][0])}\n  m_MaxThreshold: {num(m.kids[-1][0])}\n  m_UseAutomaticThresholds: 0\n  m_NormalizedBlendValues: 0\n  m_BlendType: 0\n'); return f'{{fileID: {fid(key)}}}'
    ls = ''
    for ln, mk, states in layers:
        pos = lambda i: f'{{x: {300+(i%3)*240}, y: {i//3*70}, z: 0}}'; ids = [fid(f'{ln}:{k}') for k in states]
        for i, (k, (m, sp, tp)) in enumerate(states.items()):
            docs.append(f'--- !u!1102 &{ids[i]}\nAnimatorState:\n  serializedVersion: 6\n'+HEAD % 1+f'  m_Name: {k}\n  m_Speed: 1\n  m_CycleOffset: 0\n  m_Transitions: []\n  m_StateMachineBehaviours: []\n  m_Position: {{x: 50, y: 50, z: 0}}\n  m_IKOnFeet: 0\n  m_WriteDefaultValues: 1\n  m_Mirror: 0\n  m_SpeedParameterActive: {int(bool(sp))}\n  m_MirrorParameterActive: 0\n  m_CycleOffsetParameterActive: 0\n  m_TimeParameterActive: {int(bool(tp))}\n  m_Motion: {motion(m, f"{ln}/{k}")}\n  m_Tag: \n  m_SpeedParameter: {sp or ""}\n  m_MirrorParameter: \n  m_CycleOffsetParameter: \n  m_TimeParameter: {tp or ""}\n')
        docs.append(f'--- !u!1107 &{fid(ln)}\nAnimatorStateMachine:\n  serializedVersion: 6\n'+HEAD % 1+f'  m_Name: {ln}\n  m_ChildStates:\n'+''.join(f'  - serializedVersion: 1\n    m_State: {{fileID: {q}}}\n    m_Position: {pos(i)}\n' for i, q in enumerate(ids))+f'  m_ChildStateMachines: []\n  m_AnyStateTransitions: []\n  m_EntryTransitions: []\n  m_StateMachineTransitions: {{}}\n  m_StateMachineBehaviours: []\n  m_AnyStatePosition: {{x: 50, y: 20, z: 0}}\n  m_EntryPosition: {{x: 50, y: 120, z: 0}}\n  m_ExitPosition: {{x: 50, y: 220, z: 0}}\n  m_ParentStateMachinePosition: {{x: 800, y: 20, z: 0}}\n  m_DefaultState: {{fileID: {ids[0]}}}\n')
        ls += f'  - serializedVersion: 5\n    m_Name: {ln}\n    m_StateMachine: {{fileID: {fid(ln)}}}\n    m_Mask: {f"{{fileID: 31900000, guid: {guid(mk)}, type: 2}}" if mk else "{fileID: 0}"}\n    m_Motions: []\n    m_Behaviours: []\n    m_BlendingMode: 0\n    m_SyncedLayerIndex: -1\n    m_DefaultWeight: 0\n    m_IKPass: 0\n    m_SyncedLayerAffectsTiming: 0\n    m_Controller: {me}\n'
    ps = ''.join(f'  - m_Name: {k}\n    m_Type: 1\n    m_DefaultFloat: {num(v)}\n    m_DefaultInt: 0\n    m_DefaultBool: 0\n    m_Controller: {me}\n' for k, v in params.items())
    return TOP+'--- !u!91 &9100000\nAnimatorController:\n'+HEAD % 0+f'  m_Name: {name}\n  serializedVersion: 5\n  m_AnimatorParameters:\n{ps}  m_AnimatorLayers:\n{ls}'+''.join(docs)
def animator(i, g, guid): return f'--- !u!95 &{i}\nAnimator:\n  serializedVersion: 7\n'+HEAD % 0+f'  m_GameObject: {{fileID: {g}}}\n  m_Enabled: 1\n  m_Avatar: {{fileID: 0}}\n  m_Controller: {{fileID: 9100000, guid: {guid}, type: 2}}\n  m_CullingMode: 1\n  m_UpdateMode: 0\n  m_ApplyRootMotion: 0\n  m_LinearVelocityBlending: 0\n  m_StabilizeFeet: 0\n  m_AnimatePhysics: 0\n  m_WarningMessage: \n  m_HasTransformHierarchy: 1\n  m_AllowConstantClipSamplingOptimization: 1\n  m_KeepAnimatorStateOnDisable: 0\n  m_WriteDefaultValuesOnDisable: 0\n'

# ---- このゲームの動き ----
SKILLS = ('Spit', 'Pistol', 'Cards', 'Scream')          # 立ち止まって使うスキル。斧で暴れるスキルは、いつも上半身だけで動く
def write(w, meta, guid):
    d = np.load('clips.npz'); names = [k[:-2] for k in d if k.endswith('.q')]; total = 0
    for n in names: s, k = clip(n, d[n+'.q'], d[n+'.hips'], bool(d[n+'.loop'])); total += k; w(f'Animations/{n}.anim', s); meta(f'Animations/{n}.anim', extra='  mainObjectFileID: 7400000\n')
    w('Animations/UpperBody.mask', mask('UpperBody', 'Spine')); meta('Animations/UpperBody.mask', extra='  mainObjectFileID: 31900000\n'); meta('Animations', 'DefaultImporter', folder=True)
    loop = lambda m: (m, None, None); hit = lambda m, k: (m, None, k); common = lambda who, back: {'StaggerBack': loop(who+'StaggerBack'), 'StaggerForward': loop(who+'StaggerForward'), 'DeathRun': loop('DeathRun'), 'DeathForward': loop('DeathForward'), 'DeathBack': loop(back), 'DeathLeft': loop('DeathLeft'), 'DeathRight': loop('DeathRight')}; P = dict(Speed=0, MoveRate=1, Style=0, Reach=0, RightTime=0, LeftTime=0, AbsorbTime=0, LeapTime=0, SkillTime=0, ShootTime=0, SwitchTime=0)
    zombie = Tree('Speed', (.8, Tree('Style', (0, 'ZombieShambleA'), (1, 'ZombieShambleB'), (2, 'ZombieShambleC'))), (2.5, Tree('Reach', (0, 'ZombieWalk'), (1, 'ZombieChase'))), (5, 'ZombieRun')); human = lambda who: Tree('Speed', (1.3, who+'Walk'), (3.6, who+'Run'))
    w('Animations/Zombie.controller', controller('Zombie', guid, P, [('Body', None, {'Idle': loop('ZombieIdle'), 'Move': (zombie, 'MoveRate', None), 'AttackRight': hit('ZombieClawRight', 'RightTime'), 'AttackLeft': hit('ZombieClawLeft', 'LeftTime'), 'Absorb': hit('ZombieAbsorb', 'AbsorbTime'), 'Leap': hit('ZombieLeap', 'LeapTime'), **{k: hit('Zombie'+k, 'SkillTime') for k in SKILLS}, **common('Zombie', 'DeathBack')}), ('Upper Body', 'UpperBody.mask', {'Empty': loop(None), 'AttackRight': hit('ZombieClawRightUpper', 'RightTime'), 'AttackLeft': hit('ZombieClawLeftUpper', 'LeftTime'), **{k: hit(f'Zombie{k}Upper', 'SkillTime') for k in (*SKILLS, 'Axe')}})]))
    for n, who, ready, right, left in (('Human', 'Human', 'HumanGuard', 'HumanPunchRight', 'HumanPunchLeft'), ('StrongHuman', 'Human', 'HumanReady', 'HumanSwing', 'HumanSwing'), ('Gunner', 'Gun', 'GunReady', 'HumanSwing', 'HumanSwing')):          # 素手の人間、バットを持った人間、銃を持った人間
        w(f'Animations/{n}.controller', controller(n, guid, P, [('Body', None, {'Idle': loop(who+'Idle'), 'Ready': loop(ready), 'Move': (human(who), 'MoveRate', None), 'AttackRight': hit(right, 'RightTime'), 'AttackLeft': hit(left, 'LeftTime'), **({'Shoot': hit('GunShoot', 'ShootTime'), 'Switch': hit('GunSwitch', 'SwitchTime'), 'MeleeIdle': loop('HumanIdle'), 'MeleeReady': loop('HumanReady'), 'MeleeMove': (human('Human'), 'MoveRate', None), 'MeleeStaggerBack': loop('HumanStaggerBack'), 'MeleeStaggerForward': loop('HumanStaggerForward')} if who == 'Gun' else {}), **common(who, 'DeathBackPack')})]))
    for n in ('Zombie','Human','StrongHuman','Gunner'): meta(f'Animations/{n}.controller', extra='  mainObjectFileID: 9100000\n')
    print('clips', len(names), 'keys', total)
