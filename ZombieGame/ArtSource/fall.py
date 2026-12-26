"""力の抜けた体が倒れる動きを、物理計算 (MuJoCo) で作る。"""
import numpy as np, mujoco
from mocap import *
MASS = {'Hips': 11, 'Spine': 9, 'Chest': 20, 'Head': 5, 'Upper Arm': 2.2, 'Lower Arm': 1.5, 'Hand': .6, 'Upper Leg': 8.5, 'Lower Leg': 3.6, 'Foot': 1.2}
HINGE = {'Lower Arm': (-145, 0), 'Lower Leg': (0, 145)}                    # 肘は前へ、膝は後ろへだけ曲がる
CONE = {'Spine': 32, 'Chest': 28, 'Neck': 35, 'Head': 30, 'Upper Arm': 110, 'Hand': 45, 'Upper Leg': 88, 'Foot': 38}     # 立った姿勢から曲がる限界 (度)
STIFF = {'Spine': 60, 'Chest': 60, 'Neck': 16, 'Head': 12, 'Upper Arm': 7, 'Lower Arm': 5, 'Hand': 3, 'Upper Leg': 26, 'Lower Leg': 14, 'Foot': 14}
SKIP = ('Fingers','Toes','Shoulder'); part = lambda k: k.replace('Left ','').replace('Right ',''); B = [k for k in NAMES if part(k) not in SKIP]
swap = np.array([[1,0,0],[0,0,1],[0,1,0]], float)          # Unity (Yが上、左手系) → MuJoCo (Zが上、右手系)
f = lambda v: ' '.join(f'{x:.4f}' for x in v)
def xml(pack=False):
    kids = {k: [] for k in B}; up = {}
    for k in B:
        p = PARENT[IX[k]]
        while p >= 0 and NAMES[p] not in B: p = PARENT[p]
        up[k] = NAMES[p] if p >= 0 else None
        if up[k]: kids[up[k]].append(k)
    def geom(k):
        o = J[IX[k]]; q = part(k); sx = -1 if 'Left' in k else 1; to = {'Upper Arm': 'Lower Arm', 'Lower Arm': 'Hand', 'Upper Leg': 'Lower Leg', 'Lower Leg': 'Foot'}.get(q); cap = lambda a, b, r: f'<geom type="capsule" fromto="{f(swap@(np.array(a)))} {f(swap@(np.array(b)))}" size="{r}" mass="{MASS.get(q, 1.2)}"/>'
        if to: return cap((0,0,0), J[IX[k.split()[0]+' '+to]]-o, {'Upper Arm': .05, 'Lower Arm': .042, 'Upper Leg': .075, 'Lower Leg': .052}[q])
        return {'Hips': lambda: cap((-.07,-.01,0), (.07,-.01,0), .115), 'Spine': lambda: cap((-.05,.08,0), (.05,.08,0), .115), 'Chest': lambda: cap((-.08,.1,0), (.08,.1,0), .125), 'Neck': lambda: cap((0,.02,0), (0,.08,0), .05), 'Head': lambda: cap((0,.07,-.005), (0,.12,-.005), .1), 'Hand': lambda: cap(AD*[sx,1,1]*.02, AD*[sx,1,1]*.15, .025), 'Foot': lambda: cap((0,-.05,-.05), (0,-.05,.15), .04)}[q]()
    bag = f'<geom type="box" pos="{f(swap@np.array([0,.05,-.21]))}" size=".13 .09 .19" mass="4"/>' if pack else ''
    def body(k):
        o = J[IX[k]]-(J[IX[up[k]]] if up[k] else 0); q = part(k); n = k.replace(' ','_')
        if not up[k]: jt = '<freejoint/>'
        elif q in HINGE: lo, hi = HINGE[q]; ax = swap@[-1,0,0]; jt = f'<joint name="{n}" type="hinge" axis="{f(ax)}" range="{lo} {hi}" damping="{STIFF[q]*.16}" stiffness="0"/>'
        else: jt = f'<joint name="{n}" type="ball" range="0 {CONE[q]}" damping="{STIFF[q]*.16}" stiffness="0"/>'
        return f'<body name="{n}" pos="{f(swap@o)}">{jt}{geom(k)}{bag if k == 'Chest' else ''}{"".join(body(c) for c in kids[k])}</body>'
    ex = ''.join(f'<exclude body1="{a.replace(" ","_")}" body2="{b.replace(" ","_")}"/>' for a in B for b in B if a < b and (up[a] == b or up[b] == a or up[a] == up[b] or up.get(up[a]) == b or up.get(up[b]) == a))
    return f'<mujoco><compiler angle="degree"/><option timestep="0.002" integrator="implicitfast"/><default><geom friction="0.9 0.02 0.002" solref="0.012 1" condim="4"/><joint limited="true" armature="0.02" solreflimit="0.02 1"/></default><worldbody><geom type="plane" size="20 20 1"/>{body("Hips")}</worldbody><contact>{ex}</contact></mujoco>'
wxyz = lambda R: quat(R)[...,[3,0,1,2]]
def fall(pose, velocity=(0,0,0), push=(0,0,0), twist=(0,0,0), seconds=1.8, strength=lambda t: np.exp(-t/.16), at='Chest', limp=(), goal=None, pack=False):
    """pose (1コマのMotion) から倒す。velocityは体全体の速さ、pushとtwistは体(at)にだけ足す速さ。strengthは筋肉に残る力の割合。"""
    M = mujoco.MjModel.from_xml_string(xml(pack)); D = mujoco.MjData(M); R, _ = pose.world(); R = swap@R[0]@swap; want = {}; goal = goal or pose; G, _ = goal.world(); G = swap@G[0]@swap
    D.qpos[:3] = swap@pose.hips[0]; D.qpos[3:7] = wxyz(R[0])
    for k in B[1:]:
        n = k.replace(' ','_'); j = M.joint(n); par = M.body(M.body(n).parentid[0]).name.replace('_',' '); L = R[IX[par]].T@R[IX[k]]; g = G[IX[par]].T@G[IX[k]]; a = j.qposadr[0]
        if part(k) in HINGE: ang = lambda q: -2*np.arctan2(quat(q)[0], quat(q)[3]); lo, hi = np.radians(HINGE[part(k)]); D.qpos[a] = np.clip(ang(L), lo, hi); want[n] = np.clip(ang(g), lo, hi)
        else: D.qpos[a:a+4] = wxyz(L); want[n] = wxyz(g)
    D.qvel[:3] = swap@np.array(velocity, float); mujoco.mj_forward(M, D); b = M.body(at.replace(' ','_')).id; imp = np.r_[-(swap@np.array(twist, float)), swap@np.array(push, float)]; out = []; n = int(round(1/FPS/M.opt.timestep*1.0)); steps = int(seconds*FPS)
    for s in range(steps):
        out.append((D.xmat.reshape(-1,3,3).copy(), D.qpos[:3].copy()))
        for _ in range(8):
            t = D.time; k = strength(t); D.qfrc_applied[:] = 0
            for q, g in want.items():
                j = M.joint(q); a, d = j.qposadr[0], j.dofadr[0]; kp = STIFF[part(q.replace('_',' '))]*6*k*(.12 if q.replace('_',' ') in limp else 1)
                if len(np.atleast_1d(g)) == 1: D.qfrc_applied[d] = kp*(g-D.qpos[a])-.1*kp*D.qvel[d]*.3
                else: e = np.zeros(3); mujoco.mju_subQuat(e, g, D.qpos[a:a+4]); D.qfrc_applied[d:d+3] = kp*e-.03*kp*D.qvel[d:d+3]
            D.xfrc_applied[:] = 0
            if t < .06: m = M.body_subtreemass[b]; D.xfrc_applied[b] = np.r_[imp[3:]*m/.06, imp[:3]*m*.05/.06]
            mujoco.mj_step(M, D)
        while D.time < (s+1)/FPS-1e-9: mujoco.mj_step(M, D)
    m = Motion(np.repeat(pose.q, steps, 0), np.array([swap@p for _, p in out])); W, _ = m.world()
    for s, (X, _) in enumerate(out):
        for k in B: W[s,IX[k]] = swap@X[M.body(k.replace(' ','_')).id]@swap
    for i, k in enumerate(NAMES):
        if k not in B: W[:,i] = W[:,PARENT[i]]@mat(pose.q[0,i])
    return m.set_world(W)
