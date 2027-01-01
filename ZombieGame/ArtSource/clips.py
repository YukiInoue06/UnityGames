"""ゲームで使う動きを全部作り、work/clips.npz にまとめる。

使い方: python clips.py CMUのBVHのフォルダ
番号は CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu) の「人_回」。
"""
import sys, glob, os, numpy as np
from scipy.ndimage import gaussian_filter1d, minimum_filter1d
from scipy.interpolate import PchipInterpolator
from mocap import *
from fall import fall
from rig import BAT, GUN, PISTOL, segments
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
def carry(m, at, turn, slide=0., w=1.):
    """両手で銃を持たせる。atは胸から見た握りの位置、turnは銃の向き (Unityの角度、度)。どちらも体の正面が基準で、コマごとの列でもよい。slideは左手を手前へ引く長さ (m)。"""
    n = len(m); col = lambda v, k: np.broadcast_to(np.asarray(v, float), (n,k)); R, p = m.world(); c = p[:,IX['Chest']]; G = euler('YXZ', col(turn, 3)[:,[1,0,2]]); g = c+col(at, 3); part = lambda v: np.einsum('nij,j->ni', G, np.array(v, float))
    H = G@rot(*GUN[1]).T; wrist = g-np.einsum('nij,j->ni', H, np.array(GUN[0])); reach(m, 'Right', ARM, wrist, w)
    d, up = unit(part([.62,.30,.72])), part([.25,.9,-.1]); y = -d; x = unit(up-(up*y).sum(1, keepdims=True)*y); L = np.stack([x, y, np.cross(x, y)], 2)          # 左手は、手のひらを上に向けて前の木の部分を下から支える
    hold = g+part([0,-.036,.34])-part([0,0,1])*np.broadcast_to(np.asarray(slide, float), (n,))[:,None]; reach(m, 'Left', ARM, hold-d*.082, w)
    R, _ = m.world(); W = R.copy(); w = np.broadcast_to(np.asarray(w, float), (n,)); W[:,IX['Right Hand']] = mat(slerp(quat(R[:,IX['Right Hand']]), quat(H), w)); W[:,IX['Left Hand']] = mat(slerp(quat(R[:,IX['Left Hand']]), quat(L), w))
    for s, _ in SIDES: W[:,IX[s+' Fingers']] = W[:,IX[s+' Hand']]
    return curl(m.set_world(W), 62, 72)
LOW, AIM, REST, PORT = [(np.array(p), np.array(r, float)) for p, r in (((.12,.02,.22), (22,-14,0)), ((.075,.25,.225), (0,0,0)), ((.15,-.15,.15), (-5,-60,0)), ((.15,-.10,.17), (-22,-55,0)))]          # 銃の構え (握りの位置, 向き): 身構える、ねらう、休む、走る
ramp = lambda t, a, b: (x := np.clip((t-a)/(b-a), 0, 1))*x*(3-2*x)
mixed = lambda a, b, w: tuple(p+(q-p)*np.asarray(w)[:,None] for p, q in zip(a, b))
def shoot(base, n=91):
    """銃を肩に当ててねらい、真ん中で撃つ。反動で跳ね上がった後、ポンプを引いて次の弾を込め、身構えた姿勢に戻る。"""
    t = np.linspace(0, 1, n); m = Motion(np.repeat(one(base, 0).q, n, 0), np.repeat(one(base, 0).hips, n, 0)); f = feet(m); up = ramp(t, .02, .2)*(1-ramp(t, .86, 1)); at, turn = mixed(LOW, AIM, up)
    kick = np.interp(t, [HIT,HIT+.02,HIT+.07,HIT+.16], [0,1,.5,0]); pull = np.interp(t, [.67,.72,.76,.81], [0,1,1,0]); pull = gaussian_filter1d(pull, 1); m.hips[:,2] -= .03*kick
    m.add('Spine', x=-4*kick+3*pull).add('Chest', x=-7*kick+3*up, y=5*pull).add('Neck', x=4*up, z=-6*up).add('Head', x=6*up-5*kick, y=-8*up, z=-9*up)
    for s in f: reach(m, s, LEG, f[s])
    at = at+np.outer(kick, [0,.02,-.075])+np.outer(pull, [0,-.03,-.01]); return above(carry(m, at, turn+np.outer(kick, [-10,0,0])+np.outer(pull, [5,-4,-8]), .12*pull))
def switch(gun, swing, ready, n=28):
    """銃を背中へ回し、入れ替わりに、肩の後ろから近接武器を抜いて身構える。手の中の物は、ちょうど真ん中で入れ替わる。"""
    t = np.linspace(0, 1, n); hold = lambda m, i: Motion(np.repeat(one(m, i).q, n, 0), np.repeat(one(m, i).hips, n, 0)); a, b, c = hold(gun, 0), hold(swing, int(.32*len(swing))), hold(ready, 0); fa, fc = feet(a), feet(c)
    m = blend(blend(a, b, ramp(t, 0, .5)), c, ramp(t, .5, 1)); back = ramp(t, .05, .5)*(1-ramp(t, .5, .9)); m.add('Spine', x=-4*back).add('Chest', x=-5*back, y=16*back); _, p = m.world(); q = p[:,IX['Chest']]
    reach(m, 'Right', ARM, p[:,IX['Right Hand']]+(q+np.array([.17,.30,-.17])-p[:,IX['Right Hand']])*back[:,None])          # 右手は、肩ごしに背中へ
    for s, k in ((s, ramp(t, *w)) for s, w in (('Left',(.05,.45)), ('Right',(.5,.92)))): reach(m, s, LEG, fa[s]+(fc[s]-fa[s])*k[:,None]+np.outer(np.sin(np.pi*k)*.05, [0,1,0]))          # 足は、片方ずつ踏みかえる
    return above(curl(m, 62, 74))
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
def spit(base, n=73):
    """のどにためてのけぞり、真ん中で頭を突き出して吐く。両腕は、反動で後ろへ振れる。"""
    t = np.linspace(0, 1, n); m = Motion(np.repeat(one(base, 0).q, n, 0), np.repeat(one(base, 0).hips, n, 0)); f = feet(m); back = ramp(t, 0, .3)*(1-ramp(t, .38, HIT)); out = ramp(t, .38, HIT)*(1-ramp(t, .62, 1)); gulp = np.sin(t*2*np.pi*9)*back
    m.hips[:,2] += .09*out-.07*back; m.hips[:,1] -= .05*out+.03*back; m.add('Hips', x=5*out-3*back).add('Spine', x=15*out-11*back).add('Chest', x=14*out-17*back+1.5*gulp).add('Neck', x=12*out-14*back+2*gulp).add('Head', x=-12*out-20*back)
    for s, _ in SIDES: q = 1 if s == 'Left' else -1; m.add(s+' Upper Arm', x=34*out-14*back, z=-q*(20*out+14*back)).add(s+' Lower Arm', x=-22*(out+back))
    for s in f: reach(m, s, LEG, f[s])
    return above(curl(m, 16*out, 16*out))
def still(base, n): return Motion(np.repeat(one(base, 0).q, n, 0), np.repeat(one(base, 0).hips, n, 0))
def wield(m, tool, at, G, w=1.):
    """右手に持った物の握りをat (体の根元から見た位置) に置き、向きをGにする。"""
    H = G@rot(*tool[1]).T; reach(m, 'Right', ARM, at-np.einsum('nij,j->ni', H, np.array(tool[0])), w); R, _ = m.world(); W = R.copy(); i = IX['Right Hand']; W[:,i] = mat(slerp(quat(R[:,i]), quat(H), np.broadcast_to(np.asarray(w, float), (len(m),)))); W[:,IX['Right Fingers']] = W[:,i]; return m.set_world(W)
def rampage(base, n=54):
    """斧を両手で持ち、左右に大きく振り続ける。1/4で右から左へ、3/4で左から右へ、刃が正面を通る。脚は歩きや走りの動きに任せる。"""
    t = np.arange(n)/n; m = still(base, n); sweep = lambda t: 100*np.tanh(1.7*np.cos(2*np.pi*t))/np.tanh(1.7); turn, blade = sweep(t+.03), sweep(t); high = np.cos(4*np.pi*t-.9)
    m.add('Spine', x=9-3*high, y=.25*turn).add('Chest', x=7-5*high, y=.4*turn, z=-.05*turn).add('Neck', x=-7, y=-.25*turn).add('Head', x=-10, y=-.28*turn, z=7*np.sin(2*np.pi*t))
    _, p = m.world(); a, b = np.radians(turn*.8), np.radians(blade); at = p[:,IX['Chest']]+np.stack([.40*np.sin(a), .04+.12*high, .10+.36*np.cos(a)], 1); tip = np.radians(-4+16*high); z = np.stack([np.sin(b)*np.cos(tip), np.sin(tip), np.cos(b)*np.cos(tip)], 1)
    roll = np.pi*(ramp(t, .42, .58)+ramp(t, .92, 1.08)-(1-ramp(t, -.08, .08))); y = np.stack([np.cos(b), 0*b, -np.sin(b)], 1); y = unit(y-(y*z).sum(1, keepdims=True)*z); x = np.cross(y, z); c, s = np.cos(roll)[:,None], np.sin(roll)[:,None]; G = np.stack([c*x-s*y, s*x+c*y, z], 2)          # 刃は、いつも振る向きを向く
    wield(m, BAT, at, G); R, p = m.world(); reach(m, 'Left', ARM, at+z*.17-np.array([0,.05,0]), .95); m = upper(curl(m, 72, 78)); m.speed = 0; return m
def pistol(base, n=61):
    """片手で拳銃を突き出し、真ん中で撃つ。反動で、手首と腕が跳ね上がる。"""
    t = np.linspace(0, 1, n); m = still(base, n); f = feet(m); up = ramp(t, 0, .28)*(1-ramp(t, .74, 1)); kick = np.interp(t, [HIT,HIT+.03,HIT+.12,HIT+.3], [0,1,.45,0])
    m.hips[:,2] -= .02*kick; m.add('Spine', x=-3*up-3*kick, y=-10*up).add('Chest', x=-2*up-5*kick, y=-14*up).add('Neck', x=4*up, y=10*up).add('Head', x=2*up-4*kick, y=12*up, z=-10*up).add('Left Upper Arm', x=10*up, z=-10*up)
    _, p = m.world(); at = p[:,IX['Chest']]+np.stack([.10+0*t, .22+.05*kick, .66-.06*kick], 1); wield(m, PISTOL, at, euler('YXZ', np.stack([0*t, -24*kick, -8+0*t], 1)), up)
    for s in f: reach(m, s, LEG, f[s])
    return above(curl(m, 24, 30+42*up))
def throw(base, n=61):
    """体をひねって名刺の束を左の腰に構え、真ん中で右へ振り抜いて投げる。"""
    t = np.linspace(0, 1, n); m = still(base, n); f = feet(m); wind = ramp(t, 0, .32)*(1-ramp(t, .36, .54)); out = ramp(t, .36, .56)*(1-ramp(t, .7, 1)); w = ramp(t, 0, .25)*(1-ramp(t, .76, 1)); swing = ramp(t, .36, .62)
    m.hips[:,2] += .06*out; m.add('Spine', x=5*wind+7*out, y=-20*wind+12*out).add('Chest', x=5*wind+5*out, y=-26*wind+20*out).add('Neck', y=18*wind-12*out).add('Head', x=-6*out, y=22*wind-14*out)
    _, p = m.world(); a = np.radians(-62+124*swing); far = .30+.26*np.sin(np.pi*np.clip((t-.36)/.34, 0, 1)); at = p[:,IX['Chest']]+np.stack([.04+far*np.sin(a), .02+.07*swing, .08+far*np.cos(a)], 1); reach(m, 'Right', ARM, at, w)
    for s in f: reach(m, s, LEG, f[s])
    return above(curl(m, 30, 30+40*wind))
def scream(base, n=85):
    """のけぞって息を吸い、真ん中で前へかがみ込みながら、全身をふるわせて叫ぶ。"""
    t = np.linspace(0, 1, n); m = still(base, n); f = feet(m); back = ramp(t, 0, .34)*(1-ramp(t, .4, HIT)); out = ramp(t, .4, HIT)*(1-ramp(t, .84, 1)); shake = out*np.sin(t*2*np.pi*15)
    m.hips[:,1] -= .03*back+.07*out; m.hips[:,2] += .05*out-.05*back; m.add('Hips', x=6*out-3*back).add('Spine', x=17*out-10*back+1.2*shake).add('Chest', x=13*out-15*back, y=2.5*shake).add('Neck', x=-16*out-8*back).add('Head', x=-27*out-12*back, y=3*shake, z=3*shake)
    for s, _ in SIDES: q = 1 if s == 'Left' else -1; m.add(s+' Upper Arm', x=30*out-26*back+2*shake, z=-q*(42*out+20*back)).add(s+' Lower Arm', x=-34*out-60*back)
    for s in f: reach(m, s, LEG, f[s])
    return above(curl(m, 10+34*out, 10+34*out))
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
    for k, make in (('Spit', spit), ('Pistol', pistol), ('Cards', throw), ('Scream', scream)): C['Zombie'+k] = make(C['ZombieIdle']); C[f'Zombie{k}Upper'] = upper(C['Zombie'+k])          # キャラクターごとのスキル。歩きながらなら、上半身だけを使う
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
    # ---- 銃を持った人間 ----
    g = loop(take('80_03', 2.2, 3.4, 0), .8, 1.1).resample(120, True).turn(28); g.smooth(5, loop=True); g.hips = np.stack([gaussian_filter1d(g.hips[:,i], 5, mode='wrap') for i in range(3)], 1); g.speed = 0; plant(g); low = one(take('80_03', .95, 1.05, 0), 0)
    armed = lambda k, pose: carry(blend(C[k].copy(), Motion(np.repeat(low.q, len(C[k]), 0), np.repeat(low.hips, len(C[k]), 0)), .8, ARMS), *pose)          # 腕は記録の構えを借りて、銃を持つ位置に合わせる
    C['GunIdle'], C['GunWalk'], C['GunRun'] = armed('HumanIdle', REST), armed('HumanWalk', REST), armed('HumanRun', PORT); C['GunShoot'] = shoot(g)
    C['GunStaggerBack'], C['GunStaggerForward'] = [carry(stagger(g, z, x), LOW[0], LOW[1]) for z, x in ((-1, .25), (1, -.2))]; C['GunReady'] = carry(g, *LOW); C['GunSwitch'] = switch(C['GunReady'], C['HumanSwing'], C['HumanReady']); C['ZombieAxeUpper'] = rampage(C['ZombieIdle'])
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
