import json,sys
ps=[json.loads(l) for l in open('qality/payloads.jsonl') if '"EP-13"' in l]
hechos={l.split('\t')[0] for l in open('qality/carga.tsv').read().splitlines()[1:]}
n=int(sys.argv[1]);k=0
for p in ps:
    if p['id'] in hechos: continue
    head,code=p['description'].split('\n\n',1)
    d={"projectKey":"SCRUM","issueType":"QAlity Test","parent":"SCRUM-699","priority":"Medium","assignee":"70121:442d8bfd-1bb4-48a9-ae1c-48282670200b","summary":p['summary'],"labels":p['labels'],"description":head.replace('\n','\n\n')+'\n\n'+code}
    print(p['id'],p['historia']); print(json.dumps(d,ensure_ascii=False)); k+=1
    if k==n: break
