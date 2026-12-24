"""Synthesises what a siege sounds like from scratch (no recordings): a ram's iron head on a gate, timber that
breaks or drops, and a loaded cart creaking on its axle. Run with any Python that has numpy; writes 44.1 kHz
mono 16-bit WAV, peak -1 dBFS, into the folder given (Assets/_Project/Audio/Clips)."""
import numpy as np, wave, sys, os
out=sys.argv[-1]; SR=44100
def save(name,x,peak=-1.):
    x=x/np.max(np.abs(x))*10**(peak/20); n=int(.04*SR); x[-n:]*=np.linspace(1,0,n)
    p=os.path.join(out,name); os.makedirs(os.path.dirname(p),exist_ok=True)
    w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes()); w.close(); print(name,round(len(x)/SR,2))
def bp(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(X/np.sqrt(1+(f/hi)**4)*(f**2/(f**2+lo**2)),len(x))
def at(x,y,t,a=1.):
    i=int(t*SR); n=min(len(y),len(x)-i)
    if n>0: x[i:i+n]+=a*y[:n]
def modes(r,T,base,ratios,decay,spread=.04):  # a plank or a gate ringing: wood dies quickly, the higher the sooner
    return sum(r.uniform(.5,1.)/np.sqrt(h)*np.exp(-T*decay*(.6+.4*h))*np.sin(2*np.pi*base*h*(1+r.uniform(-spread,spread))*T+r.uniform(0,6)) for h in ratios)
WOOD=(1.,1.62,2.31,2.94,3.9,5.1,6.6)
for k in range(4):  # the ram: a boom of the whole gate, the knock of the head, bars and hinges rattling after it
    r=np.random.default_rng(700+k); T=np.arange(int(1.25*SR))/SR; f=62*r.uniform(.94,1.07)
    boom=np.exp(-T*7.5)*np.sin(2*np.pi*(f*T+7*(1-np.exp(-T*28))/6.28))
    gate=modes(r,T,118*r.uniform(.94,1.06),WOOD,15)
    knock=bp(r.standard_normal(len(T)),500,3200)*np.exp(-T*75)
    x=1.25*boom+.62*gate/np.abs(gate).max()+.55*knock/np.abs(knock).max()
    for _ in range(r.integers(4,7)):
        t=T[:int(.12*SR)]; c=bp(r.standard_normal(len(t)),1400,5200)*np.exp(-t*85)+.5*np.sin(2*np.pi*r.uniform(900,1900)*t)*np.exp(-t*60)
        at(x,c/np.abs(c).max(),r.uniform(.05,.34),r.uniform(.04,.13))
    save(f'RamBlow/ram_blow_{k+1}.wav',np.tanh(1.5*x*(T/.0015).clip(0,1)))
for k in range(3):  # timber giving way: cracks close upon each other, then boards that land one after the other
    r=np.random.default_rng(760+k); T=np.arange(int(2.1*SR))/SR; x=np.zeros(len(T))
    for t0 in np.sort(np.concatenate(([0],r.exponential(.09,r.integers(16,23)).cumsum()))):
        if t0>1.1: break
        t=T[:int(r.uniform(.05,.16)*SR)]; c=bp(r.standard_normal(len(t)),r.uniform(300,900),r.uniform(3000,7500))*np.exp(-t*r.uniform(35,110))
        at(x,c/np.abs(c).max(),t0,r.uniform(.25,.95)*np.exp(-t0*1.3))
    for t0 in r.uniform(.12,1.35,8):
        t=T[:int(.32*SR)]; b=modes(r,t,r.uniform(130,330),WOOD[:5],24); at(x,b/np.abs(b).max(),t0,r.uniform(.22,.55)*np.exp(-t0*.7))
    x+=.95*np.exp(-T*8)*np.sin(2*np.pi*(55*T+5*(1-np.exp(-T*22))/6.28))
    save(f'WoodCrash/wood_crash_{k+1}.wav',np.tanh(1.3*x*(T/.001).clip(0,1)))
for k in range(4):  # an axle that sticks and slips: a sawtooth of slips whose pace wanders, through the wood's own notes
    r=np.random.default_rng(820+k); D=r.uniform(.7,1.05); T=np.arange(int(D*SR))/SR
    pace=r.uniform(75,120)*(1+.38*np.sin(2*np.pi*(r.uniform(.5,.9)*T+r.uniform(0,1)))+.05*np.interp(T,np.linspace(0,D,14),r.standard_normal(14)))
    ph=np.cumsum(pace)/SR; slip=np.diff(np.floor(ph),prepend=0)*(1+.5*r.standard_normal(len(T)))
    body=np.zeros(len(T))
    for f0,q,a in ((r.uniform(420,520),28,1.),(r.uniform(820,980),40,.8),(r.uniform(1500,1900),70,.45),(r.uniform(2500,3100),110,.2)):
        t=np.arange(int(.09*SR))/SR; body+=a*np.convolve(slip,np.exp(-t*q)*np.sin(2*np.pi*f0*t))[:len(T)]
    roll=bp(r.standard_normal(len(T)),60,260); env=np.sin(np.pi*(T/D))**.7
    save(f'CartCreak/cart_creak_{k+1}.wav',(body/np.abs(body).max()+.5*roll/np.abs(roll).max())*env,-2.)
