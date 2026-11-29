# Uso: python3 editar-casos.py DELTA.json DESDE N  → imprime los inputs de editJiraIssue (summary + description) de los casos cambiados
import json,sys,os
base=os.path.join(os.path.dirname(__file__),'..','qality')
delta=json.load(open(sys.argv[1]))['cambiados']; a=int(sys.argv[2]); n=int(sys.argv[3])
claves={l.split('\t')[0]:l.split('\t')[1] for l in open(os.path.join(base,'carga.tsv')).read().splitlines()[1:]}
ps={json.loads(l)['id']:json.loads(l) for l in open(os.path.join(base,'payloads.jsonl'))}
for cid in delta[a:a+n]:
    p=ps[cid]; head,code=p['description'].split('\n\n',1)
    print(cid, claves[cid]); print(json.dumps({"issueIdOrKey":claves[cid],"fields":{"summary":p['summary'],"description":head.replace('\n','\n\n')+'\n\n'+code}},ensure_ascii=False))
