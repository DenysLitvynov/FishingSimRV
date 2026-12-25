import numpy as np,wave,sys
from scipy.signal import butter,sosfilt,sosfiltfilt,lfilter
from concurrent.futures import ProcessPoolExecutor
O=sys.argv[1];SR=44100
def T(d):return np.arange(int(SR*d))/SR
def bp(x,a,b,o=2):return sosfilt(butter(o,[a,b],'band',fs=SR,output='sos'),x)
def lp(x,f,o=2):return sosfilt(butter(o,f,'low',fs=SR,output='sos'),x)
def hp(x,f,o=2):return sosfilt(butter(o,f,'high',fs=SR,output='sos'),x)
def mix(d,*it):
    y=np.zeros(int(SR*d))
    for t0,x,g in it:
        i=int(t0*SR);n=min(len(x),len(y)-i)
        if n>0:y[i:i+n]+=g*x[:n]
    return y
def fade(x,a=.002,b=.02):
    x=x.copy();n=int(a*SR);m=int(b*SR);x[:n]*=np.linspace(0,1,n);x[-m:]*=np.linspace(1,0,m)**2;return x
def bubble(r,f,d=.12,up=.5):
    t=T(d);return np.sin(2*np.pi*(f*t+f*up*t*t/d/2))*np.exp(-t*(5/d))*np.minimum(1,t/.002)
def splash(r,d=.7,b=1.0,bub=8):
    t=T(d);n=r.standard_normal(len(t));e=np.minimum(1,t/.006)*np.exp(-t*7/d)
    y=.55*bp(n,500*b,3200*b)*e+.35*bp(r.standard_normal(len(t)),2500,8000)*np.minimum(1,t/.02)*np.exp(-t*11/d)+.5*lp(n,260)*np.exp(-t*22)
    for _ in range(bub):
        s=r.uniform(.03,d*.6);x=bubble(r,r.uniform(350,1500)*b,r.uniform(.04,.11),r.uniform(.2,.9));i=int(s*SR);k=min(len(x),len(y)-i);y[i:i+k]+=x[:k]*r.uniform(.06,.2)
    return y
def note(f,d=.9,kind='marimba'):
    t=T(d)
    if kind=='marimba':return (np.sin(2*np.pi*f*t)*np.exp(-t*5)+.35*np.sin(2*np.pi*f*3.93*t)*np.exp(-t*16)+.12*np.sin(2*np.pi*f*9.2*t)*np.exp(-t*40))*np.minimum(1,t/.002)
    return sum(a*np.sin(2*np.pi*f*k*t)*np.exp(-t*c) for k,a,c in((1,1,3),(2,.5,4),(2.76,.35,6),(5.4,.2,9)))*np.minimum(1,t/.001)
def pluck(r,f,d,br=.5):
    N=int(SR/f-.5);b=r.uniform(-1,1,N);b=lp(np.tile(b,3),2500+4500*br)[N:2*N];x=np.zeros(int(SR*d));x[:N]=b
    a=np.zeros(N+2);a[0]=1;g=.996**(1 if f<300 else .9);a[N]=-g*.5;a[N+1]=-g*.5
    return lfilter([1],a,x)*np.exp(-T(d)*.6)
hz=lambda m:440*2**((m-69)/12)
def clicks(r,d,rate,f0,f1,dec=.004):
    y=np.zeros(int(SR*d));t=0
    while t<d-.02:
        n=int(.014*SR);k=np.arange(n)/SR;c=(np.sin(2*np.pi*f0*k)+.6*np.sin(2*np.pi*f1*k)+.5*r.standard_normal(n))*np.exp(-k/dec);i=int(t*SR);y[i:i+n]+=c[:len(y)-i]*r.uniform(.75,1);t+=1/rate(t)*r.uniform(.94,1.06)
    return y
def loop(x,cf):
    n=int(cf*SR);h=x[:n];w=np.sqrt(np.linspace(0,1,n));y=x[n:].copy();y[-n:]=y[-n:]*w[::-1]+h*w;return y
def rev(x,r,d=1.2,w=.2):
    n=int(d*SR);ir=lp(r.standard_normal(n),4500)*np.exp(-T(d)[:n]*5/d);ir/=np.sqrt((ir**2).sum());L=len(x)+n;y=np.fft.irfft(np.fft.rfft(x,L)*np.fft.rfft(ir,L),L)[:len(x)];return x+w*y
def make(name):
    r=np.random.default_rng(abs(sum(ord(c)*(i+1) for i,c in enumerate(name))));pk=.7
    if name=='cana_lanzar':
        t=T(.95);n=r.standard_normal(len(t));y=sum(bp(n,f,f*1.6)*np.exp(-((t-c)/.07)**2) for f,c in((500,.13),(900,.18),(1600,.22),(2400,.25)));y+=.28*mix(.95,(.22,clicks(r,.7,lambda q:95-85*q,3200,5100,.0016)*np.exp(-T(.7)*3),1))
    elif name=='boya_chapoteo':y=mix(.8,(0,splash(r,.6,1.1,6),.6),(.015,bubble(r,420,.13,1.1),.8),(.11,bubble(r,720,.08,.8),.35))
    elif name=='picada':
        y=mix(1.1,(0,bubble(r,210,.2,1.0),1),(.02,splash(r,.5,.9,5),.6),(.3,bubble(r,240,.2,1.1),.9),(.31,splash(r,.5,1,5),.5))
        for i in range(9):y+=mix(1.1,(.02+.085*i+r.uniform(0,.02),note(r.choice([2350,2640,2790]),.35,'bell'),.13*(1-i*.07)))
    elif name=='carrete_recoger':t=T(1.1);y=clicks(r,1.1,lambda q:22+26*min(1,q*2.2),2300,3900)+.18*bp(r.standard_normal(len(t)),300,900)*np.minimum(1,t*4)
    elif name=='carrete_freno':t=T(1.0);y=hp(clicks(r,1.0,lambda q:78-22*q,2700,4600,.0022),700)*np.minimum(1,t*30)*np.exp(-t*1.2)
    elif name=='pez_salto':y=mix(1.4,(0,splash(r,.35,1.2,3),.5),(.38,splash(r,1.0,.75,14),1))
    elif name in('captura','captura_rara'):
        ns=[72,76,79,84] if name=='captura' else [67,72,76,79,84,88,91];st=.095;d=1.7 if name=='captura' else 2.4;y=mix(d,(0,splash(r,.8,.9,10),.45))
        for i,m in enumerate(ns):y+=mix(d,(.16+st*i,note(hz(m),1.2),.5),(.16+st*i,note(hz(m+12),.8,'bell'),.09))
        if name!='captura':
            for m in(72,76,79,84):y+=mix(d,(.16+st*7,note(hz(m),1.4),.35))
        y=rev(y,r)
    elif name=='pez_escapa':y=rev(mix(1.3,(0,splash(r,.7,1,8),.6),(.14,note(hz(67),.8),.45),(.30,note(hz(63),.8),.45),(.46,note(hz(58),.9),.5)),r)
    elif name=='sedal_roto':t=T(.6);y=mix(.6,(0,hp(r.standard_normal(int(.012*SR)),1500)*np.linspace(1,0,int(.012*SR)),1),(.004,np.sin(2*np.pi*(900*T(.45)-700*T(.45)**2))*np.exp(-T(.45)*11),.6))
    elif name=='marca_aparece':y=mix(.6,*[(.07*i,bubble(r,420*1.26**i,.13,.6),.6) for i in range(4)])
    elif name=='marca_desaparece':y=mix(.6,*[(.08*i,bubble(r,700*.78**i,.13,-.3),.6) for i in range(4)])
    elif name=='nivel_inicio':y=rev(mix(1.5,(0,note(hz(67),1),.5),(.14,note(hz(72),1),.5),(.28,note(hz(76),1.2),.6)),r)
    elif name=='nivel_superado':
        y=np.zeros(int(2.8*SR))
        for i,(m,s) in enumerate(((72,0),(72,.13),(72,.26),(76,.42),(74,.62),(76,.8),(79,.98),(84,1.2))):y+=mix(2.8,(s,note(hz(m),1.3),.5),(s,note(hz(m-12),1.0),.25))
        y+=mix(2.8,*[(1.2,note(hz(m),1.5,'bell'),.09) for m in(72,76,79,84)]);y=rev(y,r)
    elif name=='nivel_fallado':y=rev(mix(2.0,*[(.24*i,note(hz(m),1.1),.55) for i,m in enumerate((67,65,63,58))]),r)
    elif name=='cuenta_atras':t=T(.16);y=(np.sin(2*np.pi*980*t)+.5*np.sin(2*np.pi*2350*t))*np.exp(-t*42)
    elif name=='aviso_tiempo':y=rev(mix(2.0,*[(.22*i,note(780,1.4,'bell'),.5) for i in range(3)]),r)
    elif name=='perilla_clic':t=T(.05);y=(np.sin(2*np.pi*1500*t)+.6*r.standard_normal(len(t)))*np.exp(-t*190);pk=.5
    elif name=='radio_sintoniza':
        t=T(.55);n=r.standard_normal(len(t));y=(.5*bp(n,700,3500)*(1+.6*np.sin(2*np.pi*9*t))+.22*np.sin(2*np.pi*np.cumsum(700+900*np.sin(2*np.pi*2.1*t))/SR))*np.sin(np.pi*np.minimum(1,t/.55))**.5;pk=.4
    elif name=='estufa_loop':
        d=11;t=T(d);n=r.standard_normal(len(t));y=.05*lp(n,140)*(1+.4*np.sin(2*np.pi*.4*t))*6+.03*bp(r.standard_normal(len(t)),300,1200)
        for _ in range(95):
            s=r.uniform(0,d-.05);k=T(r.uniform(.004,.03));y+=mix(d,(s,bp(r.standard_normal(len(k)+400),900,6500)[400:]*np.exp(-k*r.uniform(180,420)),r.uniform(.08,.7)**1.6))
        y=loop(y,1);pk=.6
    elif name=='agua_casco_loop':
        d=13;t=T(d);y=.10*lp(r.standard_normal(len(t)),420)
        for s in np.arange(.2,d-1.6,1.25):
            s+=r.uniform(-.3,.3);k=T(1.5);e=np.sin(np.pi*np.minimum(1,k/1.5))**2;y+=mix(d,(max(0,s),bp(r.standard_normal(len(k)),220,1300)*e,r.uniform(.3,.6)))
            for _ in range(5):y+=mix(d,(max(0,s+r.uniform(.2,1.1)),bubble(r,r.uniform(260,800),r.uniform(.05,.14),r.uniform(.2,.9)),r.uniform(.05,.2)))
        y=loop(y,1);pk=.6
    elif name=='viento_loop':
        d=14;t=T(d);n=r.standard_normal(len(t));y=sum(bp(n,f,f*1.7)*(1+.8*np.sin(2*np.pi*q*t+p)) for f,q,p in((180,.13,0),(380,.21,1.5),(750,.17,3)));y=loop(y,2);pk=.45
    elif name=='reloj_loop':
        def tk(f):k=T(.06);return (np.sin(2*np.pi*f*k)+.7*np.sin(2*np.pi*f*2.3*k)+.4*r.standard_normal(len(k)))*np.exp(-k*130)
        y=mix(2.0,(.02,tk(1900),.7),(1.02,tk(1500),.7));pk=.4
    elif name.startswith('pajaro'):
        k=int(name[-1]);y=np.zeros(int(1.8*SR));s=.03
        for i in range([5,8,3][k-1]):
            d=[.13,.07,.34][k-1]*r.uniform(.85,1.15);t=T(d);f=[3300,4300,2500][k-1]*r.uniform(.92,1.1);sh=[-900,1400,350][k-1];ph=2*np.pi*np.cumsum(f+sh*t/d+[250,0,160][k-1]*np.sin(2*np.pi*[28,0,17][k-1]*t))/SR
            y+=mix(1.8,(s,(np.sin(ph)+.15*np.sin(2*ph))*np.sin(np.pi*t/d)**1.2,.6));s+=d+[.07,.05,.12][k-1]
        y=rev(y,r,1.4,.35);pk=.55
    elif name=='pato':
        y=np.zeros(int(1.6*SR))
        for i in range(4):
            d=.17;t=T(d);f=215-18*i;src=sum(np.sin(2*np.pi*f*k*t*(1-.25*t))/k**.5 for k in range(1,22));y+=mix(1.6,(.05+.27*i,(bp(src,850,1500)+.7*bp(src,2000,2900))*np.sin(np.pi*t/d)**.7,1-.17*i))
        y=rev(y,r,1.2,.2)
    elif name=='rana':
        y=np.zeros(int(1.2*SR))
        for i in range(2):t=T(.32);y+=mix(1.2,(.03+.5*i,bp(np.sin(2*np.pi*700*t)*(np.sin(2*np.pi*34*t)>.2),350,1700)*np.sin(np.pi*t/.32),1))
    elif name=='musica_lago':return musica(r)
    y=np.nan_to_num(y);lp_=name.endswith('_loop')
    if not lp_:y=fade(y)
    return y/np.abs(y).max()*pk
def musica(r):
    # Paseo tranquilo en sol: guitarra pulsada, bajo suave, marimba y colchón. 24 compases a 84 ppm.
    q=60/84;bars=24;L=int(bars*4*q*SR);tail=int(4*SR);buf=np.zeros((L+tail,2))
    def put(t,x,g,pan):
        i=int(t*SR);n=min(len(x),len(buf)-i);buf[i:i+n,0]+=x[:n]*g*np.cos((pan+1)*np.pi/4);buf[i:i+n,1]+=x[:n]*g*np.sin((pan+1)*np.pi/4)
    G,Em,C,D,Am,Bm=(43,[55,59,62,67]),(40,[52,59,64,67]),(48,[55,60,64,67]),(50,[57,62,66,69]),(45,[57,60,64,69]),(47,[54,59,62,66])
    prog=[G,Em,C,D,G,Em,Am,D, C,D,Bm,Em,C,D,G,G, G,Em,C,D,Am,D,G,G];pat=[0,1,2,3,2,1,2,3]
    A=[[(0,74),(1.5,71),(2,69),(3,67)],[(0,71),(2,67),(3,64)],[(0,67),(1,69),(2,71),(3,72)],[(0,69),(3,66)],[(0,74),(1.5,76),(2,74),(3,71)],[(0,71),(1.5,69),(2,67)],[(0,69),(1,72),(2,71),(3,69)],[(0,66),(2,69)]]
    Bb=[[(0,76),(2,79),(3,76)],[(0,78),(2,74)],[(0,74),(1.5,73.99),(2,71)],[(0,71),(2,67)],[(0,76),(1,74),(2,72),(3,71)],[(0,69),(2,66),(3,69)],[(0,67)],[(2,62),(3,66)]]
    mel=A+Bb+A
    for b,(ba,ch) in enumerate(prog):
        t0=b*4*q
        put(t0,pluck(r,hz(ba),3.0,.1),.62,0);put(t0+2*q,pluck(r,hz(ba+(7 if b%2 else 0)),2.0,.1),.42,0)
        for i,k in enumerate(pat):put(t0+i*q/2+(.012 if i%2 else 0)+r.uniform(0,.006),pluck(r,hz(ch[k]),1.9,.35),.30*(1 if i%4==0 else .78),-.35)
        t=T(4*q+1);e=np.minimum(1,t/1.0)*np.minimum(1,(t[-1]-t)/1.0)
        for m in ch[:3]:put(t0,lp(sum(np.sin(2*np.pi*hz(m)*(1+dd)*t+p) for dd,p in((0,0),(.003,1),(-.003,2))),1200)*e,.022,.15)
        if 4<=b:
            for s,m in mel[b]:put(t0+s*q+r.uniform(0,.008),note(hz(round(m)),1.3),.17,.35)
        for i in range(4):
            k=T(.05);put(t0+(i+.5)*q,hp(r.standard_normal(len(k)),6000)*np.exp(-k*90),.02,.2)
    buf[:tail]+=buf[L:L+tail];y=buf[:L]  # la cola vuelve al principio: bucle sin corte
    n=int(1.6*SR);wet=[]
    for c in(0,1):
        ir=lp(r.standard_normal(n),3800)*np.exp(-T(1.6)*3.2);ir/=np.sqrt((ir**2).sum());wet.append(np.fft.irfft(np.fft.rfft(y[:,c])*np.fft.rfft(ir,L),L))
    y=y+.16*np.stack(wet,1);return y/np.abs(y).max()*.75
NAMES='cana_lanzar boya_chapoteo picada carrete_recoger carrete_freno pez_salto captura captura_rara pez_escapa sedal_roto marca_aparece marca_desaparece nivel_inicio nivel_superado nivel_fallado cuenta_atras aviso_tiempo perilla_clic radio_sintoniza estufa_loop agua_casco_loop viento_loop reloj_loop pajaro_1 pajaro_2 pajaro_3 pato rana musica_lago'.split()
def run(n):
    y=make(n);a=(np.clip(y,-1,1)*32767).astype('<i2');w=wave.open(f'{O}/{n}.wav','wb');w.setnchannels(1 if y.ndim==1 else 2);w.setsampwidth(2);w.setframerate(SR);w.writeframes(a.tobytes());w.close()
    m=y if y.ndim==1 else y.mean(1);sp=np.abs(np.fft.rfft(m))**2;fr=np.fft.rfftfreq(len(m),1/SR);seam=abs(m[0]-m[-1])
    return f"{n:18s} {len(m)/SR:6.2f}s pico {np.abs(y).max():.2f} rms {20*np.log10(np.sqrt((y**2).mean())+1e-9):6.1f}dB centroide {(sp*fr).sum()/sp.sum():6.0f}Hz salto {seam:.3f} DC {m.mean():+.4f}"
if __name__=='__main__':
    with ProcessPoolExecutor(4) as p:
        for l in p.map(run,NAMES):print(l)
