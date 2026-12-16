"""Local-only A1 issue ledger. No network, identity or Git hosting client."""
from pathlib import Path
import argparse,csv,datetime,json,re,sqlite3,sys,tempfile
def db(path):
    path=Path(path)
    path.parent.mkdir(exist_ok=True,parents=True)
    c=sqlite3.connect(path)
    c.executescript("""
      CREATE TABLE IF NOT EXISTS issues(id TEXT PRIMARY KEY, revision INTEGER NOT NULL, data TEXT NOT NULL);
      CREATE TABLE IF NOT EXISTS audit(id TEXT, revision INTEGER, data TEXT, PRIMARY KEY(id,revision));
    """)
    return c
def records(c):
    return [json.loads(x[0]) for x in c.execute('select data from issues order by id')]
def stats(c):
    items=records(c)
    return {'total':len(items),'verified':sum(x['stateLocal']=='已验证' for x in items),
            'blocked':sum(x['stateLocal']=='阻塞' for x in items),
            'unmapped':sum(x['syncStatus']=='未映射' for x in items)}
def store(c,key,revision,state,reason,title='',req='',severity='',evidence=''):
    if not re.fullmatch(r'(WORK|DEF)-[A-Z0-9-]{1,40}',key) or not reason.strip():raise ValueError('id or reason')
    if state not in ['待处理','进行中','阻塞','待验证','已验证','已取消','已关闭']:raise ValueError('state')
    stamp=datetime.datetime.now().astimezone().isoformat()
    with c:
        c.execute('begin immediate')
        row=c.execute('select data from issues where id=?',(key,)).fetchone()
        if row:x=json.loads(row[0])
        else:
            ids=sorted(set(req.split(',')))
            defect=key.startswith('DEF-')
            if not title.strip() or not all(re.fullmatch(r'R(0[1-9]|[1-6][0-9]|70)',v) for v in ids):raise ValueError('title and R01..R70')
            if defect and severity not in ['S1','S2','S3','S4']:raise ValueError('severity')
            x=dict(localId=key,kind='defect' if defect else 'work',title=title,relatedReqIds=ids,
                   relatedCaseIds=['T'+r[1:] for r in ids],stateLocal='待处理',severity=severity,foundIn='0.8.4',
                   targetMilestone='MIL-0.8.4-A1',createdAt=stamp,revision=0,syncStatus='未映射',syncGeneration=0,
                   idempotencyMarker='VoxMorph/'+key,reopenCount=0)
        if x['revision']!=revision:raise ValueError('revision conflict')
        if state in ('已验证','已关闭') and not evidence:raise ValueError('evidence required')
        if x['stateLocal'] in ('已验证','已关闭') and state in ('待处理','进行中','阻塞'):x['reopenCount']+=1
        x.update(revision=revision+1,stateLocal=state,updatedAt=stamp,reason=reason,evidence=evidence)
        values=(key,revision+1,json.dumps(x,ensure_ascii=False))
        c.execute('insert or replace into issues values(?,?,?)',values)
        c.execute('insert into audit values(?,?,?)',values)
        return x
def test():
    with tempfile.TemporaryDirectory() as folder:
        c=db(Path(folder)/'test.db')
        store(c,'DEF-0001',0,'进行中','fixture','test','R04,R59','S2')
        store(c,'DEF-0001',1,'已验证','fixture',evidence='synthetic')
        assert stats(c)['verified']==1
        x=store(c,'DEF-0001',2,'阻塞','regression')
        assert x['reopenCount']==1 and stats(c)==dict(total=1,verified=0,blocked=1,unmapped=1)
        try:store(c,'DEF-0001',1,'进行中','stale')
        except ValueError:pass
        else:raise RuntimeError('stale write')
        assert c.execute('select count(*) from audit').fetchone()[0]==3
        c.close();print('PASS local defect reopen, revision conflict, audit and statistics')
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('cmd',choices=['test','list','write','history','summary'])
    p.add_argument('--db',default='build/issues084.sqlite')
    for k in ['id','state','title','req','severity','reason','evidence']:p.add_argument('--'+k,default='')
    p.add_argument('--revision',type=int,default=0)
    a=p.parse_args()
    if a.cmd=='test':test();sys.exit()
    c=db(a.db)
    if a.cmd=='write':out=store(c,a.id,a.revision,a.state,a.reason,a.title,a.req,a.severity,a.evidence)
    elif a.cmd=='history':out=[json.loads(x[0]) for x in c.execute('select data from audit where id=? order by revision',(a.id,))]
    elif a.cmd=='list':out=records(c)
    else:out=stats(c)
    print(json.dumps(out,ensure_ascii=False,indent=2))
