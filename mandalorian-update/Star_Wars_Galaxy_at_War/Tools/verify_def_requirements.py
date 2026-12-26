"""Optional read-only preflight against an installed RimWorld Data directory.
Does not launch the game, apply mod XML patches, or verify generated Defs.
Usage: python verify_def_requirements.py --data /path/to/RimWorld/Data [--biotech] [--ideology]
"""
from pathlib import Path
import argparse, csv, tempfile, xml.etree.ElementTree as ET

def audit(data, manifest, packs):
    found=set(); parents=set(); errors=[]; files=0
    for pack in packs:
        folder=data/pack/'Defs'
        if not folder.is_dir(): errors.append('Missing data directory: '+str(folder));continue
        for path in folder.rglob('*.xml'):
            try:
                root=ET.parse(path).getroot();files+=1
            except (OSError, ET.ParseError) as exc:
                errors.append(f'{path}: {exc}');continue
            if root.tag!='Defs':continue
            for node in root:
                gate=node.get('MayRequire','').lower().split(',')
                if any(x.strip().startswith('ludeon.rimworld.') and x.strip().split('.')[-1] not in {p.lower() for p in packs} for x in gate):continue
                if node.get('Name'):parents.add((node.tag,node.get('Name')))
                name=node.findtext('defName')
                if name:found.add((node.tag,name.strip()))
    missing=[]; checked=0
    for row in manifest:
        if row['Pack'] not in packs or row['Kind']=='custom':continue
        checked+=1
        if (row['Type'],row['Name']) not in (parents if row['Kind']=='parent' else found): missing.append(row)
    return files,checked,missing,errors

def self_test():
    with tempfile.TemporaryDirectory() as td:
        data=Path(td);core=data/'Core/Defs';core.mkdir(parents=True)
        (core/'sample.xml').write_text('<Defs><ThingDef Name="Parent" Abstract="True"/><ThingDef ParentName="Parent"><defName>Existing</defName></ThingDef><GeneDef MayRequire="Ludeon.Rimworld.Biotech"><defName>Gene</defName></GeneDef></Defs>')
        rows=[dict(Pack='Core',Type='ThingDef',Name='Existing',Kind='engine'),dict(Pack='Core',Type='ThingDef',Name='Parent',Kind='parent'),dict(Pack='Biotech',Type='GeneDef',Name='Gene',Kind='engine'),dict(Pack='Core',Type='ThingDef',Name='FakeCustom',Kind='custom')]
        f,c,m,e=audit(data,rows,['Core']);assert (f,c,m,e)==(1,2,[],[])
        bad=rows+[dict(Pack='Core',Type='ThingDef',Name='Missing',Kind='engine')]
        assert audit(data,bad,['Core'])[2][-1]['Name']=='Missing'
        b=data/'Biotech/Defs';b.mkdir(parents=True);(b/'optional.xml').write_text('<Defs><GeneDef><defName>Gene</defName></GeneDef></Defs>')
        assert audit(data,rows,['Core','Biotech'])[2:]==([],[])
        (core/'broken.xml').write_text('<Defs>');assert audit(data,rows,['Core'])[3]
    print('PASS: independent game-data scanner fixture tests (core, optional pack, missing Def, malformed XML).')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--data',type=Path);parser.add_argument('--biotech',action='store_true');parser.add_argument('--ideology',action='store_true');parser.add_argument('--self-test',action='store_true');args=parser.parse_args()
    if args.self_test:self_test();raise SystemExit(0)
    if args.data is None:parser.error('Provide the RimWorld/Data directory or --self-test.')
    packs=['Core']+(['Biotech'] if args.biotech else [])+(['Ideology'] if args.ideology else [])
    with Path(__file__).with_name('DefRequirements.tsv').open(encoding='utf-8') as f: manifest=list(csv.DictReader(f,delimiter='\t'))
    files,checked,missing,errors=audit(args.data,manifest,packs)
    print(f'XML files: {files}; checked external IDs/parents: {checked}; unresolved: {len(missing)}; read errors: {len(errors)}')
    for row in missing:print('UNRESOLVED:',row['Pack'],row['Type'],row['Name'],row['Kind'])
    for error in errors:print('ERROR:',error)
    print('This scan checks raw game XML only. Game-generated defs and XML patches may change results; use in-game diagnostics to resolve actual runtime Defs.')
    raise SystemExit(bool(missing or errors))
