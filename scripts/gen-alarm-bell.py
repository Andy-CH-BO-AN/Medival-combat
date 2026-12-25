"""Synthesises one stroke of a town's alarm bell from scratch (no recordings): the partials of a small cast
bell, each split in two as no bell is quite round, the clapper's knock, and the hum that stays. Run with any
Python that has numpy; writes 44.1 kHz mono 16-bit WAV, peak -1 dBFS, into the folder given
(Assets/_Project/Audio/Clips)."""
import numpy as np, wave, sys, os
out=sys.argv[-1]; SR=44100
def save(name,x,peak=-1.):
    x=x/np.max(np.abs(x))*10**(peak/20); n=int(.05*SR); x[-n:]*=np.linspace(1,0,n)
    p=os.path.join(out,name); os.makedirs(os.path.dirname(p),exist_ok=True)
    w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes()); w.close(); print(name,round(len(x)/SR,2))
def bp(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(X/np.sqrt(1+(f/hi)**4)*(f**2/(f**2+lo**2)),len(x))
# of the strike note: hum, prime, tierce, quint, nominal and what rings above them; how loud, and how fast it dies (1/s)
PARTIALS=((.5,.34,.75),(1.,.62,1.25),(1.19,.8,1.5),(1.5,.3,2.4),(2.,1.,2.2),(2.51,.42,3.4),(2.66,.36,3.9),(3.01,.4,4.4),(4.16,.3,6.5),(5.43,.2,9.),(6.79,.13,13.),(8.2,.08,18.))
for k in range(3):  # three strokes of the same bell, not struck alike
    r=np.random.default_rng(300+k); D=2.7; T=np.arange(int(D*SR))/SR; f=476.; hard=[1.,.82,1.15][k]
    x=np.zeros_like(T)
    for h,a,d in PARTIALS:
        split=r.uniform(.6,1.9)*np.sqrt(h); a=a*(hard if h>2.2 else 1.)*r.uniform(.88,1.12)
        x+=a*np.exp(-T*d)*(np.sin(2*np.pi*f*h*T+r.uniform(0,6))+.55*np.sin(2*np.pi*(f*h+split)*T+r.uniform(0,6)))
    x*=(T/.0012).clip(0,1); x/=np.abs(x).max()
    knock=bp(r.standard_normal(len(T)),1200,6500)*np.exp(-T*170); clank=np.sin(2*np.pi*182*T)*np.exp(-T*60)
    save(f'AlarmBell/alarm_bell_{k+1}.wav', x+.24*hard*knock/np.abs(knock).max()+.16*clank)
