"""Fits the formula of the game on single and team fights together: class + armor + tier of the main weapon + tier of the backup weapon, never decreasing."""
import os
os.environ.setdefault('OPENBLAS_NUM_THREADS','1')
import math, numpy as np
from scipy.optimize import least_squares
import teams as T, exam3 as X3, survey as V, survey_report as S
C=V.CLASSES; NC=len(C); SIDE=('bow','crossbow','pike')
def cap(l):
    a,g=S.parts(l); pts=sum(v for i in a for k,v in i['armor'].items() if k.endswith('Armor'))/100
    return C.index(l['cls']),pts,min(g['main']['tier'],10)/10,min(g['side']['tier'],10)/10 if 'side' in g and l['cls'] in SIDE else 0
def pack(R,team):
    D=np.zeros((len(R),2,4,5))
    for i,r in enumerate(R):
        for s in(0,1):
            for j,(l,n) in enumerate(zip(r['teams'][s],r['counts'][s]) if team else [((r['a'],r['b'])[s],(r['na'],r['nb'])[s])]):D[i,s,j]=(n,*cap(l))
    return D,np.array([r['margin'] for r in R])
def unpack(p,kind):
    base=p[2:2+NC];arm=math.exp(p[2+NC]);main=np.exp(p[3+NC:3+2*NC]) if kind!='class' else np.zeros(NC);side=np.exp(p[3+2*NC:3+3*NC]) if kind=='full' else np.zeros(NC);duel=p[3+3*NC:3+4*NC]
    return base,arm,main,side,duel
def logs(p,D,kind,team):
    b,a,m,s,d=unpack(p,kind);c=D[...,1].astype(int)
    return b[c]+a*D[...,2]+m[c]*D[...,3]+s[c]*D[...,4]+(0 if team else d[c])
def pred(p,D,kind,team):
    f=(D[...,0]*np.exp(logs(p,D,kind,team))).sum(2);return np.tanh(math.exp(p[0] if team else p[1])*np.log(f[:,0]/f[:,1]))
def fit(kind,DS,yS,DT,yT):
    n=3+4*NC;p0=np.r_[.4,.3,np.zeros(NC),math.log(.15),np.full(2*NC,math.log(.15)),np.zeros(NC)];pull=np.r_[0,0,np.full(NC,.3),0,np.full(2*NC,.3),np.full(NC,1.)]
    return least_squares(lambda p:np.r_[pred(p,DS,kind,0)-yS,1.3*(pred(p,DT,kind,1)-yT),pull*(p-p0)],p0,max_nfev=60).x
if __name__=='__main__':
    RS=[r for r in V.load() if r['fps']>=18];RT=[r for r in T.load() if r['fps']>=18]
    DS,yS=pack(RS,0);DT,yT=pack(RT,1);E3=X3.load();DE,yE=pack([dict(r,margin=r['margin']*(1 if r['first'] else 1)) for r in E3],1)
    print(len(RS),'single,',len(RT),'team,',len(E3),'exam fights')
    for kind in('class','main','full'):
        e=[];F=np.random.default_rng(0).permutation(len(yT))%8
        for f in range(8):p=fit(kind,DS,yS,DT[F!=f],yT[F!=f]);e+=list(pred(p,DT[F==f],kind,1)-yT[F==f])
        p=fit(kind,DS,yS,DT,yT);q=pred(p,DE,kind,1)
        print(f'{kind:6s} error: unseen team fights {np.sqrt(np.mean(np.square(e))):.3f} | exam fights {np.sqrt(np.mean((q-yE)**2)):.3f} winner {np.mean(q*yE>0):.0%}')
    p=fit('full',DS,yS,np.concatenate([DT,DE]),np.r_[yT,yE]);b,a,m,s,d=unpack(p,'full');z=b[C.index('twohanded')]
    print('armor per 100',round(a,3))
    for i,c in enumerate(C):print(f'{c:12s} base {b[i]-z:+.2f}  main tier 0->10 {m[i]:.2f}  backup tier 0->10 {s[i] if c in SIDE else 0:.2f}   strength at tier 3 / 9 with 100 armor: {math.exp(b[i]-z+a+m[i]*.3+(s[i]*.5 if c in SIDE else 0)):.2f} / {math.exp(b[i]-z+a+m[i]*.9+(s[i]*.5 if c in SIDE else 0)):.2f}')
