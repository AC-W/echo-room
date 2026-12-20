"""Echo Room radio scores. Run with Python + numpy/scipy. No sample inputs.
All cue placement and room responses wrap around the end of each reel.
"""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io.wavfile import write

out = Path(__file__).resolve().parents[1]/'Assets/Resources/Broadcast'
out.mkdir(exist_ok=True)
rate = 32000
tau = np.pi*2
rng = np.random.default_rng(1804)
rand = rng.uniform
N = 84*rate
bus = np.zeros(N)

def time(d):
    return np.arange(round(d*rate))/rate

def amp(x):
    return np.sqrt(np.mean(x*x))

def bp(x, low, high):
    return sosfilt(butter(2,[low,high],fs=rate,btype='bandpass',output='sos'),x)

def air(t,lo,hi):
    x = bp(rng.standard_normal(t.size),lo,hi)
    return x/amp(x)

def env(t,a,d):
    return -np.expm1(-t/a)*np.exp(-t/d)

def note(n):
    return 440*2**((n-69)/12)

def put(at, y):
    i = round(at*rate)%N
    n = min(len(y),N-i)
    bus[i:i+n] += y[:n]
    bus[:len(y)-n] += y[n:]

def mute_ends(y):
    k = round(rate*.025)
    y[:k] *= np.linspace(0,1,k)
    y[-k:] *= np.linspace(1,0,k)
    return y

def sing(at, n, d, vol, glide=0, vowel=False, trem=0):
    # Slow independent pitch drift and a late slide, with either bow or vowel resonances.
    t = time(d)
    x = t/d
    v = rand(4.1,5.4)
    drift = np.interp(x,np.linspace(0,1,16),rng.normal(0,.002,16))
    f = note(n)*(1+drift+.005*np.sin(tau*v*t)+.002*np.sin(tau*1.55*t))
    f *= 2**(glide*(1-np.cos(np.pi*np.clip((x-.52)*2.25,0,1)))/24)
    p = tau*np.cumsum(f)/rate
    y = 0
    for i in range(1,15):
        a = i**(-1.08)
        if vowel:
            a = .22*a + np.exp(-((f*i-510-130*np.sin(x*4))/126)**2)
            a += .52*np.exp(-((f*i-1020)/196)**2)+.13*np.exp(-((f*i-2470)/223)**2)
        y += a*np.sin(i*p+rand(0,tau))
    y = y/amp(y)+air(t,820,3100)*(.048 if vowel else .034)
    shape = np.sin(x*np.pi)**1.1*(.87+.13*np.sin(11*t+rand(0,tau)))
    if trem:
        shape *= .64+.36*np.cos(tau*trem*t)
    put(at,y*vol*shape)

def key(at,n,vol,d=1,metal=0,reverse=False):
    # Paired detuned strings or a bent metal tine.
    t = time(d*4)
    f = note(n)
    y = 0
    for i,(r,a) in enumerate([(1,1),(1.004,.47),(2.008+.64*metal,.43),
                               (3.015+.91*metal,.26),(4.04+1.5*metal,.17),(6.11+.26*metal,.11)]):
        y += a*np.sin(tau*r*f*(t+.0009*np.sin(9*t)))*env(t,.006,d/(1+.43*i))
    y += air(t,300,2850)*env(t,.002,.026)*.18
    y[-800:] *= np.linspace(1,0,800)
    if reverse:
        put(at-len(t)/rate,vol*y[::-1])
    else:
        put(at,vol*y)

def motor(at,n,vol,d,fall=0):
    t = time(d)
    p = tau*note(n)*(t+.0009*np.sin(8*t)+fall*t*t/(2*d))
    y = np.tanh(1.5*np.sin(p)+np.sin(2*p)+.42*np.sin(p*3.009))
    put(at,vol*y*env(t,.012,d*.23))

def wash(at,d,lo,hi,vol):
    t = time(d)
    put(at,vol*air(t,lo,hi)*np.sin(np.pi*t/d)**2*(.8+.2*np.cos(8*t)))

def save(name,x):
    write(out/(name+'.wav'),rate,np.round(x*32767).astype(np.int16))

def broadcast(name,tail,wet,echo):
    # Re-record through a small, slightly overloaded speaker. Circular delay,
    # scatter reflections and filtering so there is no added pause at the seam.
    t = time(tail)
    ir = bp(rng.normal(size=len(t)),150,3800)*env(t,.03,tail*.165)
    ir *= wet/np.linalg.norm(ir)
    ir[0] = 1
    ir[int(rate*.053)] += .19
    ir[int(rate*.087)] -= .12
    x = bus + .25*np.roll(bus,round(rate*echo))+.13*np.roll(bus,round(rate*echo*2))
    y = fftconvolve(x,ir)
    y[:len(ir)-1] += y[N:]
    y = y[:N]/amp(y)
    y += .023*rng.normal(size=N)
    y = bp(np.r_[y[-rate:],y],68,5300)[rate:]
    y += .29*bp(np.r_[y[-rate:],y],830,1620)[rate:]
    y = .78*np.tanh(y/amp(y)*.224)
    print(name, 'rms',round(20*np.log10(amp(y)),2), 'peak', round(max(abs(y)),3),flush=True)
    save(name,y)
    bus.fill(0)

# House. A piano with its felt left against the wires. Remove one beat every
# other pass, then bring in the low strings where the missing note should be.
for i,bass in enumerate([38,38,37,34,38,41,37,32,38,37,34,38]):
    at = i*7
    sing(at-2,bass,9.6,.13, -.36 if i%3 else 0)
    sing(at+1,bass+7.09,7,.075,1.1)
    for j,k in enumerate([0,3,7,9,10,16,21,24]):
        if (i%2 and j in (2,5)) or (i in (3,10) and j>2): continue
        n = [62,50,69,63,57,70,69,51][j]
        if i in (5,6,8,9):
            n += [0,-1,1,-5,0,0,-5,0][j]
            motor(at+k*.25,bass-1,.17,1.17)
        key(at+k*.25+rand(-.018,.018),n,[.51,.39,.2,.42,.2,.33,.15,.25][j],.85)
    if i%3 == 1:
        key(at+6.72,63,.33,1.2,reverse=True)
        wash(at+4,2.9,480,2400,.055)
for i in (16,32,47,55,61.5):
    for n in [61.94,62.16,69]:
        sing(i+rand(-.27,.27),n,6,.071,rand(-1.5,.1),trem=4.3)
broadcast('Below the Boards',2.1,.62,.375)

# Meadow. A wind-blown choir, three groups breathing at different times.
for i,bass in enumerate([43,41,40,36,43,42,40,36]):
    at = 10.5*i
    sing(at-4,bass-12,15,.115,.07)
    wash(at-2,12,230,800,.042)
    for j,k in enumerate([0,7,14,19]):
        a = .094 if j<3 else .047
        sing(at+j*.34-2.8,bass+k,11.9,a,[0,.3,-2,-1][j],True)
        sing(at+j*.45-1,bass+k+.15,9.5,.53*a,-.25,True)
    for j,n in enumerate([[74,71,76],[72,69,64],[71,72,66],[67,62,60]][i%4]):
        when = at+[0,3.72,7.27][j]
        sing(when-1,n,4.9,.14,[-.32,.4,-2][j],True)
        key(when+.4,n+12,.134,1.6,.26,reverse=(i+j)%2==0)
        if i in [2,4,5,6]:
            sing(when-.3,n-11.88,4.62,.11,-.6,True,3.6)
    if i in [3,6]:
        wash(at+3,6,800,3600,.054)
        sing(at+3,74,7.5,.072,-9)
broadcast('The Hollow Choir',5.4,1.13,.91)

# Wedding Floor. A plucked string shadowed by a high bowed line. Soft attacks
# and long sustains leave space for the bride's real wooden knocks.
for i,root in enumerate([45,45,41,40,45,46,41,40,38,41,40,45]):
    at = 7*i
    sing(at-2,root-12,10,.14)
    sing(at-1,root+7.12,8.4,.089,-.28)
    for j,n in enumerate([[69,72,76,79,76],[81,76,72,74,69],[70,69,65,64,62]][i%3]):
        s = at+[.08,1.64,2.47,5.04,5.62][j]
        key(s,n-12,.323,1.12,.12)
        if i%3==2 or 6<=i<=9:
            key(s+.116,n,.118,1.5,.07)
        if j in [0,3]:
            sing(s-.69,n,3.5,.106,-(2 if j==3 else .51))
    if i%2:
        sing(at+1,69.19,6,.085,1.7,True)
        key(at+3,53,.38,1.6,.71,True)
for at in (19,39,47,55,63):
    for j in range(3):
        sing(at+.17*j,69+j*.19,6.9,.044,-5+j*2,False,5.4)
broadcast('Thread for Two',3.2,.79,.585)

# Black Rain. A descending lift panel, compressor and wet tape. Every other
# cycle the "doors closing" chord is pulled out of tune and the bass runs on.
for i,root in enumerate([35,35,34,29,35,36,34,30,35,34,29,35]):
    at = i*7
    sing(at-3,root,11,.114,.07)
    sing(at-1.5,root+12.18,9.3,.065,-.58,trem=2.2857)
    wash(at-1,9,380,2200,.03)
    count = [5,8,8,2,7,12,12,6,14,14,10,3][i]
    for j in range(count):
        s = at + j*.4375
        motor(s, root+[0,12,0,7,1,0,0][j%7],.33 if j%4==0 else .19,.83,-.079)
        if j%3==1:
            wash(s+.19,.26,1170,4750,.035)
    for j,n in enumerate([[78,72,71,66],[78,72,65,59],[73,71,67,66]][i%3]):
        s = at+[.01,.84,3.5,4.31][j]
        key(s,n,.24 if j%2 else .34,1.24,.91)
        if i%2: key(s-.7,n-12,.31,1.2,.8,True)
    if i in [1,4,6,8,9,10]:
        for j in range(3):
            sing(at+1+.15*j,59+.28*j,6.4,.084,[-7,-6,-1][j],True)
    if i in [2,6,9]:
        wash(at+3,3.2,210,670,.083)
        for j in range(12): wash(at+5.62+j*.098,.07,700,3200,rand(.021,.112))
broadcast('Last Lift',2.86,.77,.4375)

# The weather and wet steps are made from field recordings in FourthLine.py.
bus.fill(0)
key(0,78,.51,.56,.91)
key(.33,71,.45,.71,.91)
save('Intercom',.75*np.tanh(bus[:3*rate]))

