# Uso: python3 registrar.py CP-ID=SCRUM-N ...  → añade a qality/carga.tsv (vinculado=no)
import json,sys,os
base=os.path.join(os.path.dirname(__file__),'..','qality')
hist={json.loads(l)['id']:json.loads(l)['historia'] for l in open(os.path.join(base,'payloads.jsonl'))}
with open(os.path.join(base,'carga.tsv'),'a') as f:
    for a in sys.argv[1:]:
        cp,k=a.split('='); f.write(f'{cp}\t{k}\t{hist[cp]}\tno\n')
print(sum(1 for _ in open(os.path.join(base,'carga.tsv')))-1,'registrados')
