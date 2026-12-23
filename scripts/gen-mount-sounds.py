"""Synthesises the mounts' sounds from scratch (no recordings): hooves on turf and stone, paws, a
horse blowing through its nose, a cat's hiss, a big body falling. Run with any Python that has numpy;
writes 44.1 kHz mono 16-bit WAV, peak -1 dBFS, into the folder given (Assets/_Project/Audio/Clips)."""
import numpy as np, wave, sys, os
out=sys.argv[-1]; SR=44100
def save(name,x,peak=-1.):
    x=x/np.max(np.abs(x))*10**(peak/20); n=int(.006*SR); x[-n:]*=np.linspace(1,0,n)
    p=os.path.join(out,name); os.makedirs(os.path.dirname(p),exist_ok=True)
    w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes()); w.close(); print(name,round(len(x)/SR,2))
def bp(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(X/np.sqrt(1+(f/hi)**4)*(f**2/(f**2+lo**2)),len(x))
def unit(x): return x/np.abs(x).max()
def t(s): return np.arange(int(s*SR))/SR
def attack(T,s): return (T/s).clip(0,1)
def thump(T,f,drop,decay): return np.sin(2*np.pi*f*(T+drop*(1-np.exp(-T*60))/60))*np.exp(-T*decay)*attack(T,.002)
for k in range(4):  # a hoof on turf: weight, a dull knock of horn, torn grass
    r=np.random.default_rng(100+k); T=t(.2); n=r.standard_normal(len(T)); f=[74,82,68,90][k]
    knock=np.sin(2*np.pi*f*4.3*T)*np.exp(-T*75)+.5*np.sin(2*np.pi*f*7.1*T)*np.exp(-T*110)
    turf=bp(n,350,2600)*np.exp(-T*45)*attack(T,.006)
    save(f'HoofDirt/hoof_dirt_{k+1}.wav', unit(thump(T,f,1.2,26))+.45*unit(knock)+.28*unit(turf))
for k in range(4):  # a hoof on stone: the hollow clop of horn, a click of the edge
    r=np.random.default_rng(120+k); T=t(.17); n=r.standard_normal(len(T)); f=[640,720,585,790][k]
    clop=sum(a*np.sin(2*np.pi*f*h*T+r.uniform(0,6))*np.exp(-T*d) for h,a,d in ((1,1,48),(1.52,.6,65),(2.4,.35,95),(3.7,.18,130)))
    save(f'HoofStone/hoof_stone_{k+1}.wav', unit(clop*attack(T,.0008))+.35*thump(T,150,.8,60)+.4*unit(bp(n,1800,7000)*np.exp(-T*420)))
for k in range(4):  # a paw: soft, no knock
    r=np.random.default_rng(140+k); T=t(.17); n=r.standard_normal(len(T)); f=[88,97,80,106][k]
    save(f'PawStep/paw_step_{k+1}.wav', unit(thump(T,f,.7,38)*attack(T,.008))+.4*unit(bp(n,180,1100)*np.exp(-T*38)*attack(T,.012)))
for k in range(3):  # a snort: breath through fluttering nostrils, the flutter slowing down
    r=np.random.default_rng(160+k); D=[.75,.62,.85][k]; T=t(D); n=r.standard_normal(len(T))
    rate=[34,38,31][k]*(1-.35*T/D); phase=2*np.pi*np.cumsum(rate)/SR+.35*np.cumsum(bp(r.standard_normal(len(T)),2,12))/SR*40
    flutter=(.5+.5*np.sin(phase))**2.2
    env=attack(T,.03)*np.exp(-T*3.2)*(1-(T/D)**4)
    breath=bp(n,260,1500)+.5*bp(n,1500,4200)
    save(f'Snort/snort_{k+1}.wav', unit(breath)*env*(.18+.82*flutter)+.25*np.sin(phase)*env*unit(bp(r.standard_normal(len(T)),70,260)))
for k in range(3):  # a hiss: a sharp start, then air between the teeth
    r=np.random.default_rng(180+k); D=[.7,.55,.85][k]; T=t(D); n=r.standard_normal(len(T))
    air=bp(n,1900,7200)+.45*bp(n,3400,4600)+.22*bp(n,350,1100)
    env=attack(T,.018)*(.55+.45*np.exp(-T*14))*(1-(T/D)**2.5)*(1+.12*unit(bp(r.standard_normal(len(T)),3,18)))
    save(f'Hiss/hiss_{k+1}.wav', unit(air)*env)
for k in range(2):  # a horse's weight: a deep blow, a second one as it settles, the grass under it
    r=np.random.default_rng(200+k); T=t(.8); n=r.standard_normal(len(T)); x=unit(thump(T,[46,52][k],1.6,11))
    i=int([.16,.2][k]*SR); x[i:]+=.5*thump(T[:len(T)-i],62,1.2,15)
    save(f'MountFall/mount_fall_{k+1}.wav', x+.3*unit(bp(n,220,1600)*np.exp(-T*9)*attack(T,.01)))
