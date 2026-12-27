"""Formula of the game: class + armor + tier curves through tiers 0, 5 and 10 that never go down. Judged on the exams, which are never fitted."""
import os
os.environ.setdefault('OPENBLAS_NUM_THREADS','1')
import json,math,sys,numpy as np
from scipy.optimize import least_squares
from concurrent.futures import ProcessPoolExecutor
import settings as D,launch_fit as L,teams as T,survey as V,team_fit as F,exam2 as E2
C=V.CLASSES;NC=len(C);H=os.path.join(D.RESULTS,'')
def steps(t):return np.minimum(t,.5)*2,np.maximum(t-.5,0)*2
def logs(p,D,team):
    b=p[2:2+NC];a=np.exp(p[2+NC]);q=np.exp(p[3+NC:3+5*NC]).reshape(4,NC);d=p[3+5*NC:3+6*NC];c=D[...,1].astype(int);m1,m2=steps(D[...,3]);s1,s2=steps(D[...,4])
    return b[c]+a*D[...,2]+q[0][c]*m1+q[1][c]*m2+q[2][c]*s1+q[3][c]*s2+(0 if team else d[c])
def pred(p,D,team):
    f=(D[...,0]*np.exp(logs(p,D,team))).sum(2);return np.tanh(math.exp(p[0] if team else p[1])*np.log(f[:,0]/f[:,1]))
def fit(DS,yS,DT,yT,w=1.3,pl=.1,pd=.6):
    p0=np.r_[.5,.35,np.zeros(NC),math.log(.15),np.full(4*NC,math.log(.06)),np.zeros(NC)];pull=np.r_[0,0,np.full(NC,.1),0,np.full(4*NC,pl),np.full(NC,pd)]
    lo=np.r_[-3,-3,np.full(NC,-3.),-6,np.full(4*NC,-7.),np.full(NC,-2.)];hi=np.r_[2,2,np.full(NC,3.),0,np.full(4*NC,.5),np.full(NC,2.)]
    return least_squares(lambda p:np.r_[pred(p,DS,0)-yS,w*(pred(p,DT,1)-yT),pull*(p-p0)],p0,bounds=(lo,hi),max_nfev=60).x
rd=lambda f:[json.loads(l) for l in open(H+f)]
def load():
    RS=[r for r in V.load() if r['fps']>=18];return L.pack(RS,0)+L.pack([r for r in T.load() if r['fps']>=18],1),{n:L.pack(rd(n+'.jsonl'),1) for n in('exam3','exam4')}
def job(a):
    S,X=load();p=fit(*S,*a);o=[]
    for n,(D,y) in X.items():
        q=pred(p,D,1);k=~(D[...,1]==C.index('lancer')).any((1,2));o+=[np.sqrt(((q-y)**2).mean()),np.corrcoef(q,y)[0,1],np.sqrt(((q-y)[k]**2).mean()),np.corrcoef(q[k],y[k])[0,1]]
    return a,o
if __name__=='__main__':
    print('                      exam3 all        exam3 foot       exam4 all        exam4 foot')
    with ProcessPoolExecutor(8) as ex:
        for a,o in ex.map(job,[(1.3,.1,.6),(1.3,.03,.6),(1.3,.3,.6),(3,.1,.6),(1.3,.1,.2),(1.3,.1,2.),(3,.03,2.)]):print(f'{str(a):20s}','  '.join(f'{o[i]:.3f} ({o[i+1]:.2f})  ' for i in(0,2,4,6)))
    # Reference: the strengths of exam3.
    F.setup();TR=[r for r in T.load() if r['fps']>=18];D,y=F.data(TR);p=F.fit(D,y,'class');o=[]
    for n in('exam3','exam4'):
        R=rd(n+'.jsonl');DE,ye=F.data(R);q=F.predict(p,DE,'class');k=np.array([not any(l['cls']=='lancer' for t in r['teams'] for l in t) for r in R]);o+=[np.sqrt(((q-ye)**2).mean()),np.corrcoef(q,ye)[0,1],np.sqrt(((q-ye)[k]**2).mean()),np.corrcoef(q[k],ye[k])[0,1]]
    print(f'{"passed exam3":20s}','  '.join(f'{o[i]:.3f} ({o[i+1]:.2f})  ' for i in(0,2,4,6)))
