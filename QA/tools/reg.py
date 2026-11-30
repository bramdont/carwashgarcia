# Uso: reg.py PRIMERA_CLAVE N  → registra en carga.tsv los N siguientes casos EP-13 pendientes con claves consecutivas
import json,sys
ps=[json.loads(l) for l in open('qality/payloads.jsonl') if '"EP-13"' in l]
hechos={l.split('\t')[0] for l in open('qality/carga.tsv').read().splitlines()[1:]}
k=int(sys.argv[1]);n=int(sys.argv[2])
with open('qality/carga.tsv','a') as f:
    for p in [p for p in ps if p['id'] not in hechos][:n]:
        f.write(f"{p['id']}\tSCRUM-{k}\t{p['historia']}\tno\n"); print(p['id'],f'SCRUM-{k}'); k+=1
