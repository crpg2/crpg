"""Fits the formula on all fights and writes it to constants.json (game), and to the mock of the web UI if it has the formula."""
import math,os,re,numpy as np,settings as D,launch_fit as L,launch_fit3 as F3
C=F3.C;NC=F3.NC;R=D.REPO+'/'
N={'onehanded':'OneHanded','shield':'Shield','twohanded':'TwoHanded','polearm':'Polearm','spear':'Spear','spearshield':'SpearShield','pike':'Pike','bow':'Bow','crossbow':'Crossbow','throwing':'Throwing'}
(DS,yS,DT,yT),X=F3.load()
DT=np.concatenate([DT]+[x[0] for x in X.values()]);yT=np.concatenate([yT]+[x[1] for x in X.values()])
p=F3.fit(DS,yS,DT,yT);b=p[2:2+NC];a=math.exp(p[2+NC]);q=np.exp(p[3+NC:3+5*NC]).reshape(4,NC);z=b[C.index('twohanded')]
S={}
for k,n in N.items():
    i=C.index(k);s=k in L.SIDE;S[n]=[round(float(v),2)+0. for v in(b[i]-z,q[0][i],q[0][i]+q[1][i],q[2][i] if s else 0,q[2][i]+q[3][i] if s else 0)]
print(len(yS),'single and',len(yT),'team fights; armor per point',round(a/100,5));[print(f'  {k:12s}',v) for k,v in S.items()]
body=lambda ind:',\n'.join(f'{ind}"{k}": [ {", ".join(f"{x:.2f}" for x in v)} ]' for k,v in S.items())
def put(path):
    r=open(path,encoding='utf8',newline='').read();nl='\r\n' if '\r\n' in r else '\n';t=r.replace('\r\n','\n')
    t,n1=re.subn(r'("captainBotStrengthPerArmor": )[\d.]+',lambda m:m[1]+str(round(a/100,4)),t);t,n2=re.subn(r'("captainBotStrengthByFightingStyle": \{[^\n]*\n)[^}]*\}',lambda m:m[1]+body('    ')+'\n  }',t);assert n1==n2==1
    open(path,'w',encoding='utf8',newline='').write(t.replace('\n',nl))
put(R+'data/constants.json');MOCK=R+'src/WebUI/mocks/constants.json'
if 'captainBotStrength' in open(MOCK,encoding='utf8').read():put(MOCK)
