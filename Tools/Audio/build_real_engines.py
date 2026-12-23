#!/usr/bin/env python3
"""Engine loops from REAL CC0 bus recordings (Docs/AUDIO_LICENSE_REGISTER.md). Offline; numpy only.
  python3 build_real_engines.py <folder with fsNNN.wav, 44.1 kHz mono> <out folder>
Each loop: follow the firing note through a stretch of the recording, warp it to one constant engine speed, even out the loudness, close the loop.
Overrun loops are DERIVED from the pulling loops (quieter, duller). Six-cylinder four-stroke: rpm = firing note x 20."""
import sys,os,wave,numpy as np
SR=44100; SRC,OUT=sys.argv[1:3]
# piece: recording, from s, to s, guide points (s, Hz), search width
P=dict(
 volvo_idle=('173006',13.5,27.8,[(13,27.5),(28,27.5)],.05), volvo_pull=('173006',31.3,35.5,[(31.3,57),(35.5,79)],.07),
 b8r_c=('846043',32.5,37,[(32.5,67),(37,73)],.04), b8r_a1=('846043',14.2,18.4,[(14.2,66),(18.4,79)],.05), b8r_a2=('846043',18,22.3,[(18,77.5),(22.3,90)],.05), b8r_cr=('846043',332,346,[(332,69.6),(346,69.6)],.02),
 coach_idle=('453415',2,22,[(2,30),(22,30)],.06), mex_a=('831721',2.9,5.0,[(2.9,42),(3.6,55),(4.5,78),(5,87)],.09), mex_b=('831721',3.3,5.5,[(3.3,49),(4.5,78),(5.5,93)],.08), mex_c=('831721',8.3,11.8,[(8.3,74),(9.2,78.5),(10,84),(10.8,90),(11.8,93)],.04),
 india_idle=('508875',55,65.5,[(55,27.4),(65.5,27.4)],.05), india_a=('525293',75,81,[(75,48),(81,61)],.06), india_b=('525293',84,92.5,[(84,83),(92.5,96)],.04), nepal=('818467',.3,7.6,[(.3,109.5),(7.6,95)],.04),
 old_idle=('418436',68,98,[(68,31),(98,30)],.06), truck_a=('438083',19.2,21.8,[(19.2,62),(21.8,73)],.06), truck_b=('438083',22.5,27,[(22.5,75.5),(27,85.5)],.05), truck_c=('438083',30,40,[(30,90),(40,107)],.06))
SETS=dict(   # speed in rpm: main piece, optional piece whose upper band is added
 volvo_d8k=[(600,'volvo_idle',None),(1300,'b8r_c','volvo_pull'),(1550,'b8r_a1','volvo_pull'),(1850,'b8r_a2','volvo_pull')],
 tata_697=[(600,'coach_idle',None),(1100,'mex_a',None),(1500,'mex_b',None),(1900,'mex_c',None)],
 leyland_h6=[(600,'india_idle',None),(1100,'india_a',None),(1800,'india_b',None),(2150,'nepal',None)],
 midi_4cyl=[(650,'old_idle',None),(1300,'truck_a',None),(1650,'truck_b',None),(2100,'truck_c',None)])
def rd(f,a,b):
    w=wave.open(f'{SRC}/fs{f}.wav'); assert w.getframerate()==SR; w.setpos(int(a*SR)); return np.frombuffer(w.readframes(int((b-a)*SR)),'<i2')/32768.
def wr(p,x):
    os.makedirs(os.path.dirname(p),exist_ok=True); w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes()); w.close()
def filt(x,g):   # g(f) = gain
    n=len(x)+SR//2; X=np.fft.rfft(x,n); f=np.fft.rfftfreq(n,1/SR); return np.fft.irfft(X*g(f),n)[:len(x)]
hp=lambda c,k=4: (lambda f:1/np.sqrt(1+(c/np.maximum(f,1e-3))**(2*k)))
lp=lambda c,k=3: (lambda f:1/np.sqrt(1+(f/c)**(2*k)))
def smooth(x,s): n=max(3,int(s*SR)); c=np.cumsum(np.pad(x,(n//2+1,n-n//2-1),'edge')); return (c[n:]-c[:-n])[:len(x)]/n
def follow(x,a,g,tol):
    N=int(SR*.35);Z=8*N;H=int(SR*.05);w=np.hanning(N);T=[];F=[]
    for i in range(0,len(x)-N,H):
        t=(i+N/2)/SR; s=np.abs(np.fft.rfft(x[i:i+N]*w,Z)); c=np.interp(t+a,[p[0] for p in g],[p[1] for p in g]); lo,hi=int(c*(1-tol)*Z/SR),int(c*(1+tol)*Z/SR)+2; T.append(t);F.append((lo+np.argmax(s[lo:hi]))*SR/Z)
    T,F=np.array(T),np.array(F); d=1 if g[0][1]==g[-1][1] else 3; k=np.ones(len(T),bool)
    for _ in range(4): c=np.polyfit(T[k],F[k],d); r=np.abs(np.polyval(c,T)-F); k=r<=max(.4,2*np.median(r[k]))
    t=np.arange(len(x))/SR; return np.polyval(c,np.clip(t,T[0],T[-1])),np.median(r)
def steady(name,hz):
    f,a,b,g,tol=P[name]; x=rd(f,a,b); f0,res=follow(x,a,g,tol)
    if f=='438083':
        for h in (60,120,180): x=x-0; x=filt(x,lambda q,h=h:1-np.exp(-((q-h)/1.2)**2))
    if f in ('508875','525293','818467'): x=filt(x,lambda q:1+2.2*hp(450,1)(q))      # muffled inside recordings: +10 dB above about 450 Hz
    x=filt(x,hp(22)); ph=np.cumsum(f0)/SR; n=int((ph[-1]-ph[0])/hz*SR); t=np.interp(ph[0]+np.arange(n)*hz/SR,ph,np.arange(len(x)))
    y=np.interp(t,np.arange(len(x)),x); lev=np.sqrt(smooth(y**2,.45))+1e-5; return y/lev*.2,res
def loop(y,hz,cf=.35):
    y=y[:int(6*SR)]; n=int(cf*SR); per=SR/hz*3; L=len(y)-n-1; best=(-9,L); a=filt(y,lp(300)); h=a[:n]
    for l in range(int(L-min(6*per,.35*L)),L,8):      # end where the wave repeats: no beat at the joint
        s=a[l:l+n]; c=h@s/np.sqrt((h@h)*(s@s)+1e-12)
        if c>best[0]: best=(c,l)
    c,l=best; u=np.linspace(0,1,n); up,dn=np.sin(u*np.pi/2),np.cos(u*np.pi/2)
    if c>.5: up,dn=u,1-u
    o=y[:l].copy(); o[:n]=y[:n]*up+y[l:l+n]*dn; return o,c
def peak(y,hz):
    z=np.tile(y,int(np.ceil(3*SR/len(y))))[:3*SR]; s=np.abs(np.fft.rfft(z*np.hanning(len(z)))); f=np.arange(len(s))/3; m=(f>hz*.9)&(f<hz*1.1); return f[m][np.argmax(s[m])]
def main():
    start=rd('379386',.3,6.6); start/=np.abs(start).max()
    for name,ls in SETS.items():
        clips={}; note=[]
        for i,(rpm,main_,top) in enumerate(ls):
            hz=rpm/20; y,res=steady(main_,hz)
            if top:
                h,_=steady(top,hz); h=filt(h,hp(350,2)); h=np.tile(h,int(np.ceil(len(y)/len(h)))+1)[:len(y)]; y=y+h*(.45*np.sqrt(np.mean(y**2))/np.sqrt(np.mean(h**2)))
            y,c=loop(y,hz); y=y/np.sqrt(np.mean(y**2)); y=np.tanh(y*.3)*10**(i*1.5/20); clips[f'Load_{rpm}']=y
            clips[f'Coast_{rpm}']=y*.9 if i==0 else filt(np.tile(y,3),lp(700,1))[len(y):2*len(y)]*10**(-7/20)
            note.append(f'{rpm}: {len(y)/SR:.1f}s joint {c:.2f} note {peak(y,hz)*20:.0f} fit {res:.2f}Hz')
        idle=clips[f'Load_{ls[0][0]}']; s=start.copy(); n=len(s); u=np.clip((np.arange(n)/SR-1.6)/1.5,0,1); rm=np.sqrt(np.mean(s[SR//2:3*SR]**2)); s=s/rm*.36*(1-u); s+=np.tile(idle,n//len(idle)+1)[:n]*np.sin(u*np.pi/2)*1.1
        clips['Start']=np.tanh(s)*np.clip((n-np.arange(n))/SR/1.2,0,1)
        g=.89/max(np.abs(c).max() for c in clips.values())
        for k,c in clips.items(): wr(f'{OUT}/{name}/{k}.wav',c*g)
        # preview as the game mixes it: start, idle, five gears, foot off, idle
        R=[];L=[]
        def add(s,a,b,la,lb): u=np.linspace(0,1,int(SR*s)); R.append(a+(b-a)*u); L.append(la+(lb-la)*u)
        id_=ls[0][0]; up={'volvo_d8k':1800,'tata_697':2150,'leyland_h6':1950,'midi_4cyl':2000}[name]; add(6.3,id_,id_,.2,.2); add(1.5,id_,id_,.2,.2); add(.8,id_,id_+300,.2,1); r=id_+300
        for j,q in enumerate((.57,.62,.70,.76)): add(2+.9*j,r,up,1,1); r=up*q; add(.5,up,r,.05,.3)
        add(4,r,up*.95,1,1); add(5,up*.95,900,0,0); add(1,900,id_,0,.2); add(2,id_,id_,.2,.2)
        R=np.concatenate(R);L=smooth(np.concatenate(L),.15); y=np.zeros(len(R)); refs=[q[0] for q in ls]
        for i,ref in enumerate(refs):
            w=np.interp(R,refs,np.eye(4)[i]); pos=np.cumsum(np.clip(R/ref,.5,2))
            for k,a in(('Load',L),('Coast',1-L)): c=clips[f'{k}_{ref}']; y+=np.interp(pos%len(c),np.arange(len(c)),c)*np.sqrt(np.clip(w*a,0,1))*(.8+.2*L)
        eng=np.clip((np.arange(len(y))/SR-2.6)/2,0,1); y*=eng; y[:n]+=clips['Start']; wr(f'{OUT}/{name}_preview.wav',y*.89/np.abs(y).max())
        print(name,' | '.join(note))
main()
