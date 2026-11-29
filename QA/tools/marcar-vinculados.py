# Uso: python3 marcar-vinculados.py DESDE HASTA  → marca vinculado=si en qality/carga.tsv para SCRUM-DESDE..SCRUM-HASTA
import sys,os
p=os.path.join(os.path.dirname(__file__),'..','qality','carga.tsv')
a,b=int(sys.argv[1]),int(sys.argv[2]); hechos={f'SCRUM-{n}' for n in range(a,b+1)}
out=[]
for l in open(p).read().splitlines():
    c=l.split('\t')
    if len(c)==4 and c[1] in hechos: c[3]='si'
    out.append('\t'.join(c))
open(p,'w').write('\n'.join(out)+'\n')
print(sum(1 for l in out if l.endswith('\tno')),'pendientes de enlazar')
