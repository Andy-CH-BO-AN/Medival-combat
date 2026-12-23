"""Synthesises the bow's sounds from scratch (no recordings): string twang, draw creak, arrow hits.
Run with Blender's Python (numpy); writes 44.1 kHz mono 16-bit WAV, peak -1 dBFS."""
import numpy as np, wave, sys, os
out=sys.argv[-1]; SR=44100
def save(name,x):
    x=x/np.max(np.abs(x))*10**(-1/20); n=int(.004*SR); x[-n:]*=np.linspace(1,0,n)
    p=os.path.join(out,name); os.makedirs(os.path.dirname(p),exist_ok=True)
    w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes()); w.close(); print(name,round(len(x)/SR,2))
def lp(x,fc):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(X/np.sqrt(1+(f/fc)**4),len(x))
def bp(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(X/np.sqrt(1+(f/hi)**4)*(f**2/(f**2+lo**2)),len(x))
def t(s): return np.arange(int(s*SR))/SR
for k in range(3):  # release: a slap, a short low string hum, air
    r=np.random.default_rng(10+k); T=t(.42); f0=[92,101,85][k]
    hum=sum(np.sin(2*np.pi*f0*h*(1+.0006*h*h)*T*(1+.05*np.exp(-T*40))+r.uniform(0,6))/h**1.1*np.exp(-T*(11+4*h)) for h in range(1,12))
    slap=bp(r.standard_normal(len(T)),300,3800)*np.exp(-T*140)
    air=bp(r.standard_normal(len(T)),700,5000)*(T/.03).clip(0,1)*np.exp(-T*17)
    save(f'BowRelease/bow_release_{k+1}.wav', .55*hum/np.abs(hum).max()+.9*slap/np.abs(slap).max()+.22*air/np.abs(air).max())
for k in range(2):  # draw: wood under load, stick-slip ticks that speed up
    r=np.random.default_rng(30+k); T=t(.95); x=np.zeros(len(T)); p=.03
    while p<.88:
        i=int(p*SR); L=int(.03*SR); e=np.exp(-np.arange(L)/SR*r.uniform(160,330)); f=r.uniform(380,950)
        y=(np.sin(2*np.pi*f*np.arange(L)/SR)+.6*np.sin(2*np.pi*f*2.3*np.arange(L)/SR))*e*r.uniform(.2,1)*(.35+.65*p/.88)
        x[i:i+L]+=y[:len(x)-i]; p+=r.uniform(.012,.05)*(1.25-.6*p)
    x+=.05*bp(r.standard_normal(len(T)),200,1400)*np.sin(np.pi*T/.95)
    save(f'BowDraw/bow_draw_{k+1}.wav', lp(x,3500))
for k in range(3):  # an arrow in wood, sand or a shield: a knock, then the shaft quivers
    r=np.random.default_rng(50+k); T=t(.4); f=[185,210,165][k]; q=[34,39,30][k]
    knock=np.sin(2*np.pi*f*T*(1+.5*np.exp(-T*90)))*np.exp(-T*55)+.7*bp(r.standard_normal(len(T)),250,2600)*np.exp(-T*190)
    quiver=np.sin(2*np.pi*f*2.7*T)*(.5+.5*np.sin(2*np.pi*q*T))*np.exp(-T*13)*(T/.01).clip(0,1)
    save(f'ArrowHit/arrow_hit_{k+1}.wav', knock+.16*quiver)
