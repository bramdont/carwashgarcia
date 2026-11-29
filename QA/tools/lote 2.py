# Uso: python3 lote.py N  → imprime los N siguientes payloads aún no cargados (según qality/carga.tsv)
import json,sys,os
base=os.path.join(os.path.dirname(__file__),'..','qality')
hechos={l.split('\t')[0] for l in open(os.path.join(base,'carga.tsv')).read().splitlines()[1:]}
n=int(sys.argv[1]); k=0
for l in open(os.path.join(base,'payloads.jsonl')):
    p=json.loads(l)
    if p['id'] in hechos: continue
    print('=====',p['id'],'|',p['epica'],'|',json.dumps(p['labels'],ensure_ascii=False))
    print('S:',p['summary']); print(p['description']); k+=1
    if k==n: break
print('pendientes:',sum(1 for l in open(os.path.join(base,'payloads.jsonl')) if json.loads(l)['id'] not in hechos))
