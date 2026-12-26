"""Offline save schema compatibility relative to the preceding distributed archive."""
import sys, re, hashlib, zipfile, xml.etree.ElementTree as ET
from pathlib import Path
from collections import Counter
R=Path(__file__).resolve().parents[1]
z=zipfile.ZipFile(sys.argv[1])
prefix=z.namelist()[0].split('/')[0]+'/'
old={n[len(prefix):]:n for n in z.namelist() if n.startswith(prefix) and not n.endswith('/')}
def previous(p):return z.read(old[p])
def current(p):return (R/p).read_bytes()
N=0
def check(ok,why):
 global N
 N+=1
 if not ok: raise AssertionError(why)
def defs(files,read):
 out={}
 for f in files:
  if re.match(r'^(?:Defs/|Biotech/Defs/).*\.xml$',f):
   for n in ET.fromstring(read(f)):
    name=n.findtext('defName')
    if name:out[name]=n
 return out
a=defs(old,previous);b=defs([p.relative_to(R).as_posix() for p in R.rglob('*.xml')],current)
for k,n in a.items():
 check(k in b,k+' missing')
 for field in ('thingClass','race','hediffClass','driverClass','workerClass','comps'):
  x=n.find(field);y=b[k].find(field)
  check((x is None and y is None) or (x is not None and y is not None and ET.tostring(x).strip()==ET.tostring(y).strip()),k+' changed '+field)
 check(n.tag==b[k].tag and n.get('ParentName')==b[k].get('ParentName'),k+' changed kind or parent')
 if n.find('skyfaller') is not None:
  def canon(e):return (e.tag,tuple(sorted(e.attrib.items())),(e.text or '').strip(),tuple(canon(c) for c in e))
  check(canon(n)==canon(b[k]),'Old arrival changed '+k)
# This release makes no visual or audio edits. Prior assets must remain byte-identical.
for f in old:
 if f.startswith(('Textures/','Sounds/')):
  check((R/f).is_file() and hashlib.sha256(previous(f)).digest()==hashlib.sha256(current(f)).digest(),'Existing asset changed: '+f)
check(ET.fromstring(previous('About/About.xml')).findtext('packageId')==ET.fromstring(current('About/About.xml')).findtext('packageId'),'Package ID changed')
check(previous('LoadFolders.xml')==current('LoadFolders.xml'),'Load folders changed')
def keys(text):
 return Counter(re.sub(r'\s+','',m) for m in re.findall(r'Scribe_\w+\.Look\(.*?\);',text,re.S))
new_keys=Counter()
for f in old:
 if f.startswith('Source/') and f.endswith('.cs'):
  akeys=keys(previous(f).decode('utf-8-sig'));bkeys=keys(current(f).decode('utf-8-sig'))
  check(not (akeys-bkeys),'Removed/changed serialization: '+f+str(akeys-bkeys))
  new_keys.update(bkeys-akeys)
allowed_new=Counter({'Scribe_Values.Look(refnextMandalorianBoost,"swNextMandalorianBoost",0);':1,'Scribe_Values.Look(refnextMandalorianPulse,"swNextMandalorianPulse",0);':1})
check(not (new_keys-allowed_new),'Unexpected new Scribe fields '+str(new_keys-allowed_new))
for enum in ('PathSide','AbilityId','DroidRole','ForceDiscipline','ForceTrialType'):
 pattern=r'public enum '+enum+r'\s*\{[^}]*\}'
 check(re.search(pattern,previous('Source/Rules.cs').decode()).group()==re.search(pattern,current('Source/Rules.cs').decode()).group(),'Saved enum changed '+enum)
check(previous('Source/Heroes.cs')==current('Source/Heroes.cs'),'Hero catalog order/values changed')
print('PASS:',N,'save schema and prior asset checks.')
print('All',len(a),'prior Def IDs retained;',len(b)-len(a),'new Defs.')
print('The two new independent cooldown fields default to zero on old saves. No engine save/load exercised.')
