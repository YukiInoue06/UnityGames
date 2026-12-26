"""木・茂み・草。葉の付いた枝を1枚の画像に描き、板に貼って重ねる。頂点の色 = 明るさ(RGB)と揺れ(A)。"""
import math, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import uniform_filter
from sdf import noise, V, F
SS = 4; N = 1024; CELL = {'leafA': (0,0,320,320), 'leafB': (320,0,320,320), 'leafC': (640,0,384,320), 'pine': (0,320,512,256), 'grassA': (512,320,256,256), 'grassB': (768,320,256,256), 'flowerA': (0,576,256,256), 'flowerB': (256,576,256,256), 'dry': (512,576,256,256), 'bush': (768,576,256,256), 'bark': (0,832,1024,192)}
def cell(k, e=2): x, y, w, h = CELL[k]; return (x+e)/N, 1-(y+h-e)/N, (x+w-e)/N, 1-(y+e)/N
def texture(path):
    im = Image.new('RGBA', (N*SS, N*SS), (0,0,0,0)); g = np.random.default_rng(5)
    def leaf(d, x, y, l, a, w, c, rib=True):
        ca, sa = math.cos(a), math.sin(a); p = [(t*l, w*l*math.sin(math.pi*min(t**.8, 1))) for t in np.linspace(0, 1, 7)]; q = p+[(u, -v) for u, v in p[::-1]]; d.polygon([(x+u*ca-v*sa, y+u*sa+v*ca) for u, v in q], fill=c+(255,)); d.polygon([(x+u*ca-v*sa, y+u*sa+v*ca) for u, v in p], fill=tuple(int(i*.86) for i in c)+(255,)); rib and d.line([(x, y), (x+l*.95*ca, y+l*.95*sa)], fill=tuple(int(min(i*1.22, 255)) for i in c)+(255,), width=SS)
    def mix(cs): a, b = g.integers(len(cs), size=2); t = g.uniform(); k = g.uniform(.72, 1.18); return tuple(int(np.clip((cs[a][i]*(1-t)+cs[b][i]*t)*k, 0, 255)) for i in range(3))
    def patch(k, fn): x, y, w, h = CELL[k]; t = Image.new('RGBA', (w*SS, h*SS), (0,0,0,0)); fn(ImageDraw.Draw(t), w*SS, h*SS); im.paste(t, (x*SS, y*SS))
    def branch(cs, ln, wd, n, twig=(74,58,42)):
        def f(d, w, h):
            pts = []; root = (w*.5, h*.97)
            for k in range(7):
                a = -math.pi/2+(k-3)*.36+g.uniform(-.1,.1); L = h*(.86-.045*abs(k-3)**1.4)*g.uniform(.86,1); e = (root[0]+math.cos(a)*L, root[1]+math.sin(a)*L); b = g.uniform(-.1,.1)*w; q = [(root[0]+(e[0]-root[0])*t+b*math.sin(math.pi*t), root[1]+(e[1]-root[1])*t) for t in np.linspace(0,1,12)]; d.line(q, fill=twig+(255,), width=int(2.2*SS)); pts += [(p, a) for p in q[3:]]
            o = [(pts[i][0], pts[i][1]) for i in g.integers(len(pts), size=n)]; o.sort(key=lambda v: v[0][1]*g.uniform(.6,1.4))
            for (x, y), a in o:
                x += g.normal(0,.045)*w; y += g.normal(0,.03)*h
                l = ln*SS*g.uniform(.7,1.2); b = a+g.uniform(-1.5,1.5); x = min(max(x, l*.7), w-l*.7); y = min(max(y, l), h-l*.3); leaf(d, x-math.cos(b)*l*.3, y-math.sin(b)*l*.3, l, b, wd, mix(cs))
        return f
    G1 = [(86,108,48),(108,126,58),(66,90,42),(128,138,70)]; G2 = [(66,92,46),(84,108,52),(52,76,40)]; G3 = [(142,132,62),(168,126,54),(116,122,58),(150,96,44)]
    patch('leafA', branch(G1, 30, .30, 620)); patch('leafB', branch(G2, 29, .32, 620)); patch('leafC', branch(G3, 30, .30, 640)); patch('bush', branch([(74,98,46),(94,116,54),(58,82,42)], 20, .32, 700))
    def pine(d, w, h):
        d.line([(w*.02,h*.5),(w*.97,h*.5)], fill=(72,56,42,255), width=5*SS)
        for x in np.linspace(.03, .97, 22):
            for s in (-1, 1):
                L = h*.49*(1-.58*x)*g.uniform(.72,1); a = s*(.92+g.uniform(-.16,.16)); X, Y = x*w, h*.5; ex, ey = X+math.cos(a)*L, Y+math.sin(a)*L; d.line([(X,Y),(ex,ey)], fill=(66,52,38,255), width=2*SS)
                for t in np.linspace(.0, 1, 34):
                    for q in (-1, 1): b = a+q*g.uniform(.35,.85); l = 15*SS*g.uniform(.7,1.15); px, py = X+(ex-X)*t, Y+(ey-Y)*t; d.line([(px,py),(px+math.cos(b)*l, py+math.sin(b)*l)], fill=mix([(52,80,52),(72,100,62),(42,66,46)])+(255,), width=int(2.3*SS))
        for t in np.linspace(.0, 1, 80):
            for q in (-1, 1): b = q*g.uniform(.4,.9); l = 13*SS*g.uniform(.7,1.1); px = (.04+.93*t)*w; d.line([(px,h*.5),(px+math.cos(b)*l*.9, h*.5+math.sin(b)*l)], fill=mix([(58,86,54),(78,104,64)])+(255,), width=int(1.7*SS))
    patch('pine', pine)
    def grass(cs, n, hh, fl=None):
        def f(d, w, h):
            for k in range(n):
                x = w*(.5+g.normal(0,.16)); L = h*hh*g.uniform(.45,1); a = (x/w-.5)*1.5+g.normal(0,.22); b = a+g.uniform(-.5,.5); W = 3.6*SS*g.uniform(.7,1.2); q = []; X, Y = x, h; c = mix(cs)
                for t in np.linspace(0, 1, 7): q.append((X, Y, W*(1-t)**.7)); an = a+(b-a)*t*1.3; X += math.sin(an)*L/6; Y -= math.cos(an)*L/6
                q = [(min(max(u, W), w-W), max(v, 3), ww) for u, v, ww in q]
                for (x0,y0,w0), (x1,y1,w1) in zip(q, q[1:]): t = 1-(y0/h); s = .50+.62*t; d.polygon([(x0-w0,y0),(x0+w0,y0),(x1+w1,y1),(x1-w1,y1)], fill=tuple(int(min(i*s*1.05, 255)) for i in c)+(255,))
                if fl and k % 9 == 0:
                    X, Y, _ = q[-1]; r = 9*SS*g.uniform(.8,1.1); X = min(max(X, r), w-r); Y = max(Y, r)
                    for p in range(6): t = p*math.pi/3; d.ellipse([X+math.cos(t)*r*.55-r*.42, Y+math.sin(t)*r*.4-r*.36, X+math.cos(t)*r*.55+r*.42, Y+math.sin(t)*r*.4+r*.36], fill=fl+(255,))
                    d.ellipse([X-r*.3,Y-r*.26,X+r*.3,Y+r*.26], fill=(196,150,48,255))
        return f
    gc = [(104,122,58),(86,106,50),(124,134,72)]; patch('grassA', grass(gc, 60, .92)); patch('grassB', grass(gc, 46, .74)); patch('dry', grass([(150,138,84),(128,126,72),(170,154,98)], 44, .95)); patch('flowerA', grass(gc, 34, .9, (222,206,98))); patch('flowerB', grass(gc, 34, .88, (218,214,220)))
    im = im.resize((N, N), Image.LANCZOS); a = np.asarray(im).astype(F)/255; al = a[...,3]; rgb = a[...,:3]*1.; w = (al > .5).astype(F)      # 透明な所にも近くの葉の色を広げておく (縁が黒くならない)
    acc = rgb*w[...,None]; W = w.copy()
    for r in (2,4,8,16,40): b = lambda z: uniform_filter(z, 2*r+1); s = np.stack([b(acc[...,i]) for i in range(3)], -1); t = b(W); m = (W < .5) & (t > 1e-4); acc[m] = (s[m]/t[m][:,None]); W[m] = 1
    x, y, bw, bh = CELL['bark']; u, v = np.meshgrid(np.arange(bw), np.arange(bh)); th = u/bw*2*math.pi; P = np.stack([np.cos(th).ravel()*3, v.ravel()*.018, np.sin(th).ravel()*3], 1).astype(F); r = 1-np.abs(noise(P*V(2.6,.55,2.6), 1., 3)+.5*noise(P*V(6,1.6,6), 1., 4)); f = noise(P*V(16,6,16), 1., 5); c = V(.34,.27,.20)*(.45+.62*np.clip(r, 0, 1)[:,None]+.12*f[:,None]); mo = np.clip(noise(P*V(1.2,.4,1.2), 1., 7)*1.3-.2, 0, .5)[:,None]; c = c+(V(.27,.31,.17)-c)*mo; acc[y:,:] = c.reshape(bh,bw,3)[:N-y]; al[y:,:] = 1
    Image.fromarray((np.clip(np.dstack([acc, al]), 0, 1)*255+.5).astype('u1')).save(path)
class Foliage:
    def __init__(s): s.p, s.n, s.u, s.c, s.t, s.k = [], [], [], [], [], 0
    def put(s, p, n, u, c, t): s.p.append(np.asarray(p,float)); s.n.append(np.asarray(n,float)); s.u.append(np.asarray(u,float)); s.c.append(np.asarray(c,float)); s.t.append(np.asarray(t,int)+s.k); s.k += len(p)
    def tube(s, pts, rad, n=8, vs=1., amb=(.55,1.)):
        """枝や幹。円周に沿って樹皮を貼る。"""
        pts = np.array(pts, float); u0, v0, u1, v1 = cell('bark', 4); P, Nn, U, C = [], [], [], []; L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]; ref = np.array([1.,0,0])
        for i, (p, r) in enumerate(zip(pts, rad)):
            d = pts[min(i+1, len(pts)-1)]-pts[max(i-1, 0)]; d /= np.linalg.norm(d); a = np.cross(d, ref); a = a/np.linalg.norm(a) if np.linalg.norm(a) > .1 else np.array([0,0,1.]); b = np.cross(d, a); t = np.linspace(0, 2*math.pi, n+1); q = np.outer(np.cos(t), a)+np.outer(np.sin(t), b); P.append(p+q*r); Nn.append(q); vv = (L[i]*vs*.55) % 2; vv = vv if vv <= 1 else 2-vv; U.append(np.stack([u0+(u1-u0)*t/(2*math.pi)*min(1, 1 if r > .1 else .45), np.full(n+1, v0+(v1-v0)*vv)], 1)); e = amb[0]+(amb[1]-amb[0])*min(p[1]/1.2, 1); C.append(np.tile([e,e,e,0], (n+1,1)))
        t = [(j*(n+1)+i, j*(n+1)+i+n+1, j*(n+1)+i+1) for j in range(len(pts)-1) for i in range(n)]+[(j*(n+1)+i+1, j*(n+1)+i+n+1, j*(n+1)+i+n+2) for j in range(len(pts)-1) for i in range(n)]; P, Nn = np.concatenate(P), np.concatenate(Nn); t = np.array(t); f = np.cross(P[t[:,1]]-P[t[:,0]], P[t[:,2]]-P[t[:,0]]); fl = (f*Nn[t[:,0]]).sum(1) < 0; t[fl] = t[fl][:,::-1]; s.put(P, Nn, np.concatenate(U), np.concatenate(C), t)
    def card(s, k, base, up, right, w, h, nfn, cfn, bend=0.):
        """根元から up の向きに伸びる板。bend で先を曲げる。"""
        up, right = up/np.linalg.norm(up), right/np.linalg.norm(right); u0, v0, u1, v1 = cell(k); nz = np.cross(right, up); rows = 3 if bend else 2; P, U, W = [], [], []
        for j in range(rows):
            t = j/(rows-1)
            for x in (-.5,.5): P.append(base+right*x*w+up*t*h+nz*bend*t*t*h); U.append((u0+(u1-u0)*(x+.5), v0+(v1-v0)*t)); W.append(t)
        P = np.array(P); s.put(P, nfn(P), U, cfn(P, np.array(W)), [q for j in range(rows-1) for q in ((2*j,2*j+2,2*j+1),(2*j+1,2*j+2,2*j+3))])
    def arrays(s): return np.concatenate(s.p), np.concatenate(s.n), np.concatenate(s.u), np.concatenate(s.c), np.concatenate(s.t)
nz = lambda v: v/np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def tree(seed, h=5.0, R=2.05, kinds=('leafA','leafA','leafB')):
    """幹から枝を出し、枝先ごとに葉のかたまりを付ける。"""
    g = np.random.default_rng(seed); f = Foliage(); lean = g.normal(0,.10,2); T = lambda y: np.array([lean[0]*(y/h)**2*h*.5+.06*math.sin(y*2+seed), y, lean[1]*(y/h)**2*h*.5+.06*math.cos(y*1.7+seed)]); f.tube([T(y) for y in (0,.16,.6,1.4,h*.5,h*.74)], [.27,.19,.155,.135,.11,.05], 9); C = T(h*.66); sc = np.array([R, h*.31, R]); L = []
    for a in range(5): b = a*1.26+g.uniform(0,.6); f.tube([np.array([math.cos(b)*.10,.17,math.sin(b)*.10]), np.array([math.cos(b)*.24,.05,math.sin(b)*.24]), np.array([math.cos(b)*.40,-.04,math.sin(b)*.40])], [.085,.055,.025], 5)
    for k in range(9):
        if k < 6: a = k*1.047+g.uniform(-.35,.35); e = np.array([math.cos(a)*R*g.uniform(.52,.72), h*g.uniform(-.13,.05), math.sin(a)*R*g.uniform(.52,.72)]); r = R*g.uniform(.44,.58)
        else: a = k*2.1+g.uniform(-.4,.4); e = np.array([math.cos(a)*R*.27, h*(.10+.055*(k-6)), math.sin(a)*R*.27]); r = R*g.uniform(.46,.56)
        e = C+e; L.append((e, r)); st = T(h*(.34+.045*(k % 6))); f.tube([st, (st+e)/2+np.array([0,-.04,0]), e], [.058,.042,.018], 5, amb=(.5,.62))
    def nf(c): return lambda P: nz(.55*nz(P-c)+.75*nz((P-C)/sc)+np.array([0,.30,0]))
    def cf(c, r, q): 
        def F_(P, W): d = np.linalg.norm((P-C)/sc, axis=1); l = np.linalg.norm(P-c, axis=1)/r; y = (P[:,1]-C[1])/sc[1]; e = np.clip(.20+.40*np.clip(l, 0, 1.15)**1.4+.26*np.clip(d, 0, 1.1)**2+.18*y+.10*(P[:,1]-c[1])/r, .20, 1.10)*q; return np.c_[e*1.02, e, e*.95, .30+.7*W]
        return F_
    for c, r in L:
        q = g.uniform(.90,1.10)
        for k in range(21):
            y = 1-1.72*(k+.5)/21; ph = k*2.39996+g.uniform(-.4,.4); z = math.sqrt(max(1-y*y, 0)); d = np.array([z*math.cos(ph), y*.82, z*math.sin(ph)]); base = c+d*r*g.uniform(.25,.50); up = nz(d+g.normal(0,.55,3)+np.array([0,-.10,0])); s = g.uniform(.80,1.12)*r*.92; f.card(kinds[g.integers(len(kinds))], base, up, nz(np.cross(up, g.normal(0,1,3))), s, s, nf(c), cf(c, r, q), bend=-.22)
    return f.arrays()
def pine(seed, h=6.):
    g = np.random.default_rng(seed); f = Foliage(); f.tube([(0,0,0),(0,.3,0),(.02,h*.45,.01),(0,h*.97,0)], [.24,.17,.11,.02], 8); L = 15
    for k in range(L):
        t = k/(L-1); y = .85+(h-1.15)*t**.94; r = (1.62*(1-t)**.85+.22)*g.uniform(.93,1.07); n = max(5, int(12-6*t))
        for j in range(n):
            a = j*2*math.pi/n+k*.7+g.uniform(-.15,.15); dr = -.42+.55*t+g.uniform(-.14,.14); d = nz(np.array([math.cos(a), dr, math.sin(a)])); si = np.array([-math.sin(a), g.uniform(-.25,.25), math.cos(a)]); w = r*.70; u0, v0, u1, v1 = cell('pine'); b = np.array([0,y,0]); P = np.array([b-si*w/2, b+si*w/2, b+d*r*.55-si*w/2, b+d*r*.55+si*w/2, b+d*r-si*w/2+np.array([0,-.10*r,0]), b+d*r+si*w/2+np.array([0,-.10*r,0])]); U = [(u0,v0),(u0,v1),((u0+u1)*.5+.05*(u1-u0),v0),((u0+u1)*.5+.05*(u1-u0),v1),(u1,v0),(u1,v1)]; N_ = nz(np.stack([P[:,0], np.full(6,.9), P[:,2]], 1)); q = np.repeat([.22,.66,1.06],2)*(.74+.30*t); f.put(P, N_, U, np.c_[q,q,q,np.repeat([0,.4,1.],2)*.7], [(0,2,1),(1,2,3),(2,4,3),(3,4,5)])
    return f.arrays()
def bush(seed, r=.62):
    g = np.random.default_rng(seed+40); f = Foliage(); C = np.array([0,.30,0]); sc = np.array([r,.52,r]); n = 46
    nf = lambda P: nz(nz((P-C)/sc)+np.array([0,.5,0]))
    def cf(P, W): d = np.linalg.norm((P-C)/sc, axis=1); e = np.clip(.26+.46*np.clip(d, 0, 1.1)+.38*np.clip(P[:,1]/.8, 0, 1), .2, 1.06); return np.c_[e,e,e*.96,W*.5]
    for k in range(n): y = 1-1.25*(k+.5)/n; ph = k*2.4; q = math.sqrt(max(1-y*y, 0)); d = np.array([q*math.cos(ph), y, q*math.sin(ph)]); base = C+d*sc*g.uniform(.20,.42); up = nz(d+g.normal(0,.35,3)+np.array([0,.15,0])); s = g.uniform(.42,.58)*(r/.62); f.card('bush' if k % 4 else 'leafB', base, up, nz(np.cross(up, g.normal(0,1,3))), s, s, nf, cf)
    return f.arrays()
def tuft(g, x, z, k, s, tint):
    """草のひとかぶ。板を2枚交差させる。"""
    f = Foliage(); a = g.uniform(0, 3.14)
    for j in range(2):
        b = a+j*1.35+g.uniform(-.2,.2); ri = np.array([math.cos(b),0,math.sin(b)]); up = nz(np.array([g.normal(0,.16),1,g.normal(0,.16)])); f.card(k, np.array([x,-.01,z]), up, ri, s*g.uniform(.9,1.15), s*g.uniform(.72,1.), lambda P: np.tile([0,1.,0], (len(P),1)), lambda P, W: np.c_[tint[None]*(.62+.46*W)[:,None], W])
    return f.arrays()
if __name__ == '__main__':
    import sys; texture(sys.argv[1]); print({n: len(x[4]) for n, x in (('tree', tree(1)), ('pine', pine(1)), ('bush', bush(1)))})
