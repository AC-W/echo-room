"""Build The Fourth Line. Requires NumPy, SciPy, soundfile.
python FourthLine.py <folder of LineVoices.ps1 output> <Water_drops_dripping.ogg> <Rain.ogg> <Sound_of_rain.ogg>
Use the three recordings specified in Acoustic/CREDITS.txt.
"""
from pathlib import Path
import sys, json
import numpy as np
from scipy.signal import butter, sosfilt, resample_poly, fftconvolve
import soundfile as sf

resources = Path(__file__).resolve().parents[1]/'Assets/Resources'
bank = resources/'Line'
rng=np.random.default_rng(180493)
rate=32000
tau=2*np.pi
def t(d): return np.arange(round(rate*d))/rate
def norm(x): return x/max(np.max(np.abs(x)),1e-8)
def bp(x,l,h): return sosfilt(butter(2,[l,h],fs=rate,btype='band',output='sos'),x)
def air(a,l,h): return norm(bp(rng.normal(size=len(a)),l,h))
def read(path):
    x,r=sf.read(path,always_2d=True)
    return resample_poly(x.mean(1),rate,r)
def env(a,attack,decay):return (1-np.exp(-a/attack))*np.exp(-a/decay)
def fade(x,k):
    n=min(len(x),round(rate*k))
    x[-n:]*=np.linspace(1,0,n)
    return x
def write(path,x):
    assert np.isfinite(x).all() and np.max(abs(x))<1
    sf.write(path.with_suffix('.wav'),x,rate,subtype='PCM_16')
def tail(x,seconds,wet):
    a=t(seconds)
    h=air(a,220,5100)*env(a,.009,seconds/6)
    h*=wet/np.linalg.norm(h)
    h[0]=1
    return fftconvolve(x,h)

# Ten genuine drops. Keep differences in attack, cavity size, air and
# secondary splashes. Tame the highest resonance, leave the first impact dry.
recording=read(sys.argv[2])
drops=[]
for i,when in enumerate([.145,1.931,3.861,5.512,7.448,9.104,10.90,12.711,14.512,16.323]):
    hit=round(when*rate)
    x=recording[hit-1160:hit+13440].copy()
    x=bp(x,128,7900)
    x[:350]*=np.linspace(0,1,350)
    x=fade(x,.147)
    x=norm(x+.41*bp(x,250,1850))
    drops.append(x)
    y=tail(x,.46,.24)
    write(bank/f'Drip{i}',.82*np.tanh(1.4*y))
# Waterproof shoes on tile. Scatter actual impacts under the heel and
# straddle the two contacts with a damp scuff. No pitch sweeps.
for i in range(4):
    a=t(.91)
    x=np.zeros(len(a))
    for at,d,g in [(.001,.044,.73),(.066,.072,.5),(.213,.057,.19)]:
        j=round(at*rate)
        x[j:]+=g*(air(a,80,460)+.42*air(a,720,5200))[:len(x)-j]*env(a,.004,d)[:len(x)-j]
    for j in range(9):
        y=drops[(i*3+j)%len(drops)]
        k=round(rate*rng.uniform(.0,.245))
        x[k:k+len(y)]+=y*rng.uniform(.018,.094)
    write(resources/'Broadcast'/f'Tile{i}',.72*norm(tail(x,.19,.16)))

# A phone codec with a soft knee, a relay click and very little tape hiss.
# Keep this channel dry enough to hear numbers clearly.
for line in json.loads((bank/'Messages.json').read_text(encoding='utf8'))['lines']:
    name=line['key']
    voice=read(Path(sys.argv[1])/(name+'.wav'))
    inds=np.flatnonzero(abs(voice)>.002)
    x=voice[max(0,inds[0]-1150):inds[-1]+2300]
    x=bp(x,210,4900)
    y=np.tanh(x/(np.std(x)*3.2))
    y=np.pad(y,(2500,3800))
    a=t(len(y)/rate)
    y+=.012*air(a,210,5400)
    y+=.48*air(a,170,3400)*env(a,.0002,.009)
    y+=.31*air(a,160,3100)*env(np.maximum(0,a-a[-1]+.079),.0002,.009)
    write(bank/name,fade(.68*norm(tail(y,.143,.083)),.07))
# Three distinct pipe lengths for the chime puzzle.
for i,f in enumerate([274,409,616]):
    a=t(1.31)
    x=sum(np.sin(tau*f*k*a)*env(a,.003,d)*v for k,v,d in
          [(1,1,.43),(1.008,.22,.36),(2.73,.27,.19),(4.08,.127,.15),(5.27,.115,.056)])
    x+=air(a,660,6200)*.46*env(a,.001,.03)
    write(bank/f'Reed{i}',.69*norm(tail(fade(x,.2),.54,.25)))
a=t(.77)
x=air(a,125,1900)*.53*env(a,.014,.15)
for i in range(9):
    s=np.maximum(a-.012-.042*i,0)
    x+=air(a,590,8700)*env(s,.0004,.014)+.21*np.sin(tau*178*s)*env(s,.002,.028)
write(bank/'Valve',.72*norm(tail(x,.29,.18)))
a=t(.54)
write(bank/'Page',.71*norm(tail(air(a,630,5400)*env(a,.032,.08)+.38*air(a,240,1600)*env(a,.003,.057),.19,.12)))
a=t(.45)
write(bank/'Pilot',.6*norm((np.sin(tau*447*a)+.33*np.sin(tau*688*a))*env(a,.018,.083)))

# Distinct attacks mixed to the same stereo headroom. The Tenant retains
# the close-mic speech cue made by LastEcho.py.
def put(s,x,vol,pan=0):
    for j,p in enumerate([-1,1]):
        k=round((s+.00051*max(0,-p*pan))*rate)
        n=min(len(x),len(mix)-k)
        mix[k:k+n,j]+=norm(x)[:n]*vol*np.sqrt((1+p*pan)/2)
def finish(name):
    for j in range(2):
        mix[:,j]=fade(tail(mix[:,j],.35,.18)[:len(mix)],.125)
    y=.79*np.tanh(1.45*mix)
    print(name,'peak',np.round(np.max(abs(y)),3),'onset',np.argmax(np.max(abs(y),1)>.02)/rate)
    write(bank/name,y)
def shriek(d,points):
    a=t(d)
    f=np.interp(a,np.linspace(0,d,len(points)),points)*(1+.03*np.sin(89*a)+.013*air(a,14,80))
    p=tau*np.cumsum(f)/rate
    reed=sum(np.sin(p*k+.35*k)*(.58*np.exp(-((k*f-1970)/590)**2)+.8*np.exp(-((k*f-750)/430)**2)+.21/k) for k in range(1,13))
    return np.tanh(reed*.65+.55*air(a,130,6900))*env(a,.002,.33*d)
def hiss(d):
    a=t(d)
    return (air(a,2300,7150)*.57+air(a,580,1560)+.5*air(a,1900,2350))*env(a,.003,d*.24)
def sub(f,d):
    a=t(d)
    return np.sin(tau*(f*a+2.1*(1-np.exp(-38*a))))*env(a,.0008,d*.22)
# Wedding: a torn brocade snap, bronze beating against itself, a cracked
# high vocal slide and a final unanswered knock as the veil returns.
mix=np.zeros((len(t(2.15)),2))
a=t(1.81)
put(0,air(a,340,11000)*env(a,.00024,.044),.89)
put(0,sub(87,.5),.52)
for f,p in [(331,-.51),(339,.58)]:
    x=sum(np.sin(tau*a*f*k)*env(a,.0015,.47/k**.42)/k**.45 for k in [1,1.43,2.85,3.09,4.92,5.56])
    put(0,x,.44,p)
put(.026,shriek(1.25,[483,725,702,616,373,272,358,280]),.62,.2)
for j,s in enumerate([.07,.142,.207,.375,.48,.52,.6,.683,.714,.761,.807,.846,.88]):
    put(s,hiss(.104),.275,(-1)**j*.74)
put(1.554,read(resources/'Wedding/Wood.wav'),.32,-.82)
finish('SilkSplit')

# Rain: iron doors buckle in three stages. The voice at the far end of the
# shaft is crushed into electrical hash and swept out by a pressure release.
mix.fill(0)
a=t(1.9)
for j,(s,p) in enumerate([(0,.12),(.093,-.81),(.272,.71),(.862,-.66)]):
    gain=[1,.61,.56,.28][j]
    put(s,sub(46+12*j,.84),.73*gain,p)
    put(s,air(a,115,6100)*env(a,.00015,.061),.93*gain,p)
    put(s,sum(np.sin(tau*f*a)*env(a,.00057,r) for f,r in [(179,.27),(236,.13),(443,.36),(1440,.25),(2992,.095)]),.46*gain,p)
put(.031,shriek(1.42,[154,271,102,192,146,82,75]),.58,-.05)
put(.16,air(a,70,1370)*env(a,.072,.44),.49,.6)
for j in range(21):
    put(.452+j*.029,hiss(.046),.25-.006*j,np.sin(j*.39))
put(1.48,air(t(.53),62,2350)*env(t(.53),.005,.094),.2,-.71)
finish('LiftDrop')

# Meadow: a flock exploding from the reeds, the four-note phrase collapsing
# down through a resonant low pass and a single submerged exhalation.
mix.fill(0)
put(0,sub(67,.73),.65)
a=t(.85)
put(0,air(a,315,7680)*env(a,.00009,.089),.98)
for j in range(8):
    put(.006+j*.038,shriek(.57,[880+j*41,1210,906,411,162]),.23,(-1)**j*.86)
for i,j in enumerate([1,2,0,2]):
    y=read(bank/f'Reed{j}.wav')
    put(.032+i*.132,bp(y,80,3500-i*830),.42-.06*i,i*.43-.62)
a=t(1.4)
put(.26,air(a,65,780)*env(a,.069,.42),.54)
put(.42,shriek(1.15,[130,115,70,184,80]),.28,.67)
put(1.47,hiss(.49)[::-1],.163,-.88)
finish('BelowWater')


# Two continuously varying beds. Overlap independent excerpts across the
# wrap point so there is no periodic gap or abrupt change in the weather.
near,far=[read(arg)[rate:-rate] for arg in sys.argv[3:5]]
def bed(source, length, low, high):
    x=bp(source,low,high)
    x=x/np.std(x)
    loop=np.zeros(int(rate*length))
    stride=rate*3
    weight=np.sin(np.linspace(0,np.pi,2*stride,endpoint=False))
    for offset in range(0,len(loop),stride):
        j=rng.integers(0,len(x)-2*stride)
        loop[(offset+np.arange(len(weight)))%len(loop)]+=weight*x[j:j+len(weight)]
    return loop
for name,duration,wet,lo,hi in [('Broadcast/Awning',63,.78,102,9400),('Line/GrassRain',48,.19,260,7100)]:
    x=wet*bed(near,duration,lo,hi)+(1-wet)*bed(far,duration,lo,hi)
    x+=.32*bed(far,duration,66,400)
    x=.86*np.tanh(x*(.114 if wet>.5 else .089)/np.std(x))
    write(resources/name,x)
