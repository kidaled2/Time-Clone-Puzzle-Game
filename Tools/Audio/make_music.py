"""Original loopable music for Temporal Echo, synthesised from scratch (no samples).
Everything is rendered on a circular buffer, so the tail of the last bar rings into the first one."""
import numpy as np, wave, sys, os
SR=44100
hz=lambda m:440*2**((m-69)/12)
class Song:
    def __init__(s,bpm,bars,seed):
        s.spb=int(round(SR*60/bpm)); s.bar=s.spb*4; s.bars=bars; s.n=s.bar*bars; s.r=np.random.default_rng(seed); s.b={}; s.c={}
    def bus(s,k): return s.b.setdefault(k,np.zeros((s.n,2),'f4'))
    def put(s,k,beat,x,g=1.,pan=0.):
        i=int(beat*s.spb)%s.n
        if x.ndim==1: x=np.stack([x,x],1)
        x=x*np.array([np.cos((pan+1)*np.pi/4),np.sin((pan+1)*np.pi/4)])*1.414*g
        idx=(i+np.arange(len(x)))%s.n; s.bus(k)[idx]+=x.astype('f4')
    def cache(s,key,f):
        if key not in s.c: s.c[key]=f()
        return s.c[key]
    # --- voices ---
    def pad(s,m,beats,cut=1100):
        def f():
            d=beats*s.spb/SR; n=int((d+1.6)*SR); t=np.arange(n)/SR; o=np.zeros((n,2)); f0=hz(m)
            sweep=cut*(.75+.45*np.sin(np.pi*np.minimum(t/d,1)))
            for ch in(0,1):
                for det in(-7,-2.5,3,8):
                    ff=f0*2**((det+s.r.uniform(-1.5,1.5))/1200); ph=s.r.uniform(0,6.28)
                    for h in range(1,40):
                        if ff*h>cut*4: break
                        o[:,ch]+=np.sin(6.2832*ff*h*t+ph*h)/h/np.sqrt(1+(ff*h/sweep)**4)
            e=np.minimum(t/.7,1)**1.5*np.where(t<d,1,np.exp(-(t-d)/.4))*np.minimum((n/SR-t)/.1,1)
            return o*e[:,None]*.06
        return s.cache(('pad',m,beats,cut),f)
    def pluck(s,m,br=1.,L=.7):
        def f():
            t=np.arange(int(L*SR))/SR; o=0*t
            for det in(-4,4):
                ff=hz(m)*2**(det/1200)
                for h in range(1,26):
                    if ff*h>9000: break
                    o+=np.sin(6.2832*ff*h*t)/h*np.exp(-t*(5+2.6*h/br))
            return o*np.minimum(t/.003,1)*np.minimum((L-t)/.05,1)*.3
        return s.cache(('pl',m,br,L),f)
    def bell(s,m,L=2.6):
        def f():
            t=np.arange(int(L*SR))/SR; w=6.2832*hz(m)*t
            o=np.sin(w+1.1*np.exp(-t*5)*np.sin(w*2.002))*np.exp(-t*2.1)+.22*np.sin(w*3.997)*np.exp(-t*6)+.3*np.sin(w*.5)*np.exp(-t*2.5)
            return o*np.minimum(t/.004,1)*np.minimum((L-t)/.2,1)*.3
        return s.cache(('be',m,L),f)
    def ep(s,m,L=3.2):
        def f():
            t=np.arange(int(L*SR))/SR; w=6.2832*hz(m)*t
            o=np.sin(w+.9*np.exp(-t*3)*np.sin(w))*np.exp(-t*1.3)+.5*np.sin(w*1.0015)*np.exp(-t*1.1)+.05*np.sin(w*7)*np.exp(-t*14)
            o=o*(1+.12*np.sin(6.2832*4.2*t)); return o*np.minimum(t/.006,1)*np.minimum((L-t)/.3,1)*.28
        return s.cache(('ep',m,L),f)
    def bass(s,m,beats,bright=1.):
        def f():
            d=beats*s.spb/SR; n=int((d+.12)*SR); t=np.arange(n)/SR; ff=hz(m); o=1.1*np.sin(6.2832*ff*t)
            for h in range(2,14): o+=np.sin(6.2832*ff*h*t)/h*(.25+.75*np.exp(-t*7))*np.exp(-h*.22/bright)
            return o*np.minimum(t/.008,1)*np.where(t<d,1,np.exp(-(t-d)/.03))*.34
        return s.cache(('ba',m,beats,bright),f)
    def lead(s,m,beats):
        def f():
            d=beats*s.spb/SR; n=int((d+.5)*SR); t=np.arange(n)/SR; vib=.0025*np.minimum(t/.6,1)*np.sin(6.2832*5*t); w=6.2832*hz(m)*(t+np.cumsum(vib)/SR); o=0*t
            for h in range(1,9): o+=np.sin(w*h)/h**1.7
            return o*np.minimum(t/.05,1)*np.where(t<d,1,np.exp(-(t-d)/.12))*np.minimum((n/SR-t)/.05,1)*.2
        return s.cache(('le',m,beats),f)
    def noise(s,L,lo,hi,dec):
        def f():
            n=int(L*SR); F=np.fft.rfft(s.r.standard_normal(n)); q=np.fft.rfftfreq(n,1/SR); F*=1/(1+(lo/np.maximum(q,1))**6)/(1+(q/hi)**6); x=np.fft.irfft(F,n); t=np.arange(n)/SR
            x/=abs(x).max(); return x*np.exp(-t/dec)*np.minimum(t/.0015,1)*np.minimum((L-t)/.02,1)
        return s.cache(('no',L,lo,hi,dec),f)
    def kick(s,soft=1.):
        def f():
            t=np.arange(int(.42*SR))/SR; p=6.2832*(46*t+70*.035*(1-np.exp(-t/.035))); return np.sin(p)*np.exp(-t/.13)*np.minimum(t/.003,1)*np.minimum((.42-t)/.05,1)*.8
        return s.cache(('ki',),f)
    # --- effects ---
    def delay(s,x,beats,fb=.45,rep=5,lp=3500):
        o=np.zeros_like(x); y=x
        F=lambda a:np.fft.irfft(np.fft.rfft(a,axis=0)/(1+(np.fft.rfftfreq(s.n,1/SR)/lp)**2)[:,None],s.n,axis=0)
        for _ in range(rep): y=F(np.roll(y,int(beats*s.spb),0))[:,::-1]*fb; o+=y
        return o
    def verb(s,x,T=2.8):
        n=int(T*1.3*SR); t=np.arange(n)/SR; ir=np.zeros((n,2)); q=np.fft.rfftfreq(n,1/SR)
        for lo,hi,k in((120,500,1.),(500,2000,.8),(2000,6000,.42)):
            for c in(0,1): ir[:,c]+=np.fft.irfft(np.fft.rfft(s.r.standard_normal(n))*((q>=lo)&(q<hi)),n)*np.exp(-6.9*t/(T*k))
        ir*=np.minimum(t/.02,1)[:,None]; ir/=np.sqrt((ir**2).sum(0))
        I=np.zeros((s.n,2)); I[:n]=ir[:s.n]; return np.fft.irfft(np.fft.rfft(x,axis=0)*np.fft.rfft(I,axis=0),s.n,axis=0)
    def duck(s,beats,amt=.45):
        g=np.ones(s.n); L=int(.42*s.spb*2); c=1-amt*np.exp(-np.arange(L)/(L*.3))*np.minimum(np.arange(L)/300,1)
        for b in beats:
            i=int(b*s.spb); j=(i+np.arange(L))%s.n; g[j]=np.minimum(g[j],c)
        return g[:,None]
    def master(s,x,path,rms=-17.):
        F=np.fft.rfft(x,axis=0); q=np.fft.rfftfreq(s.n,1/SR); F*=(1/(1+(28/np.maximum(q,1))**4)/(1+(q/14000)**4))[:,None]; x=np.fft.irfft(F,s.n,axis=0)
        for _ in range(4): x=x*10**(rms/20)/np.sqrt((x**2).mean()); x=np.tanh(x*1.05)/1.05
        x=x/max(1,abs(x).max()/.89); w=wave.open(path,'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767+s.r.uniform(-.5,.5,x.shape)).astype('<i2').tobytes()); w.close(); print(os.path.basename(path),round(s.n/SR,1),'s')

def pulse(path,menu):
    """Set A: 117 BPM pulse. The bell asks a phrase, its 'clone' answers one bar later in the other ear."""
    s=Song(117,40 if menu else 56,7 if menu else 11)
    ch=[(36,[60,64,67,71]),(40,[59,64,67,74]),(43,[59,62,67,74]),(38,[57,62,66,69])] if menu else [(40,[59,64,67,74]),(36,[60,64,67,71]),(45,[60,64,69,71]),(35,[59,62,66,69])]
    alt=[(45,[60,64,67,71]),(36,[60,64,67,74]),(43,[59,62,67,71]),(47,[59,62,66,69])]
    mot=[[(0,79),(1.5,76),(3,74)],[(0,71),(2,74),(3.5,76)],[(0,83),(1.5,79),(3,76)],[(.5,78),(2,74),(3,71)]]
    kicks=[]
    for b in range(s.bars):
        sec=b//8; last=s.bars//8-1; c=(alt if (sec%3==2) else ch)[(b//2)%4]; B=b*4; quiet=sec in(0,last); mid=(not menu and sec==3)
        if b%2==0:
            for i,m in enumerate(c[1]): s.put('pad',B,s.pad(m,8,900 if quiet else 1300),.8,(i-1.5)*.25)
        dens=16 if not quiet else 8; tones=[x+12 for x in c[1]]; pat=[0,2,1,3,2,1,3,2] if b%2 else [0,1,2,3,1,2,3,1]
        for k in range(dens):
            m=tones[pat[k%8]%4]+(12 if k%8==6 and not quiet else 0); v=(.75 if k%4==0 else .48)*s.r.uniform(.85,1.1)
            s.put('arp',B+k*4/dens,s.pluck(m,.55+.35*np.sin(np.pi*(b%8)/8)+(.3 if sec%3==1 else 0)),v*(.6 if quiet else .75),.35*np.sin(k*1.7))
        if not quiet or b%8>=4:
            if menu or quiet or mid: s.put('bass',B,s.bass(c[0],3.4,.7),.8)
            else:
                for q in(0,.75,1.5,2.5,3.25): s.put('bass',B+q,s.bass(c[0]+(12 if q==2.5 else 0),.55,1.),.85 if q==0 else .62)
        if sec%3!=0 or (not menu and sec==3):
            p=mot[(b//2)%4]
            for o,m in p: s.put('bell',B+o,s.bell(m-(0 if b%2==0 else 0)),.55 if b%2==0 else .3,-.45 if b%2==0 else .5)
        if not quiet and not mid:
            ks=(0,2) if menu else (0,1,2,3)
            for q in ks: s.put('kick',B+q,s.kick(),.75 if q==0 else .62); kicks.append(B+q)
            for q in(1,3): s.put('snr',B+q,s.noise(.35,900,5200,.07),.16 if menu else .24)
            for k in range(8): s.put('hat',B+k*.5,s.noise(.12,6500,15000,.018 if k%2==0 else .035),(.05 if k%2==0 else .085)*s.r.uniform(.8,1.15),.25)
    D=s.duck(kicks); z=lambda k:s.bus(k)
    arp=z('arp')*D; bell=z('bell'); dry=1.15*z('pad')*D+.62*arp+.85*bell+z('bass')*s.duck(kicks,.3)+z('kick')+z('snr')+z('hat')
    ad=s.delay(arp,.75,.42); bd=s.delay(bell,1.5,.5)
    s.master(dry+.35*ad+.55*bd+.42*s.verb(.7*z('pad')*D+.5*arp+1.1*bell+.4*bd+.5*z('snr'),3.),path,-17)

def drift(path,menu):
    """Set B: slow and thoughtful. Electric piano, wide pads and a heartbeat instead of a drum kit."""
    s=Song(78,24 if menu else 32,3 if menu else 5)
    ch=[(40,[59,62,66,67]),(36,[59,62,64,67]),(43,[57,59,62,67]),(45,[59,60,64,67])] if menu else [(36,[59,62,64,67]),(45,[59,60,64,67]),(40,[59,62,66,67]),(38,[57,62,64,69])]
    mel=[[(0,74),(1.5,78),(2.5,79)],[(1,83),(3,79)],[(0,81),(1.5,79),(3,74)],[(.5,76),(2,71)]]
    kicks=[]
    for b in range(s.bars):
        sec=b//8; c=ch[b%4]; B=b*4
        for i,m in enumerate(c[1]): s.put('pad',B,s.pad(m,4,750+250*(sec%2)),.85,(i-1.5)*.3); s.put('ep',B+.03*i+s.r.uniform(0,.01),s.ep(m),.42*s.r.uniform(.85,1.1),(i-1.5)*.2)
        s.put('ep',B+2.5,s.ep(c[1][(b*3)%4]+12),.22,.3); s.put('bass',B,s.bass(c[0],3.5,.5),.85)
        if sec!=0:
            for o,m in mel[b%4]: s.put('bell',B+o,s.bell(m,3.2),.4,-.4); s.put('bell',B+o+4,s.bell(m,3.2),.16,.55)
        if not menu or sec==1:
            for k in range(8): s.put('arp',B+k*.5,s.pluck(c[1][[0,2,1,3,2,0,3,1][k]]+12,.5,.9),.36*s.r.uniform(.8,1.1),.5*np.sin(k*2.1+b))
        if sec!=0:
            s.put('kick',B,s.kick(),.5); s.put('kick',B+.5,s.kick(),.28); kicks+=[B]
            for k in range(8): s.put('hat',B+k*.5,s.noise(.12,5500,13000,.03),(.022 if k%2==0 else .045)*s.r.uniform(.8,1.2),-.3)
            if not menu: s.put('snr',B+2,s.noise(.35,700,3500,.05),.13)
    D=s.duck(kicks,.25); z=lambda k:s.bus(k); bd=s.delay(z('bell'),1.5,.5); ad=s.delay(z('arp'),.75,.5)
    dry=1.1*z('pad')*D+.8*z('ep')+.6*z('arp')+.75*z('bell')+.9*z('bass')*D+z('kick')+z('hat')+z('snr')
    s.master(dry+.5*bd+.45*ad+.6*s.verb(.7*z('pad')+.6*z('ep')+.6*z('arp')+1.1*z('bell')+.4*bd+.4*z('snr'),4.),path,-17.5)

if __name__ == '__main__':
    # python Tools/Audio/make_music.py <output folder>; encode the WAV files to OGG (256 kbit/s) for Assets/Music.
    # MP3 would add silence at both ends and break the loop.
    drift(os.path.join(sys.argv[1], 'MainMenu_Music.wav'), True)
    pulse(os.path.join(sys.argv[1], 'Gameplay_Music.wav'), False)
