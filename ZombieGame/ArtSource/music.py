"""ロビーの曲を作る。録音された楽器の音 (CC0) を、下の楽譜のとおりに並べて響かせる。使い方: music.py 録音のフォルダ 書き出すファイル (.ogg)
曲は16小節で繰り返す。ファイルに入るのは16小節と、そのあとに残る響き。響きに重ねて次の回を始めると、つなぎ目が分からない (LobbyMusic.cs)。"""
import subprocess, sys
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from sounds import loudness
SR = 44100; BEAT = 60/72; BAR = 4*BEAT; BARS = 16
LOOP = BARS*BAR; TAIL = 5.0                     # 繰り返す長さと、そのあとに残る響き (秒)
LOUD = -27                                      # ゲームで鳴らす大きさ (dB)。測り方は効果音 (sounds.py の LOUD) と同じ
rng = np.random.default_rng(66); db = lambda d: 10**(d/20)

# ---- 楽器 ----  高さ (MIDIの番号。60がまん中のド) → 録音。ない高さは、いちばん近い録音の速さを変えて作る
NOTES = {n: i for i, n in enumerate(('C','C#','D','D#','E','F','F#','G','G#','A','A#','B'))}
def named(form, names, up):
    """弦の録音は、名前が実際の高さより1オクターブ低い。そのときはupを1にする。"""
    return {NOTES[n[:-1]]+12*(int(n[-1])+1+up): form.format(n) for n in names.split()}
BANK = {'piano': {21+2*i: f'Keys/Upright Piano/Player_dyn2_rr1_{i:03}.wav' for i in range(12, 34, 2)},
        'bass': named('Strings/Solo Contrabass/SusVib/BKCtbss_SusVib_{}_v1_rr1.wav', 'G0 A#0 C1 D1 F#1 A1', 1),
        'cello': named('Strings/Cello Section/susvib/susvib_{}_v1_1.wav', 'G1 B1 D2 F2 A2', 1),
        'viola': named('Strings/Viola Section/susvib/ViolaEns_susvib_{}_v1_1.wav', 'B2 D3 F3 A3', 1),
        'violin': named('Strings/Violin Section/susVib/VlnEns_susVib_{}_v1.wav', 'G4 B4', 1),
        'shiver': named('Strings/Violin Section/Trem/VlnEns_Trem_{}_v1.wav', 'B4 D5', 1),
        'harp': named('Strings/Harp/KSHarp_{}_mf.wav', 'A4 E5 B5', 0)}
HITS = {'heart': 'BDrumNewhit_v3_rr1_Sum', 'gong': 'gongHit_p', 'swell': 'susCymb1-cresc-Median_v1', 'bow1': 'susCymb1-bow-1', 'bow3': 'susCymb1-bow-3', 'bow4': 'susCymb1-bow-4', 'groan': 'bassdrum_rub3_v1', 'groan2': 'bassdrum_rub4_v1'}
HITS = {k: f'Percussion/{v}.wav' for k, v in HITS.items()}

# ---- 楽譜 ----  (小節, 拍, 高さ, 長さ (拍), 強さ (dB))。小節も拍も1から数える。ニ短調
def line(bar, text, d=0):
    """1小節の旋律。「高さ:長さ」を並べる。-は休み。"""
    at = 1.0
    for word in text.split():
        n, _, k = word.partition(':'); k = float(k or 1)
        if n != '-': yield bar, at, NOTES[n[:-1]]+12*(int(n[-1])+1), k, d-(1.5 if at != 1 else 0)
        at += k
MELODY = ['D5 A5 G#5 F5', 'E5:2 D5:2', 'D5 A#5 A5 F5', 'D5:3 -', 'D5 A#5 G5 E5', 'F5:1.5 E5:.5 D5:2', 'C#5 E5 G5 A#5', 'A5:2 G5 E5',
          'D5 A5 G#5 F5', 'E5 F5 A5:2', 'C6 A5 G5 F5', 'A5:3 G5', 'A#5 G5 D#5 A#4', 'D#5:1.5 F5:.5 G5:2', 'A5 E5 C#5 A4', 'C#5:3 -']
# 2小節ごとの和音: コントラバス、チェロ、ビオラ、ピアノの左手
CHORDS = [('D2', 'D3 A3', '', 'D3 A3'), ('A#1', 'A#2 F3', 'D4', 'A#2 F3'), ('G1', 'G2 D3', 'A#3 D4', 'G2 D3'), ('A1', 'A2 E3', 'C#4 G4', 'A2 E3'),
          ('D2', 'D3 A3', 'F4 A4', 'D3 A3'), ('F2', 'F2 C3', 'F4 C4', 'F3 C4'), ('D#2', 'D#3 A#3', 'G4 A#3', 'D#3 A#3'), ('A1', 'A2 E3', 'E4 C#4', 'A2 E3')]
VIOLIN = [(9, 'A5:8'), (11, 'C6:4'), (12, 'A5:4'), (13, 'A#5:4'), (14, 'G5:4'), (15, 'A5:8')]
SHIVER = [(7, 'A#5:8', -4), (13, 'D#6:8', -3), (15, 'C#6:8', 0)]
EFFECTS = [('gong', 1, 1, -11, 0), ('gong', 9, 1, -6, 0), ('swell', 9, 1, -8, .3), ('swell', 15, 1, -11, -.3), ('bow1', 3, 3, -9, -.7), ('bow3', 6, 2, -9, .7), ('bow4', 8, 3, -9, -.4), ('bow1', 11, 3, -11, .6), ('bow4', 14, 3, -9, .6),
           ('groan', 4, 2, -14, .4), ('groan2', 10, 3, -13, -.5), ('groan', 16, 1, -15, .2)]

# ---- 鳴らす ----
raw = {}
def record(path):
    if path not in raw:
        x = np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',str(SRC/path),'-ac','2','-ar',str(SR),'-f','f32le','-'], capture_output=True, check=True).stdout, np.float32).reshape(-1, 2).astype(float)
        a = np.abs(x).max(1); x = x[max(0, int(np.argmax(a > .03*a.max()))-60):]; raw[path] = x/db(loudness(x.mean(1)))     # 頭の無音を切り、大きさをそろえる
    return raw[path]
def note(kind, pitch, cents=0.):
    root = min(BANK[kind], key=lambda n: abs(n-pitch)); x = record(BANK[kind][root]); r = 2**((pitch-root+cents/100)/12); at = np.arange(int((len(x)-1)/r))*r
    return np.stack([np.interp(at, np.arange(len(x)), x[:, c]) for c in (0, 1)], 1)
def shape(x, attack, hold, release):
    """弓で弾く音の、ふくらみと消え方 (秒)。"""
    n = min(len(x), int((hold+release)*SR)); t = np.arange(n)/SR; up = np.sin(np.pi/2*np.clip(t/attack, 0, 1))**2; end = min(hold+release, n/SR); down = np.sin(np.pi/2*np.clip((end-t)/release, 0, 1))**2
    return x[:n]*(up*down)[:, None]
def place(track, x, seconds, d, pan=0.):
    """panは-1 (左) から1 (右)。"""
    i = int(seconds*SR); n = min(len(x), len(track)-i); side = np.array([np.cos((pan+1)*np.pi/4), np.sin((pan+1)*np.pi/4)])*2**.5; track[i:i+n] += x[:n]*side*db(d)
when = lambda bar, beat: (bar-1)*BAR+(beat-1)*BEAT
def hall(x, seconds, dark, before=.02):
    """広くて暗い部屋の響き。左右で別々に響かせると、広がって聞こえる。"""
    t = np.arange(int(seconds*SR))/SR; out = np.zeros_like(x)
    for c in (0, 1):
        h = np.zeros(len(t))
        for low, high, k in ((120, 500, 1.), (500, 2000, .8), (2000, dark, .45)): h += sosfilt(butter(2, (low, high), 'band', fs=SR, output='sos'), rng.standard_normal(len(t)))*10**(-3*t/(seconds*k))
        h *= np.clip(t/.03, 0, 1); h = np.concatenate([np.zeros(int(before*SR)), h/np.sqrt((h*h).sum())]); out[:, c] = fftconvolve(x[:, c], h)[:len(x)]
    return out
def compose():
    size = int((LOOP+TAIL+4)*SR); near, far = np.zeros((size, 2)), np.zeros((size, 2)); late = lambda: rng.uniform(0, .018)
    for bar, text in enumerate(MELODY, 1):
        full = bar > 8
        for b, at, p, k, d in line(bar, text):
            # 調律の狂った古いピアノ。1音ずつ、少しだけ高さがずれる
            x = note('piano', p, rng.uniform(-9, 5)); place(near, shape(x, .002, k*BEAT+1.6, 1.4), when(b, at)+late(), d-(5 if full else 7)+rng.uniform(-1.5, .5), .05)
            if full: place(far, shape(note('harp', p), .002, k*BEAT+1.2, 1.2), when(b, at)+.01+late(), d-13, -.35)
    for i, (bass, cello, viola, left) in enumerate(CHORDS):
        bar = 1+2*i; full = i > 3; span = 2*BAR; one = lambda text: [p for _, _, p, _, _ in line(bar, ' '.join(f'{n}:0' for n in text.split()))]
        for p in one(bass): place(near, shape(note('bass', p), .5, span-.1, 1.3), when(bar, 1), -14 if full else -18, 0)
        for j, p in enumerate(one(cello)): place(far, shape(note('cello', p), .7, span-.1, 1.5), when(bar, 1)+.03*j, (-12 if full else -18)-2*j, .3)
        for j, p in enumerate(one(viola)): place(far, shape(note('viola', p), 1.1, span-.2, 1.5), when(bar, 1)+.05, (-13 if full else -19)-j, -.3+.3*j)
        root, fifth = one(left)
        for b in (bar, bar+1): place(near, shape(note('piano', root, -4), .002, 2.6, 1.5), when(b, 1)+late(), -14, -.15); place(near, shape(note('piano', fifth, 3), .002, 1.6, 1.4), when(b, 3)+late(), -18, -.15)
    for bar, text in VIOLIN:
        for b, at, p, k, d in line(bar, text): place(far, shape(note('violin', p), 1.2, k*BEAT-.1, 1.4), when(b, at), -12, -.45)
    for bar, text, d in SHIVER:
        # だんだん近づいてくるように、ふるえながら大きくなる
        for b, at, p, k, _ in line(bar, text): x = shape(note('shiver', p), k*BEAT*.95, k*BEAT-.05, .5); place(far, x, when(b, at), d-15, -.6)
    for bar in range(1, BARS+1):
        if bar % 2 == 0 and bar < 9: continue                                    # 心臓の音。前半は1小節おき
        for beat, d in ((1, -21), (1.38, -25)): place(near, record(HITS['heart']), when(bar, beat), d+(2 if bar > 8 else 0))
    for kind, bar, beat, d, pan in EFFECTS:
        x = record(HITS[kind]); lead = 0.
        if kind == 'swell': lead = np.argmax(np.convolve(np.abs(x).max(1), np.ones(4410), 'same'))/SR                # いちばん大きくなる所を、小節の頭に合わせる
        start = when(bar, beat)-lead; x = x[max(0, int(-start*SR)):]; place(far, shape(x, .05, 7, 3), max(0, start), d-9, pan)
    wind = np.stack([sosfilt(butter(2, (180, 900), 'band', fs=SR, output='sos'), rng.standard_normal(size)) for _ in 'LR'], 1); t = np.arange(size)/SR
    wind *= (.55+.45*np.sin(2*np.pi*t/LOOP*np.array([3, 5])[:, None]+np.array([0, 2])[:, None])).T*np.sin(np.pi/2*np.clip(np.minimum(t/TAIL, (LOOP+TAIL-t)/TAIL), 0, 1))[:, None]; far += wind*db(-41)
    dry = near+far*.55; y = dry+hall(near, 2.6, 5000)*db(-9)+hall(far, 3.6, 6000)*db(-3)
    y = sosfilt(butter(2, 32, 'high', fs=SR, output='sos'), y, axis=0); mid = sosfilt(butter(1, (250, 2500), 'band', fs=SR, output='sos'), y, axis=0); y += mid*.35                # スマホの小さなスピーカーでも旋律が聞こえるように、中ほどの高さを足す
    y = y[:int((LOOP+TAIL)*SR)]; y[-int(1.5*SR):] *= (.5+.5*np.cos(np.linspace(0, np.pi, int(1.5*SR))))[:, None]
    e = np.sqrt(fftconvolve((y*y).mean(1), np.hanning(SR//4)/np.hanning(SR//4).sum(), 'same').clip(1e-12)); top = np.percentile(e, 80); y *= (np.maximum(e/top, 1)**-.35)[:, None]              # 大きすぎる所だけ、少し抑える
    y = np.tanh(y/np.abs(y).max()*1.1); return y*db(LOUD-loudness(y.mean(1)))
def looped(y, times=2):
    """ゲームと同じように、響きに重ねて繰り返す。聞いて確かめるためのもの。"""
    n = int(LOOP*SR); out = np.zeros((n*times+len(y)-n, 2))
    for i in range(times): out[i*n:i*n+len(y)] += y
    return out
def write(y, path, *options):
    subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','2','-i','-','-fflags','+bitexact','-flags','+bitexact',*options,str(path)], input=y.astype(np.float32).tobytes(), check=True)
if __name__ == '__main__':
    SRC = Path(sys.argv[1]); out = Path(sys.argv[2]); out.parent.mkdir(parents=True, exist_ok=True); y = compose(); write(y, out, '-c:a', 'libvorbis', '-q:a', '6')
    print(f'{out.name}: {len(y)/SR:.2f} s, loop {LOOP:.3f} s, peak {20*np.log10(np.abs(y).max()):.1f} dB, loudness {loudness(y.mean(1)):.1f} dB')
    if len(sys.argv) > 3: write(looped(y), sys.argv[3], '-b:a', '192k')
