import json,glob,os,sys,math,collections
def load(d):
    r={}
    for f in glob.glob(os.path.join(d,'*-report-full.json')):
        for b in json.load(open(f))['Benchmarks']:
            st=b.get('Statistics')
            if not st: continue
            r[b['FullName'].replace('PlainBytes.LiteDB.Benchmarks.Benchmarks.','')]=(st['Mean'], b['Memory']['BytesAllocatedPerOperation'])
    return r
a=load(sys.argv[1]); b=load(sys.argv[2])
keys=[k for k in a if k in b]
print(f"matched {len(keys)} (before {len(a)}, after {len(b)})")
groups=collections.defaultdict(list)
for k in keys:
    (t0,m0),(t1,m1)=a[k],b[k]
    cls=k.split('(')[0].rsplit('.',1)[0]; meth=k.split('(')[0].rsplit('.',1)[1]
    groups[cls+'.'+meth].append((t1/t0, (m1/m0) if m0 else 1.0))
def gm(xs): return math.exp(sum(math.log(x) for x in xs)/len(xs))
print(f"{'benchmark (geomean over params)':62} {'n':>3} {'Δtime':>7} {'min':>6} {'max':>6} {'Δalloc':>7}")
allt=[];allm=[]
for g in sorted(groups):
    v=groups[g]; ts=[x[0] for x in v]; ms=[x[1] for x in v]; allt+=ts; allm+=ms
    print(f"{g[:62]:62} {len(v):3} {100*(gm(ts)-1):+6.0f}% {100*(min(ts)-1):+5.0f}% {100*(max(ts)-1):+5.0f}% {100*(gm(ms)-1):+6.0f}%")
print(f"{'OVERALL':62} {len(allt):3} {100*(gm(allt)-1):+6.0f}%               {100*(gm(allm)-1):+6.0f}%")
