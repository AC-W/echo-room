"""Original stereo capture cues. Python, NumPy, SciPy. No sampled speech or film sound."""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io.wavfile import write

root = Path(__file__).resolve().parents[1]/'Assets/Resources'
sr = 48000
rng = np.random.default_rng(476)
tau = np.pi*2
def time(s): return np.arange(round(s*sr))/sr
def norm(x): return x/max(abs(x))
def band(x,l,h): return sosfilt(butter(2,[l,h],fs=sr,btype="bandpass",output="sos"),x)
def air(t,l,h): return norm(band(rng.normal(size=len(t)),l,h))
def env(t,a,d): return (1-np.exp(-t/a))*np.exp(-t/d)

def put(when,x,vol,pan=0):
    for k,side in enumerate([-1,1]):
        start = round(sr*(when+.00054*max(0,-pan*side)))
        out[start:start+len(x),k] += norm(x)*vol*np.sqrt((1+side*pan)/2)

# Close-miked consonants. A tongue releases, then the air resonances shift
# from one vowel to the next. No voiced oscillator in the whisper layer.
def whisper(length,n):
    t = time(length)
    carrier = rng.standard_normal(len(t))
    vowels = [(505,1430,2680),(362,2200,3040),(740,1200,2560),
              (361,810,2330),(540,1810,2540),(310,2570,3310)]
    def mouth(v):
        return sum(a*norm(band(carrier,f*.924,f*1.076))
                   for a,f in zip([1,.86,.48],vowels[v%6]))
    u = t/length
    slide = np.clip((u-.28)*2.1,0,1)
    body = mouth(n)*(1-slide)+mouth(n+2)*slide
    body *= np.sin(np.pi*u**.77)**1.6
    edge = [3400,5300,1900,6400,2900,4050][n%6]
    hiss = air(t,edge,edge+2600)*env(t,.00065,.009+length*.115)
    click = np.sin(tau*(1160+180*n)*t*(1+18*t))*env(t,.00012,.0014)
    return body+.95*hiss+.29*click+.13*air(t,1600,7400)*np.sin(np.pi*u)

def throat(base):
    t = time(.44)
    f = base*np.interp(t,[0,.019,.057,.124,.24,.43],[1.28,1.66,1.3,.73,.9,.43])
    f *= 1+.056*np.sin(tau*36*t)+.02*air(t,80,440)
    phase = tau*np.cumsum(f)/sr
    y = sum(np.sin(i*phase+.1*i)*(np.exp(-((i*f-908)/377)**2)+
            .46*np.exp(-((i*f-1897)/380)**2)+.21*np.exp(-((i*f-3117)/454)**2)+.41/i)
            for i in range(1,14))
    return np.tanh(y*.73+air(t,850,7900)*.52)*env(t,.001,.105)*np.clip((.44-t)*12,0,1)

for name in ['Wedding/LastEcho','Broadcast/Undertow','Broadcast/Tenant']:
    bride = name == 'Wedding/LastEcho'
    tenant = name == 'Broadcast/Tenant'
    out = np.zeros((len(time(2.15)),2))
    side = 1 if bride else -1
    # All three attacks land on the first buffer. Leave the middle of the
    # spectrum clear for the tongue after the short pressure transient.
    t = time(.54)
    put(0,air(t,180,6700)*env(t,.0001,.027),.91)
    put(0,np.sin(tau*(48*t+2.66*(1-np.exp(-t*47))))*env(t,.0007,.124),.68)
    put(0,throat(376 if bride else 223 if tenant else 166),.49,side*.19)
    put(.009,throat(259 if bride else 229 if tenant else 115),.32,-side*.46)
    if tenant:
        # His smile holds. On the second neck movement a small, unnaturally
        # pitched inhalation plays as if inside the listener's mouth.
        put(.167,throat(145)[::-1],.265,.41)
        put(.588,throat(319),.245,-.13)
        put(.58,air(t,780,5800)*env(t,.0007,.026),.41)
    syllables = [1,4,5,0,3,1,4,0,5,2,2,1,3,0,5,4,0,1,3,4,5,0]
    at = [0,.093,.158,.226,.313,.369,.42,.48,.526,.568,.647,.703,
          .752,.821,.86,.906,.959,1.02,1.065,1.103,1.145,1.183]
    for j,(s,n) in enumerate(zip(at,syllables)):
        d = (at[j+1]-s if j+1<len(at) else .077)*1.52
        pan = side*np.interp(s,[0,.32,.53,.58,.87,1.14],[.85,.72,-.26,-.94,-.86,.82])
        put(s,whisper(d,n),rng.uniform(.37,.52),pan)
        if j in [2,3,6,7,9,10,13,14,15,16,17,18,19,20]:
            put(s+.017,whisper(d*1.42,n+1),.18,-pan)
    t = time(.91)
    put(.31,air(t,186,1370)*np.sin(np.pi*t/.91)**2,.18,-side*.68)
    t = time(.29)
    for c in (0,1):
        tail = air(t,190,3800)*env(t,.013,.043)
        out[:,c] += fftconvolve(out[:,c],tail/np.linalg.norm(tail)*.12)[:len(out)]
    # Sever the sound, then leave one breath on the opposite ear.
    out[round(1.23*sr):round(1.27*sr)] *= np.linspace(1,0,round(.04*sr))[:,None]
    out[round(1.27*sr):] = 0
    put(1.558,whisper(.143,2),.19,-side*.94)
    put(1.647,whisper(.237,3),.135,-side*.89)
    out = .78*np.tanh(out*1.55)
    write(root/(name+'.wav'),sr,(out*32767).astype(np.int16))
    print(name,'peak',round(20*np.log10(np.max(abs(out))),1),'dBFS')
    for a,b in [(0,.02),(.12,.6),(.6,1.23),(1.27,1.55),(1.55,1.9)]:
        rms = np.mean(out[round(a*sr):round(b*sr)]**2,axis=0)**.5
        print(a,b,np.round(20*np.log10(np.maximum(rms,1e-9)),1))

# Mono, so the player can localise the pursuer before contact. The last
# inhalation catches on the same consonants that start the stereo attack.
for j in range(4):
    t = time(.94 if j<3 else 1.28)
    voice = air(t,480,3450)*.21+air(t,160,490)*.32
    u = t/t[-1]
    voice *= np.sin(np.pi*u**(1.4 if j%2 else .66))**1.7
    voice *= .73+.18*np.sin(tau*(10+j)*t)+.08*np.sin(tau*43*t)
    if j==3:
        # A reply with the cadence of a question, too close to the floor.
        pieces = [(.037,.21,2),(.176,.146,1),(.38,.087,5),(.831,.232,3),(.97,.175,2)]
    else:
        pieces = [(.135+.043*j,.224,3+j),(.315+.037*j,.113,1),(.513,.3,2+j)]
    for offset,dur,n in pieces:
        a = round(sr*offset)
        part = whisper(dur,n)
        if j==1 or (n==3 and j!=3):part=part[::-1]
        voice[a:a+len(part)] += norm(part)*(.36 if j==3 else .147)
    impulse = air(time(.21),260,3610)*env(time(.21),.009,.036)
    voice += fftconvolve(voice,impulse/np.linalg.norm(impulse)*.21)[:len(t)]
    voice = .74*np.tanh(1.5*norm(voice))
    voice[-1200:] *= np.linspace(1,0,1200)
    write(root/f'Broadcast/Breath{j}.wav',sr,(voice*32767).astype(np.int16))
