"""Regenerate the original, mono Wedding Floor cues with numpy and scipy."""
from pathlib import Path
import numpy as np
from scipy.io.wavfile import write
from scipy.signal import butter, sosfilt, fftconvolve

out = Path(__file__).resolve().parents[1] / "Assets/Resources/Wedding"
out.mkdir(exist_ok=True)
rate = 44100
rng = np.random.default_rng(785)
tau = 2*np.pi

def timeline(seconds):
    return np.arange(round(seconds*rate))/rate

def noise(t, lo, hi):
    shape = butter(3,[lo, hi],fs=rate, btype='bandpass',output='sos')
    return sosfilt(shape,rng.standard_normal(t.size))

def env(t, attack, decay):
    return (1-np.exp(-t/attack))*np.exp(-t/decay)

def metal(t,f):
    return sum(gain*np.sin(tau*f*r*t)*env(t,.002,decay)
        for r,gain,decay in [(1,.72,.48),(1.011,.28,.52),(2.71,.35,.25),
                             (3.95,.23,.16),(5.07,.08,.11),(6.34,.05,.08)])

def room(name,x,wet=.13):
    t=timeline(.64)
    tail=noise(t,350,6200)*env(t,.01,.13)
    tail*=wet/np.linalg.norm(tail)
    tail[0]=1
    for delay,gain in [(.024,.08),(.053,-.09),(.104,.053)]:
        tail[int(delay*rate)]+=gain
    y=fftconvolve(x,tail)
    y=y/max(abs(y))*.78
    write(out/(name+'.wav'),rate,(y*32767).astype(np.int16))

t=timeline(2.5)
room('Bell',metal(t,657)+noise(t,1700,6400)*env(t,.001,.021)*.14)
room('Seal',metal(t,554)+.73*metal(np.maximum(t-.22,0),830),.19)
room('Split',metal(t,129)*.62 + noise(t,480,4600)*env(t,.005,.22)*.5+
     np.sin(tau*(t*53+3.3*(1-np.exp(-15*t))))*env(t,.006,.5),.25)
t=timeline(.42)
room('Wood',.56*noise(t,1100,3400)*env(t,.0007,.016)+sum(
    a*np.sin(tau*f*t)*env(t,.001,d) for f,a,d in [(323,.91,.053),(546,.55,.042),(985,.3,.058)]),.06)
t=timeline(.82)
room('Silk',noise(t,600,5900)*env(t,.075,.14)+
     noise(t,90,520)*env(t,.003,.053)*2+.105*metal(np.maximum(0,t-.088),1246))
t=timeline(2.56)
f=np.interp(t,[0,.53,.65,1.1,1.34,1.6,2.12,2.55],[263,275,277,278,233,208,207,183])
f*=1+.015*np.sin(tau*5.31*t)+.005*noise(t,8,24)
phase=tau*np.cumsum(f)/rate
v=sum(np.sin(h*phase)*(.7*np.exp(-((f*h-609)/203)**2)+
        .45*np.exp(-((f*h-1080)/178)**2)+.27*np.exp(-((f*h-2410)/290)**2)+1/h)
      for h in range(1,17))
v+=np.sin(.501*phase)*.36+noise(t,890,6300)*.21
room('Lament',v*(.76+.22*np.sin(tau*.92*t))*np.sin(np.pi*t/t[-1])**1.35+
     noise(t,400,5200)*env(t,.15,.33)*1.3,.36)
