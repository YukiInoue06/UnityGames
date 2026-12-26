"""ゲームで使う動きを全部作り、work/clips.npz にまとめる。

使い方: python clips.py CMUのBVHのフォルダ
番号は CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu) の「人_回」。
"""
import sys, glob, os, numpy as np
from scipy.ndimage import gaussian_filter1d, minimum_filter1d
from scipy.interpolate import PchipInterpolator
from mocap import *
from fall import fall
from rig import BAT, segments
ARMS = [f'{s} {k}' for s, _ in SIDES for k in ('Shoulder','Upper Arm','Lower Arm','Hand','Fingers')]; UPPER = ['Spine','Chest','Neck','Head']+ARMS; TORSO = ['Spine','Chest','Neck','Head']
HIT = .5                                             # 攻撃の動きの、ちょうど真ん中で当たる
DATA = None
path = lambda n: glob.glob(f'{DATA}/**/{n}.bvh', recursive=True)[0]
take = lambda n, a, b, face=None: retarget(path(n), a, b, face)
def cycle(n, at, length):
    """歩き・走りの1周期。左足が前に出たところから始まる。"""
    return phase(loop(take(n, max(at-.1, 0), at+length+.15), length-.05, length+.05))
def feet(m): _, p = m.world(); return {s: p[:,IX[s+' Foot']].copy() for s, _ in SIDES}
def fit(m, speed, stride=1.):
    """進む速さを合わせる。strideは歩幅の倍率で、残りは足の回転の速さで合わせる。"""
    f = feet(m); r = m.resample(max(2, round(len(m)*m.speed*stride/speed)), True); g = m.copy()
    if stride != 1:
        for s in f: f[s][:,2] = f[s][:,2]*stride; reach(g, s, LEG, f[s])
        r = g.resample(len(r), True)
    r.speed = speed; return r
def plant(m):
    """どちらの足も、いちばん低いときにちょうど地面に触れるようにする。"""
    for _ in range(2):
        _, p = m.world(); f = {s: p[:,IX[s+' Foot']].copy() for s, _ in SIDES}; low = {s: np.minimum(p[:,IX[s+' Foot'],1]-J[IX[s+' Foot']][1], p[:,IX[s+' Toes'],1]-J[IX[s+' Toes']][1]).min() for s in f}; m.hips[:,1] -= np.mean(list(low.values()))
        for s in f: f[s][:,1] -= low[s]; reach(m, s, LEG, f[s])
    return m
def above(m):
    """足が地面より下に入っているコマだけ、足を持ち上げる。"""
    for _ in range(2):
        _, p = m.world()
        for s, _ in SIDES: f = p[:,IX[s+' Foot']].copy(); f[:,1] += np.maximum(-np.minimum(f[:,1]-J[IX[s+' Foot']][1], p[:,IX[s+' Toes'],1]-J[IX[s+' Toes']][1]), 0); reach(m, s, LEG, f)
    return m
def like(m, n): return m.resample(n, True)          # 上半身を借りるために、長さをそろえる
def curl(m, left, right):
    """指を曲げる (度)。"""
    return m.add('Left Fingers', z=left).add('Right Fingers', z=-right)
def ease(points, n):
    """(出力の割合, 元の秒) の点をなめらかに結ぶ。"""
    x, y = np.array(points, float).T; return PchipInterpolator(x, y)(np.linspace(0, 1, n))
def strike(n, t0, t1, points, frames=61, face=0):
    m = take(n, t0, t1, face); r = m.at((ease(points, frames)-t0)*FPS); return r
def aim(m, side, near):
    """当たる瞬間の手が正面に来るように回す (回した角度はyawに残す)。体の中心は、真ん中からnearだけ前まで。残りの踏み込みは、ゲームの移動に任せる。"""
    i = round((len(m)-1)*HIT); _, p = m.world(); d = p[i,IX[side+' Hand']]-p[i,0]; m.yaw = -np.degrees(np.arctan2(d[0], d[2])); m.turn(m.yaw); m.hips[:,[0,2]] -= m.hips[0,[0,2]]
    t = np.linspace(0, 1, len(m)); go = m.hips[i].copy(); m.hips[:,2] -= (go[2]-near)*np.interp(t, [0,HIT,1], [0,1,1]); m.hips[:,0] -= go[0]*np.interp(t, [0,HIT,1], [0,1,1]); late = np.clip((t-HIT)/(1-HIT), 0, 1); m.hips[:,2] -= (m.hips[-1,2]-near)*late*late*(3-2*late); return m
def front(m, lift=0):
    """胸がいつも正面を向くように回し、うつむきすぎを直す。"""
    R, _ = m.world(); f = R[:,IX['Chest'],:,2].mean(0); m.turn(-np.degrees(np.arctan2(f[0], f[2]))); return m.add('Neck', x=-lift*.4).add('Head', x=-lift*.6)
def upper(m, keep=.35):
    """走りながら使う、上半身だけの版。腰のひねりの大部分を、背骨が引き受ける。"""
    r = m.copy(); R, _ = m.world(); i = IX['Spine']; r.q[:,i] = slerp(quat(R[:,i]), m.q[:,i], np.full(len(m), keep)); r.q[:,0] = [0,0,0,1]; r.hips = np.tile(J[0], (len(m),1)); return r
def one(m, i): return m.cut(i, i+1)
def grip(m, w=1.):
    """左手をバットの根元に添える。"""
    R, p = m.world(); h = IX['Right Hand']; B = R[:,h]@rot(*BAT[1]); at = p[:,h]+np.einsum('nij,j->ni', R[:,h], np.array(BAT[0])); g = at+np.einsum('nij,j->ni', B, np.array([-.03,.055,-.085])); reach(m, 'Left', ARM, g, w); return m
def stagger(base, z, x=0., n=33):
    """殴られてよろける。足は地面に付けたまま、上半身と腰が遅れて戻る。zは押される向き (+で前)。"""
    m = base.copy(); m = Motion(np.repeat(one(m, 0).q, n, 0), np.repeat(one(m, 0).hips, n, 0)); f = feet(m); t = np.arange(n)/FPS; k = np.interp(t, [0,.07,.16,.33,n/FPS], [0,1,.72,.18,0]); late = np.interp(t, [0,.05,.13,.25,.42,n/FPS], [0,.1,1,.5,-.12,0]); g = lambda v: gaussian_filter1d(v, 1.3, mode='nearest')
    k, late = g(k), g(late); step = np.clip((t-.08)/.16, 0, 1); step = step*step*(3-2*step); lift = np.sin(np.pi*step)*.07; side = 'Right' if z < 0 else 'Left'
    m.hips += np.stack([x*.1*k, -.055*k-.02*late, z*.13*np.maximum(k, step*.55)], 1); f[side] += np.stack([0*t, lift, z*.17*step], 1)
    for b, a, c in (('Hips', 6, 0), ('Spine', 13, 4), ('Chest', 14, 6), ('Neck', -6, 16), ('Head', -8, 20)): m.add(b, x=z*(a*k+c*late), z=-x*(a*k+c*late)*.8, y=x*8*k)
    for s, _ in SIDES: q = 1 if s == 'Left' else -1; m.add(s+' Upper Arm', x=-z*-34*late, z=-q*(16*k+12*late)).add(s+' Lower Arm', x=-26*np.maximum(late, .6*k))
    for s in f: reach(m, s, LEG, f[s])
    return m
def absorb(n=97):
    """倒れた相手にかがみ込み、両手をかざして吸い取る。時刻は吸い取りの進み具合に合わせる。最後は、のけぞるように体を起こす。"""
    t = np.linspace(0, 1, n); a, b = strike('77_08', .8, 3.6, ((0,1.05),(.2,1.55),(1,1.62)), n, 90), strike('77_08', .8, 3.6, ((0,2.6),(.3,2.72),(.6,3.0),(.84,3.06),(1,3.2)), n, 90)
    smooth = lambda x: (x := np.clip(x, 0, 1))*x*(3-2*x); m = blend(a, b, smooth((t-.05)/.22)); m.hips[:,[0,2]] -= m.hips[0,[0,2]]; f = {s: np.tile(v[n//2], (n,1)) for s, v in feet(m).items()}
    m = blend(m, m.mirror(), smooth((t-.08)/.2), [k for k in ARMS if 'Left' in k])          # 記録の左腕は伸びきっていて肘の向きが定まらないので、右腕の形を写す
    draw = smooth((t-.25)/.12)*(1-smooth((t-.84)/.12)); up = smooth((t-.84)/.16); beat = np.sin(t*2*np.pi*4.5)*draw          # 吸い取る間は、脈打つように体がゆれる
    m.hips[:,1] += .012*beat+.10*up; m.add('Spine', x=-1.5*beat-10*up).add('Chest', x=-2.5*beat-16*up).add('Neck', x=-10*draw-12*up).add('Head', x=-14*draw+3*beat-24*up)
    _, p = m.world()
    for s, k in SIDES: h = p[:,IX[s+' Hand']].copy(); g = np.stack([k*(.15+.02*beat), .40-.2*t+.025*beat*k, .56+.03*np.cos(t*2*np.pi*4.5)*k*draw], 1); reach(m, s, ARM, h+(g-h)*(draw*.9)[:,None])
    for s in f: reach(m, s, LEG, f[s])
    return above(plant(curl(m, 18+18*draw, 18+18*draw)))
JUMP, LAND = 1/3, 2/3                                # 飛びつきの、踏み切りと着地の時刻
def leap(n=73):
    """かがんで力をため、両手を伸ばして飛びかかり、着地と同時に振り下ろす。前へ進む動きは、ゲームの移動に任せる。"""
    t = np.linspace(0, 1, n); m = strike('16_09', 1.5, 3.7, ((0,1.86),(.2,2.17),(JUMP,2.42),(.5,2.68),(LAND,2.96),(.8,3.12),(1,3.5)), n)
    m.hips[:,[0,2]] -= m.hips[0,[0,2]]; go = m.hips[-1].copy(); s = np.interp(t, [JUMP,LAND], [0,1]); m.hips[:,0] -= go[0]*s; m.hips[:,2] -= go[2]*s
    smooth = lambda a, b: (x := np.clip((t-a)/(b-a), 0, 1))*x*(3-2*x); fly = smooth(JUMP-.08, JUMP+.08)*(1-smooth(LAND-.12, LAND+.02)); down = smooth(LAND-.12, LAND); f = feet(m)
    sink = smooth(LAND-.03, LAND+.06)*(1-smooth(LAND+.1, 1)); m.hips[:,1] -= .13*sink; m.add('Hips', x=26*fly+8*sink).add('Spine', x=6*fly+14*sink).add('Chest', x=8*sink-6*fly).add('Neck', x=-14*fly-12*sink).add('Head', x=-16*fly-14*sink)
    ground = 1-fly
    for s, _ in SIDES: reach(m, s, LEG, f[s], ground)
    _, p = m.world(); swing = smooth(JUMP-.22, JUMP+.12); w = smooth(0, .14)*(1-smooth(LAND+.06, .97))*(.6+.4*swing); turn = np.radians(-35+144*swing-51*down); arm = .42+.11*swing          # 腕は、後ろから下を通って前へ振り上げ、着地で振り下ろす
    for s, k in SIDES: h = p[:,IX[s+' Hand']]; g = p[:,IX[s+' Upper Arm']]+np.stack([k*(.16-.14*swing-.07*down), -arm*np.cos(turn), arm*np.sin(turn)], 1); reach(m, s, ARM, h+(g-h)*w[:,None])
    return above(curl(m, 20+14*down, 20+14*down))
def rest(m, after=.75):
    """倒れた後、地面に落ち着いた姿勢で止める。"""
    n = len(m); w = np.clip((np.arange(n)/n-after)/(1-after), 0, 1); w = w*w*(3-2*w); end = Motion(np.repeat(m.q[-1:], n, 0), np.repeat(m.hips[-1:], n, 0)); return blend(m, end, w)
def ground(m, clear=.006):
    """体が地面にめり込まないように、足りない分だけ持ち上げる。"""
    R, p = m.world(); low = np.min([p[:,IX[k],1]+np.einsum('nij,j->ni', R[:,IX[k]], np.array(q)-J[IX[k]])[:,1]-r*.92 for k, (a, b, r) in segments().items() for q in (a, b)], 0)-clear
    m.hips[:,1] -= gaussian_filter1d(minimum_filter1d(np.minimum(low, 0), 5), 1.5); return m
def build():
    C = {}; reachL, reachH = cycle('91_05', 17.45, 1.65), cycle('104_43', 6.47, 1.5); limp, drag = cycle('120_22', 5.65, 1.4), cycle('91_25', 17.65, 1.4); jog, wild = cycle('35_17', .27, .75), cycle('104_16', 1.73, .65)
    # ---- ゾンビ ----
    C['ZombieIdle'] = front(curl(loop(take('137_15', 1, 14, 0), 4.5, 7.5), 25, 30))
    for i, m in enumerate((limp, drag, reachL)): C['ZombieShamble'+'ABC'[i]] = curl(fit(m, .8, 1.12 if m.speed < .7 else 1), 25, 30)
    w = fit(jog, 2.5, 1.); n = len(w); w = blend(w, like(limp, n), .8, ARMS); w = blend(w, like(limp, n), .45, TORSO); C['ZombieWalk'] = curl(w.add('Spine', x=9).add('Chest', x=8, z=-3).add('Neck', x=-7).add('Head', x=-6, z=7), 28, 34)
    c = fit(jog, 2.6, 1.); n = len(c); c = blend(c, like(wild, n), .5, TORSO); c = blend(c, like(reachH, n), .85, ARMS); C['ZombieChase'] = curl(c.add('Spine', x=8).add('Chest', x=8).add('Neck', x=-8).add('Head', x=-8), 30, 30)
    r = fit(cycle('104_37', .23, .75), 5., 1.1); n = len(r); r = blend(r, like(wild, n), .9, TORSO+ARMS); r = blend(r, like(reachH, n), .2, ARMS); C['ZombieRun'] = curl(r.add('Spine', x=8).add('Neck', x=-8).add('Head', x=-8), 32, 32)
    a = strike('124_01', 3.0, 4.6, ((0,3.33),(.16,3.42),(.35,3.6),(HIT,3.735),(.62,3.83),(.8,4.0),(1,4.26))); C['ZombieClawRight'] = above(curl(aim(a, 'Right', .16), 34, 38)); C['ZombieClawLeft'] = C['ZombieClawRight'].mirror()
    C['ZombieAbsorb'] = absorb(); C['ZombieLeap'] = leap()
    for k in ('Right','Left'): C[f'ZombieClaw{k}Upper'] = upper(C['ZombieClaw'+k])
    for b in ('Chest','Neck','Head'): k = IX[b]; q = C['ZombieIdle'].q; q[:,k] = slerp(q[:,k], np.tile(unit(q[:,k].mean(0)), (len(q),1)), np.full(len(q), .35))          # のけぞりすぎを抑える
    # ---- 人間 ----
    C['HumanIdle'] = front(curl(loop(take('139_02', .5, 7.5, 0), 3.5, 6), 22, 78), 26).add('Right Hand', x=12)
    C['HumanWalk'] = curl(fit(cycle('07_01', .5, 1.1), 1.3), 22, 78).add('Right Hand', x=30); C['HumanRun'] = curl(fit(cycle('09_01', .37, .75), 3.6), 40, 78)
    s = strike('124_07', 1.6, 3.6, ((0,2.33),(.25,2.52),(.4,2.72),(HIT,2.85),(.62,2.97),(.8,3.16),(1,3.4))); C['HumanSwing'] = above(grip(curl(aim(s, 'Right', .05), 75, 78), 1))
    C['HumanReady'] = grip(curl(loop(take('124_07', 1.0, 2.35, 0), .8, 1.25).resample(110, True), 75, 78), 1); C['HumanReady'].speed = 0
    s = strike('143_23', .6, 2.2, ((0,.72),(.25,.95),(HIT,1.18),(.7,1.38),(1,1.62))); C['HumanPunchRight'] = above(curl(aim(s, 'Right', .05), 70, 78))
    q = strike('143_23', 1.5, 2.5, ((0,1.6),(.25,1.78),(HIT,1.93),(.7,2.1),(1,2.35))); C['HumanPunchLeft'] = above(curl(aim(q, 'Left', .05), 70, 78))
    C['HumanGuard'] = curl(loop(take('143_23', 0, 1.0, 0), .1, .5).resample(100, True).turn(s.yaw), 60, 70); C['HumanGuard'].speed = 0
    for k, m in C.items():          # 記録に残った細かな震えをならし、足を地面に合わせる
        if hasattr(m, 'speed'): m.smooth(5 if 'Idle' in k or 'Ready' in k else 1.2, loop=True); m.hips = np.stack([gaussian_filter1d(m.hips[:,i], 5 if 'Idle' in k or 'Ready' in k else 1, mode='wrap') for i in range(3)], 1); plant(m)
    # ---- 共通 ----
    z, h = C['ZombieIdle'], C['HumanIdle']
    for k, b in (('Zombie', z), ('Human', h)): C[k+'StaggerBack'], C[k+'StaggerForward'] = stagger(b, -1, .25), stagger(b, 1, -.2)
    lim = lambda *k: tuple(f'{s} {b}' for s, _ in SIDES for b in k); hr = C['HumanRun']
    C['DeathRun'] = rest(ground(fall(one(hr, 5), velocity=(0,0,2.2), push=(.2,0,1.2)))); C['DeathForward'] = rest(ground(fall(one(h, 5), push=(.3,0,1.3), limp=lim('Upper Leg','Lower Leg')))); C['DeathLeft'] = rest(ground(fall(one(h, 5), push=(-1.3,0,-.6), twist=(0,3,0), limp=('Right Upper Leg','Right Lower Leg'))))
    C['DeathRight'] = C['DeathLeft'].mirror()
    b = take('90_18', .62, 1.75, 0); b.hips[:,[0,2]] -= b.hips[0,[0,2]]; C['DeathBack'] = rest(ground(curl(b, 20, 40)))
    C['DeathBackPack'] = rest(ground(fall(one(h, 5), velocity=(0,0,-.5), push=(.15,0,-1.3), twist=(0,.6,0), limp=lim('Upper Leg','Lower Leg'), pack=True)))
    for k, m in C.items(): m.loop = hasattr(m, 'speed')
    return C
if __name__ == '__main__':
    DATA = sys.argv[1]; C = build(); W = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'work'); np.savez(W+'/clips.npz', **{f'{k}.{a}': np.array(v) for k, m in C.items() for a, v in (('q', m.q), ('hips', m.hips), ('loop', m.loop), ('speed', getattr(m, 'speed', 0.)))})
    for k, m in C.items():
        slip = ''
        if getattr(m, 'speed', 0) > .2:          # 地面に付いている足が、地面から見て動いてしまう速さ
            _, p = m.world(); v = []
            for s, _ in SIDES:
                a, t = IX[s+' Foot'], IX[s+' Toes']; d = (np.roll(p, -1, 0)-p)*FPS; ha, ht = p[:,a,1]-J[a][1], p[:,t,1]-J[t][1]; u = np.where((ha < ht)[:,None], d[:,a], d[:,t]); on = np.minimum(ha, ht) < .015; v.append(np.hypot(u[on,0], u[on,2]+m.speed).mean() if on.any() else 9)
            slip = f'足のすべり {np.round(v, 2)} m/秒'
        if 'Death' in k: _, p = m.world(); q = p[len(p)//2:].reshape(-1, 3); slip = f'届く範囲 前{q[:,2].max():.2f} 後{-q[:,2].min():.2f} 左{-q[:,0].min():.2f} 右{q[:,0].max():.2f}m'
        print(f'{k:18s} {len(m)/FPS:.2f}秒 速さ {getattr(m, "speed", 0):.2f} つなぎ目 {getattr(m, "seam", 0)*100:.1f}cm {slip}')
