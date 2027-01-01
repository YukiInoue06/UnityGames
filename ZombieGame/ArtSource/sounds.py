"""効果音を作る。録音された素材 (CC0) を切り出して重ね、ない音は計算で作る。使い方: sounds.py 素材のフォルダ 書き出し先"""
import subprocess, sys, wave
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt, fftconvolve, stft, istft
SR = 44100
SRC = Path(sys.argv[1]) if __name__ == '__main__' else None
rng = np.random.default_rng(7)
T = lambda s: np.arange(int(s*SR))/SR
db = lambda d: 10**(d/20)

# ---- 道具 ----
def load(name):
    """素材を読む。頭の無音は切り、終わりは小さくして消す。"""
    raw = subprocess.run(['ffmpeg','-v','error','-i',str(SRC/(name+'.mp3')),'-ac','1','-ar',str(SR),'-f','f32le','-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(float); return fade(x[max(0, int(np.argmax(np.abs(x) > .02*np.abs(x).max()))-40):], .0005, .04)
def fade(x, a=.002, b=.03):
    x = x.copy(); i, o = int(a*SR), min(int(b*SR), len(x)); x[:i] *= np.linspace(0, 1, i); x[len(x)-o:] *= .5+.5*np.cos(np.linspace(0, np.pi, o)); return x
cut = lambda x, a, b, out=.05: fade(x[int(a*SR):int(b*SR)], .003, out)
hp = lambda x, f, n=2: sosfilt(butter(n, f, 'high', fs=SR, output='sos'), x)
lp = lambda x, f, n=2: sosfilt(butter(n, f, 'low', fs=SR, output='sos'), x)
bp = lambda x, a, b, n=2: sosfilt(butter(n, (a, b), 'band', fs=SR, output='sos'), x)
unit = lambda x: x/np.abs(x).max()
def speed(x, r):
    """再生の速さを変える。rは倍率か、(始め, 終わり)。速いほど高い声になる。"""
    a, b = r if isinstance(r, tuple) else (r, r); n = int(len(x)*2/(a+b)); at = np.cumsum(np.linspace(a, b, n)); return np.interp(at, np.arange(len(x)), x, right=0)
def mix(*parts):
    """(音, 始まる時刻, 大きさdB) を重ねる。"""
    y = np.zeros(max(int(t*SR)+len(x) for x, t, _ in parts))
    for x, t, g in parts: i = int(t*SR); y[i:i+len(x)] += unit(x)*db(g)
    return y
def drive(x, k): return np.tanh(unit(x)*k)/np.tanh(k)               # 少しつぶして、小さなスピーカーでも聞こえる倍音を足す
noise = lambda s: rng.standard_normal(int(s*SR))
decay = lambda s, k: np.exp(-T(s)/k)
def room(x, s, dark, wet):
    """響きを足す。sは長さ (秒)、darkより高い音は響かせない。"""
    h = lp(noise(s)*decay(s, s/5), dark); w = fftconvolve(x, h/np.sqrt((h*h).sum())); w[:len(x)] += 0; y = w*db(wet); y[:len(x)] += x; return y
def sweep(s, path, width=.5, bright=0.):
    """空を切る音。pathは中心の高さ (Hz) の移り変わりで、widthは高さの幅 (オクターブ)。"""
    f, t, z = stft(noise(s), SR, nperseg=512, noverlap=384); c = np.interp(t/s, np.linspace(0, 1, len(path)), np.log2(path)); o = np.log2(np.maximum(f, 20))[:, None]
    z *= np.exp(-.5*((o-c)/width)**2)*(2**(-o*(.5-bright)))/np.sqrt(width); y = istft(z, SR, nperseg=512, noverlap=384)[1][:int(s*SR)]; u = np.linspace(0, 1, len(y)); return y*np.sin(np.pi*u**.75)**2
def grains(s, lo, hi, count, size, env):
    """細かい音の粒。草のこすれや、きらめきに使う。"""
    y = np.zeros(int(s*SR))
    for _ in range(count):
        n = int(size*SR*rng.uniform(.5, 1.6)); at = int(rng.random()*(len(y)-n)); y[at:at+n] += bp(rng.standard_normal(n), lo*rng.uniform(1, 1.6), hi*rng.uniform(.7, 1))*np.hanning(n)*rng.uniform(.3, 1)
    return y*np.interp(np.linspace(0, 1, len(y)), np.linspace(0, 1, len(env)), env)
def thump(s, low, drop, fast, k):
    """太鼓のような低い打音。low+drop (Hz) から、fast秒ほどでlowまで下がる。"""
    return fade(drive(np.sin(2*np.pi*np.cumsum(low+drop*np.exp(-T(s)/fast))/SR)*decay(s, k), 3), .0005, s/2)
def bounce(hits, times):
    """落ちた物が、だんだん小さく、間を詰めて跳ねる。"""
    return mix(*[(speed(h, 1+.06*i), t, -7*i) for i, (h, t) in enumerate(zip(hits, times))])
def voice(x, seconds, pitch, size=1., rough=0.):
    """声を作り変える。secondsの長さに伸ばし、pitchは高さ (Hz) の移り変わり、sizeは口やのどの大きさ (大きいほど低くこもる)。"""
    import pyworld as pw
    f0, t = pw.harvest(x, SR, f0_floor=70, f0_ceil=1400); sp = pw.cheaptrick(x, f0, t, SR); ap = pw.d4c(x, f0, t, SR); v = np.nonzero(f0 > 0)[0]; a, b = v[0], v[-1]
    n = int(seconds/.005); u = np.linspace(0, 1, n); at = np.clip(a+(b-a)*u**1.3, a, b).astype(int); k = np.arange(sp.shape[1]); warp = np.clip(k*size, 0, k[-1])
    p = np.exp(np.interp(u, np.linspace(0, 1, len(pitch)), np.log(pitch)))*(1+.012*np.sin(2*np.pi*5.5*u*seconds)+rough*lp(rng.standard_normal(n*100), 3000)[::100]*.6)
    S = np.array([np.interp(warp, k, sp[i]) for i in at]); A = np.clip(np.array([np.interp(warp, k, ap[i]) for i in at])+rough*.35, 0, 1); y = pw.synthesize(p, np.ascontiguousarray(S), np.ascontiguousarray(A), SR)
    return fade(y*np.interp(np.linspace(0, 1, len(y)), [0, .06, .55, 1], [0, 1, .85, 0]), .005, .06)

# ---- 音の大きさ ----
def loudness(x):
    """人の耳と、スマホのスピーカーでの聞こえ方に近い大きさ (dB)。いちばん大きい1/8秒で測る。"""
    n = max(len(x), SR//4); X = np.fft.rfft(x, n); f = np.maximum(np.fft.rfftfreq(n, 1/SR), 1); a = 12194**2*f**4/((f*f+20.6**2)*np.sqrt((f*f+107.7**2)*(f*f+737.9**2))*(f*f+12194**2))*1.2589
    y = np.fft.irfft(X*a*f*f/(f*f+250**2), n); w = SR//8; c = np.cumsum(np.concatenate([[0], y*y])); return 10*np.log10(((c[w:]-c[:-w])/w).max()+1e-12)
# すぐそばで鳴ったときの大きさ (dB)。unity.pyが、ファイルとの差を SoundPlayer の Volume に書き込む
LOUD = dict(StepGrass=-23, StepHard=-23, StepWood=-23, ClawSwing=-21, BatSwing=-20, PunchSwing=-23, ClawHit=-14, BatHit=-13, PunchHit=-16, LeapJump=-20, LeapLand=-17, GunShot=-9, GunReady=-20, GunReload=-23,
            ZombieAttack=-17, ZombieLeap=-15, ZombieHurt=-17, ZombieDeath=-15, ZombieMoan=-23, ManHurt=-17, WomanHurt=-17, ManDeath=-14, WomanDeath=-15, BodyFall=-19, BatDrop=-23, GunDrop=-22, Absorb=-24, AbsorbDone=-19, LevelUp=-15, Win=-16, GameOver=-18, Begin=-18, GasAlarm=-20,
            ZombieGargle=-17, SpitShot=-19, SpitHit=-15, Drink=-19, Devour=-19, Inject=-19, Shield=-19,
            ZombieRage=-13, AxeHit=-13, PistolShot=-12, CardThrow=-19, CardHit=-17, ZombieScream=-12)
def played(kind):
    """ゲームで鳴らす大きさ。大きい音ほど控えめにして、乱闘で重なっても割れないようにする。足音は、録音の4分の1くらいに聞こえるまで下げる。"""
    return LOUD[kind]-.35*max(LOUD[kind]+23, 0)-(18 if kind.startswith('Step') else 0)
# 打つ音や落ちる音は、響きが長く残ると唸りに聞こえるので、この時間 (秒) を過ぎたら小さくしていく
SHORT = dict(ClawHit=.09, BatHit=.08, PunchHit=.07, LeapLand=.13, BodyFall=.13, StepGrass=.1, StepHard=.12, StepWood=.12, GunShot=.2, AxeHit=.09, PistolShot=.12, CardHit=.06)
VOICE = ('Zombie', 'Man', 'Woman')
def squash(x, k, soft):
    """音の山を抑えて、全体を大きく聞かせる。kが大きいほど強くかかる。softなら、小さい所を持ち上げる。"""
    if not soft: return np.tanh(unit(x)*k)
    e = np.abs(x)/np.abs(x).max(); w = int(.004*SR); e = np.maximum.reduceat(e, np.arange(0, len(e), w)); e = np.interp(np.arange(len(x)), (np.arange(len(e))+.5)*w, np.convolve(np.pad(e, 2, 'edge'), (.1,.2,.4,.2,.1), 'valid')); return np.tanh(unit(x*np.maximum(e, .03)**(-min(.6, .12*np.log2(k))))*k**.6)
def level(kind, clips):
    """LOUDの大きさで鳴らせるように、足りない分だけ山を抑える。同じ種類の音どうしは、大きさをそろえる。"""
    out, goal, soft, used = [], LOUD[kind], kind not in SHORT, []
    for x in clips:
        x = hp(np.pad(x, (0, 200)), 60 if soft else 85); x = x+1.5*hp(x, 450, 1) if kind.startswith(VOICE) else x; t = T(len(x)/SR+1)[:len(x)]
        for k in np.geomspace(1, 24 if soft else 8, 20):
            y = squash(x, k, soft) if k > 1 else x; y = unit(y if soft else y*np.exp(-np.maximum(t-SHORT[kind], 0)/(SHORT[kind]*(3 if kind in ('GunShot', 'PistolShot') else 1))))*db(-1)
            if loudness(y) >= goal+.5: break
        out.append(fade(y, .0005, .02)); used.append(k)
    l = [loudness(x) for x in out]; print(f'{kind:13s}', 'squash', ' '.join(f'{k:.1f}' for k in used), end='  '); return [x*db(max(min(l), goal)-q) if q > goal else x for x, q in zip(out, l)]

def make():
    K = {}; imp, rpg, sci, oga, fs = (lambda n, d=d: load(f'{d}/{n}') for d in ('impact-sounds','rpg-audio','sci-fi-sounds','opengameart','freesound'))
    # 足音: 録音された足音に、草のこすれ、靴底の当たり、床板の鳴りを足す
    K['StepGrass'] = [mix((drive(hp(imp(f'footstep_grass_{i:03d}')[:9000], 90), 2.5), 0, -3), (grains(.17, 2200, 8000, 16, .018, (.2,1,.6,.15,0)), .004, -7)) for i in range(5)]
    K['StepHard'] = [mix((drive(hp(rpg(f'footstep{i:02d}'), 120), 2), 0, 0), (hp(noise(.03)*decay(.03, .006), 2500), .001, -19)) for i in (0, 1, 2, 7, 8)]
    K['StepWood'] = [mix((drive(speed(imp(f'footstep_wood_{i:03d}'), 1.5), 3), 0, -2), (bp(rpg(f'footstep{3+i:02d}'), 250, 2200), 0, -3), (bp(noise(.09)*decay(.09, .02), 380, 620, 3), 0, -11)) for i in range(4)]
    # 攻撃を振る音
    K['ClawSwing'] = [sweep(s, (450, a, 1000), .55, .1) for s, a in ((.2, 2000), (.22, 2400), (.19, 1700))]
    K['BatSwing'] = [mix((sweep(s, (240, a, 380), .5), 0, 0), (sweep(s, (700, 2.4*a, 900), .4), 0, -10)) for s, a in ((.3, 900), (.33, 780), (.28, 1000))]
    K['PunchSwing'] = [sweep(s, (380, a, 600), .5) for s, a in ((.17, 1100), (.19, 950))]
    # 当たった音
    wet = oga('squish-2'); slap = oga('slap-1'); slice_ = rpg('knifeSlice2'); punch = lambda k, i: drive(hp(imp(f'impactPunch_{k}_{i:03d}'), 90), 4)
    K['ClawHit'] = [mix((punch('medium', i), 0, 0), (hp(cut(wet, .02+.1*i, .15+.1*i), 900), .012, -7), (speed(slice_, .9+.08*i), 0, -9), (bp(noise(.08)*decay(.08, .022), 500, 3500), 0, -5)) for i in range(4)]
    K['BatHit'] = [mix((punch('heavy', i), 0, 0), (drive(speed(imp(f'impactWood_medium_{i:03d}'), 2.2), 3), 0, -1), (speed(rpg('chop'), .8+.12*i), 0, -3), (bp(noise(.09)*decay(.09, .025), 350, 2200), 0, -3)) for i in range(3)]
    K['PunchHit'] = [mix((punch('medium', i+2), 0, 0), (speed(slap, .75+.1*i), 0, -4), (bp(noise(.06)*decay(.06, .016), 400, 2200), 0, -5)) for i in range(3)]
    # 飛びつき
    K['LeapJump'] = [mix((sweep(.46, (300, a, 420), .6), 0, 0), (rpg('cloth4'), .02, -12)) for a in (1300, 1550)]
    K['LeapLand'] = [mix((hp(oga(f'ground_slam-{i}'), 70), 0, 0), (drive(speed(imp(f'impactSoft_heavy_{i:03d}'), 1.4), 4), .02, -4), (grains(.2, 1500, 6000, 14, .02, (.6,1,.3,0)), .02, -14)) for i in (1, 4)]
    # 銃: 鋭い破裂、火薬の爆発、低い衝撃の順に重ね、屋外のこだまを足す
    def shot(i, r):
        crack = sum(bp(noise(.3)*np.exp(-T(.3)/k), lo, hi)*g for k, lo, hi, g in ((.0025, 900, 12000, 3.), (.014, 500, 7000, 1.6), (.05, 220, 2600, 1.1))); blast = speed(sci(f'explosionCrunch_{i:03d}'), r)[:int(.5*SR)]; blast = drive(blast*np.exp(-T(len(blast)/SR+1)[:len(blast)]/.11), 4)
        dry = mix((crack, 0, 0), (blast, .001, -2), (thump(.35, 48, 190, .022, .08), .001, -3))
        return mix((dry, 0, 0), (hp(lp(room(dry[:int(.15*SR)], 1.5, 2000, -26), 2000), 120), .05, -13))
    K['GunShot'] = [cut(shot(i, r), 0, 1.3, .5) for i, r in ((0, 1.7), (2, 2.), (3, 1.85))]
    K['GunReady'] = [cut(oga('reload-4'), 0, .43)]
    K['GunReload'] = [cut(oga('reload-1'), 0, .49), speed(cut(oga('reload-1'), 0, .49), .93)]
    # ゾンビの声
    Z = {i: hp(oga(f'zombie-{i}'), 60) for i in range(1, 6)}; R4, R5 = oga('roar-4'), oga('roar-5')
    K['ZombieAttack'] = [cut(Z[3], 0, .76), cut(Z[4], 0, .8), cut(Z[5], 0, .65), cut(R4, 0, .7, .15)]
    K['ZombieLeap'] = [mix((speed(cut(Z[2], .35, 1.5, .3), (1.15, 1.35)), 0, 0), (speed(R4, 1.1), .02, -6)), mix((speed(cut(Z[4], 0, .83, .2), (.85, .95)), 0, 0), (speed(R5, .95), .02, -6))]
    K['ZombieHurt'] = [speed(cut(Z[5], .02, .42, .12), (1.25, 1.05)), speed(cut(Z[3], 0, .45, .15), (1.3, 1.05)), speed(cut(R5, 0, .4, .12), (1.2, 1.))]
    K['ZombieDeath'] = [speed(cut(Z[2], 0, 1.4, .5), (1.1, .72)), speed(cut(Z[5], 0, .65, .2), (1., .5)), speed(cut(R4, 0, .8, .25), (1.15, .6))]
    K['ZombieMoan'] = [cut(Z[1], 0, 1.75, .3), speed(cut(Z[2], 0, 1.5, .4), .9), speed(cut(Z[4], 0, .83, .25), .68)]
    # 人間の声: 録音されたうめきと悲鳴を、男と女の高さに作り変える
    G = fs('gasp-2'); G3 = fs('gasp-3'); S = oga('scream-1'); two = G3[int(2.2*SR):int(2.75*SR)]
    K['ManHurt'] = [voice(G, .3, (150, 205, 140), 1.12, .1), voice(G, .36, (175, 235, 150), 1.12, .15), voice(G, .26, (140, 180, 125), 1.15, .1)]
    K['WomanHurt'] = [voice(G, .28, (300, 420, 290), .92, .06), cut(two, 0, .5, .1), voice(G, .34, (330, 470, 300), .9, .08)]
    K['ManDeath'] = [voice(G, .95, (190, 330, 300, 230, 110), 1.1, .25), voice(G, .75, (240, 300, 200, 95), 1.14, .3)]
    K['WomanDeath'] = [speed(cut(S, .8, 1.7, .25), .7), voice(G, .85, (420, 700, 640, 480, 260), .9, .12), voice(G, .65, (520, 640, 500, 300), .92, .15)]
    # 倒れる音と、落とした武器
    K['BodyFall'] = [mix((lp(hp(oga(f'ground_slam-{a}'), 70), 2600), 0, 0), (drive(speed(imp(f'impactSoft_heavy_{i:03d}'), 1.5), 4), 0, -2), (rpg(f'cloth{i+1}'), .03, -10)) for i, a in enumerate((1, 4, 3))]
    K['BatDrop'] = [bounce([drive(speed(imp(f'impactWood_light_{(i+j)%5:03d}'), .8), 2) for j in range(5)], (0, .19, .31, .39, .44)) for i in (0, 2)]
    K['GunDrop'] = [bounce([mix((imp(f'impactMetal_medium_{(i+j)%5:03d}'), 0, 0), (speed(imp(f'impactWood_medium_{(i+j)%5:03d}'), 1.2), 0, -5)) for j in range(4)], (0, .15, .24, .3)) for i in (0, 1)]
    # 吸い取る: 高まっていく、ざわめく和音。1人分 (1.6秒) より少し長い
    s = 2.1; t = T(s); rise = 2**(t/s*.75); y = np.zeros(len(t))
    for k, f in enumerate((147, 220, 294, 349, 440, 587, 880)): y += np.sin(2*np.pi*np.cumsum(f*rise*(1+.004*np.sin(2*np.pi*(4+k*.7)*t+k)))/SR+k)*(.55+.45*np.sin(2*np.pi*np.cumsum(5+4*t/s+k*.31)/SR+k*2))/(1+k*.35)
    air = sweep(s, (500, 1400, 3000), .6)/np.maximum(np.sin(np.pi*np.linspace(0, 1, len(t))**.75)**2, .05); spark = sum(np.pad(np.sin(2*np.pi*f*T(.12))*decay(.12, .03)*rng.uniform(.3, 1), (int(a*SR), len(t)))[:len(t)] for a, f in zip(np.sort(rng.uniform(.1, 1.95, 34)), rng.choice((1175, 1397, 1760, 2093, 2349, 2794, 3520), 34)*np.linspace(1, 1.4, 34)))
    K['Absorb'] = [fade(mix((y, 0, 0), (air, 0, -8), (spark, 0, -8)), .12, .15)]
    glow = lambda notes, s, k: sum(np.pad(sum(np.sin(2*np.pi*f*h*T(s))*np.exp(-T(s)*h/k)/h**1.6 for h in (1, 2, 3, 4.02))*(1-np.exp(-T(s)/.004)), (int(a*SR), int((1-a)*SR))) for a, f in notes)
    K['AbsorbDone'] = [cut(mix((glow(((0, 587), (.05, 880), (.1, 1175)), .9, .22), 0, 0), (thump(.3, 70, 170, .05, .07), 0, -3), (sweep(.35, (600, 2500, 4000), .6), 0, -9)), 0, .9, .3)]
    # 節目の合図: のこぎり波を重ねた、低い金管のような音
    def brass(freqs, s, open_, k):
        t = T(s); y = sum(((f*(1+d)*t+rng.random()) % 1)*2-1 for f in freqs for d in (-.006, -.002, .003, .007)); f, q, z = stft(y, SR, nperseg=2048, noverlap=1536); c = 250+open_*np.exp(-q/k)*(1-np.exp(-q/.03)); z *= 1/(1+(f[:, None]/c)**4); return fade(istft(z, SR, nperseg=2048, noverlap=1536)[1][:len(t)], .01, s*.45)
    hit = lambda s=.6: thump(s, 48, 110, .035, s/4)
    note = lambda n: 440*2**((n-69)/12)
    K['LevelUp'] = [cut(room(mix((oga('magic-4'), .02, -2), (brass([note(n) for n in (50, 57, 62)], .35, 2200, .2), 0, -5), (brass([note(n) for n in (53, 60, 65, 69)], 1.3, 3000, .5), .3, -3), (hit(), 0, -4), (hit(), .3, -4)), 1.2, 3500, -20), 0, 2.2, .6)]
    K['Win'] = [cut(room(mix(*[(brass([note(n) for n in c], d, 3200, .5), a, -1) for a, d, c in ((0, .5, (50, 57, 62, 65)), (.45, .5, (46, 58, 62, 65)), (.9, .5, (48, 60, 64, 67)), (1.35, 2., (50, 57, 62, 66, 69, 74)))], *[(hit(.8), a, -3) for a in (0, .45, .9, 1.35)]), 2., 3500, -17), 0, 3.9, 1.)]
    K['GameOver'] = [cut(room(mix((brass([note(n) for n in (38, 50, 53, 57)], 1.1, 2600, .5), 0, 0), (speed(brass([note(n) for n in (37, 49, 50, 56)], 2.4, 2400, .9), (1.03, .9)), .8, 0), (hit(1.2), 0, -2), (hit(1.2), .8, 0)), 2.5, 1500, -15), 0, 3.8, 1.4)]
    # タイトル画面から始めるとき: 低い衝撃と、尾を引く咆哮
    K['Begin'] = [cut(room(hp(mix((hit(1.2), 0, -3), (speed(R4, (.88, .62)), .06, 2), (speed(R5, (.8, .6)), .1, -4), (brass([note(n) for n in (38, 45, 50)], 1.6, 1200, .6), .02, -9)), 60), 2.2, 1800, -13), 0, 2.8, 1.2)]
    # 緑の弾: のどを鳴らす、吐く、べちゃっとはじける
    def bubbles(s, count, lo, hi, env):
        """泡がはじける音。1つずつが、高くなりながらすぐに消える。"""
        y = np.zeros(int(s*SR))
        for _ in range(count):
            n = int(rng.uniform(.018, .05)*SR); t = np.arange(n)/SR; at = int(rng.random()*(len(y)-n)); f = rng.uniform(lo, hi); y[at:at+n] += np.sin(2*np.pi*np.cumsum(f*(1+t*rng.uniform(6, 16)))/SR)*np.exp(-t*SR/n*4)*rng.uniform(.4, 1)
        return y*np.interp(np.linspace(0, 1, len(y)), np.linspace(0, 1, len(env)), env)
    def gargle(x, r, beat, s=.55):
        x = speed(x, r)[:int(s*SR)]; t = T(len(x)/SR+1)[:len(x)]; return fade(x*(.35+.65*np.abs(np.sin(np.pi*np.cumsum(beat*(1+.5*t/s+.12*np.sin(t*41)))/SR))**1.5), .01, .2)
    K['ZombieGargle'] = [mix((gargle(z, r, b), 0, 0), (bubbles(.5, 22, 260, 900, (.5,1,1,.3)), .02, -5), (hp(speed(wet, .7)[:int(.4*SR)], 500), .04, -9)) for z, r, b in ((cut(Z[1], .1, 1.2), (.95, 1.25), 26), (cut(Z[4], 0, .83), (.8, 1.1), 30), (cut(Z[2], .2, 1.3), (.85, 1.2), 23))]
    K['SpitShot'] = [mix((sweep(.2, (a, 1500, 600), .7, .1), 0, 0), (thump(.12, 130, 420, .02, .03), 0, -4), (speed(cut(wet, .02, .2), 1.35), .01, -3), (bubbles(.16, 7, 500, 1600, (1,.6,0)), .02, -8)) for a in (3600, 3000, 4200)]
    K['SpitHit'] = [mix((speed(wet, q), 0, 0), (bp(noise(.12)*decay(.12, .028), 350, 3200), 0, -2), (thump(.16, 75, 200, .02, .04), 0, -3), (bubbles(.42, 16, 420, 1500, (.3,1,.6,.25,0)), .05, -7), (grains(.35, 1500, 6000, 12, .012, (0,1,.5,.2,0)), .05, -12)) for q in (.8, .95, .7)]
    # ガスが動き出すときの、遠くのサイレン。手回しの警報機のように、ゆっくり上がって下がる
    def siren(s, lo, hi):
        t = T(s); f = lo+(hi-lo)*np.interp(t/s, (0, .34, .52, 1), (0, 1, 1, .12))**1.1; at = np.cumsum(f*(1+.004*np.sin(t*31)))/SR; y = sum(np.sin(2*np.pi*h*at+h)*a for h, a in ((1, 1), (2, .55), (3, .42), (4, .2), (5, .16), (7, .07)))
        return fade(y*np.interp(t/s, (0, .12, .55, 1), (.2, 1, .9, 0)), .05, .5)
    K['GasAlarm'] = [cut(room(hp(lp(mix((siren(3.2, 170, 430), 0, 0), (siren(3.2, 204, 516), .02, -4), (bp(noise(3.2)*np.interp(T(3.2)/3.2, (0, .3, 1), (0, 1, 0)), 900, 4200), 0, -20)), 2600), 190), 2.6, 2200, -9), 0, 4.6, 1.6)]
    # 拾う物: ビンの液を飲み干す音、脳みそにかぶりつく音、注射器を打って脈が速くなる音、盾を打ち鳴らす音。どれも、最後に明るい音を足して、よい物だと分かるようにする
    chime = lambda notes, k: glow([(a, note(n)) for a, n in notes], .75, k)
    K['Drink'] = [cut(mix((hp(oga(f'drink-{i}'), 120), 0, 0), (speed(imp(f'impactGlass_light_{j:03d}'), 1.15), 0, -9), (bubbles(.4, 12, 380, 1100, (.4,1,.6,0)), .08, -9), (chime(((.12, 76), (.2, 81), (.28, 88)), .2), .04, -7)), 0, 1.1, .5) for i, j in ((3, 0), (2, 2), (4, 3))]
    K['Devour'] = [cut(mix((hp(cut(oga(f'eat-{i}'), 0, .55, .15), 120), 0, 0), (hp(cut(wet, .02+.1*j, .2+.1*j), 700), .02, -8), (chime(((.06, 74), (.13, 78), (.2, 81)), .16), .04, -6)), 0, .95, .4) for i, j in ((1, 0), (4, 1), (5, 2))]
    K['Inject'] = [cut(mix((speed(imp(f'impactMetal_light_{i:03d}'), 1.7), 0, -6), (sweep(.3, (5600, 3600, 1900), .5, .3), .03, -3), *[(thump(.22, 62, 150, .03, .06), t, g) for t, g in ((.16, -11), (.29, -13), (.52, -13), (.64, -15))], (chime(((.10, 69), (.17, 76), (.23, 81), (.28, 84)), .2), .04, -6)), 0, 1.15, .45) for i in (0, 2, 3)]
    K['Shield'] = [cut(mix((speed(imp(f'impactMetal_heavy_{i:03d}'), 1.1), 0, 0), (thump(.25, 80, 160, .03, .07), 0, -12), (chime(((.05, 62), (.05, 69), (.17, 74), (.28, 78)), .3), .03, -5)), 0, 1.15, .5) for i in (0, 1, 3)]
    # キャラクターごとのスキル: 斧で暴れ出す雄たけび、斧が食い込む音、拳銃、名刺を投げる音と当たる音、金切り声
    K['ZombieRage'] = [cut(room(mix((speed(R4, a), 0, 0), (speed(R5, b), .05, -2), (speed(cut(Z[2], .2, 1.5, .4), c), .02, -4)), .5, 2600, -20), 0, 1.5, .5) for a, b, c in (((1.05, .78), (.92, .7), (1.1, .8)), ((.98, .74), (.86, .7), (1.2, .85)))]
    K['AxeHit'] = [mix((punch('heavy', i), 0, 0), (speed(rpg('chop'), .7+.1*i), 0, -1), (speed(slice_, .7+.06*i), .004, -7), (hp(cut(wet, .03+.1*i, .2+.1*i), 700), .015, -7), (speed(imp(f'impactMetal_light_{i:03d}'), 1.3), 0, -13), (bp(noise(.09)*decay(.09, .024), 300, 2400), 0, -4)) for i in range(3)]
    def small_shot(i):
        crack = sum(bp(noise(.25)*np.exp(-T(.25)/k), lo, hi)*g for k, lo, hi, g in ((.002, 1400, 13000, 3.), (.009, 700, 8000, 1.7), (.03, 320, 3200, .9))); dry = mix((crack, 0, 0), (thump(.18, 90, 320, .014, .035), .001, -4), (speed(imp(f'impactMetal_light_{i:03d}'), 1.9), .012, -15)); return mix((dry, 0, 0), (hp(lp(room(dry[:int(.1*SR)], 1.0, 2600, -26), 2600), 200), .04, -14))
    K['PistolShot'] = [cut(small_shot(i), 0, .8, .35) for i in (0, 1, 3)]
    K['CardThrow'] = [mix((sweep(.22, (700, a, 1400), .6), 0, 0), *[(speed(rpg(f'bookFlip{1+(i+j)%3}'), 2.1+.15*j)[:int(.12*SR)], .02+.022*j, -5) for j in range(4)]) for i, a in enumerate((3200, 3900))]
    K['CardHit'] = [mix((speed(slap, 1.35+.15*i), 0, -2), (speed(slice_, 1.5+.1*i)[:int(.1*SR)], 0, -4), (bp(noise(.05)*decay(.05, .01), 1200, 7000), 0, -3)) for i in range(3)]
    K['ZombieScream'] = [cut(room(mix((speed(cut(S, .75, 1.75, .3), (a, a*.86)), 0, 0), (speed(cut(S, .8, 1.7, .25), (a*.74, a*.66)), .01, -3), (speed(R5, 1.25), .01, -7), (bp(noise(.9)*np.interp(T(.9)/.9, (0, .08, .6, 1), (0, 1, .7, 0)), 2500, 7500), 0, -13)), .8, 3600, -18), 0, 1.5, .5) for a in (1.0, 1.08)]
    assert K.keys() == LOUD.keys(); return {k: level(k, v) for k, v in K.items()}

if __name__ == '__main__':
    out = Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True); total = 0
    made = make()                        # 途中で失敗しても、前の音が消えないように、全部できてから入れ替える
    for p in out.glob('*.wav'): p.unlink()
    for kind, clips in made.items():
        for i, x in enumerate(clips):
            with wave.open(str(out/(kind+(str(i+1) if len(clips) > 1 else '')+'.wav')), 'wb') as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes(np.round(np.clip(x, -1, 1)*32767).astype('<i2').tobytes())
            total += len(x)/SR
        print(f'{kind:13s} {len(clips)} goal {LOUD[kind]}  ' + '  '.join(f'{len(x)/SR:.2f}s {loudness(x):.0f}dB' for x in clips))
    print(f'{total:.0f} s')
