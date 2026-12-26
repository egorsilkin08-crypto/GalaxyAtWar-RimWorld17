"""Static checks for the Imperial reprisal feature; not a RimWorld runtime test."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parent.parent
checks = 0
errors = []
def check(ok, message):
    global checks
    checks += 1
    if not ok:
        errors.append(message)

factions = ET.parse(root / 'Defs/GalacticFactions.xml').getroot()
by_id = {n.findtext('defName'): n for n in factions if n.find('defName') is not None}
empire = by_id.get('SW_FactionDominion')
check(empire is not None, 'Empire faction def missing')
if empire is not None:
    check(empire.findtext('naturalEnemy') == 'false', 'Empire must start diplomatically non-hostile')
    curve = empire.find('raidCommonalityFromPointsCurve/points')
    check(curve is not None and all(float(li.text.split(',')[1].rstrip(')')) == 0 for li in curve), 'Vanilla random Empire raids must be disabled')
    combat = next((x for x in empire.findall('pawnGroupMakers/li') if x.findtext('kindDef') == 'Combat'), None)
    check(combat is not None, 'Empire combat pawn group missing')
    if combat is not None:
        options = combat.find('options')
        troopers = sum(int(options.findtext(x, '0')) for x in ('SW_TrooperLine','SW_TrooperScout','SW_TrooperHeavy','SW_TrooperOfficer'))
        check(troopers > int(options.findtext('SW_SoldierDominion','0')) + int(options.findtext('Villager','0')), 'Stormtroopers should dominate Imperial combat groups')

expected = {'SW_FactionDominion':'Галактическая Империя','SW_FactionAlliance':'Альянс повстанцев','SW_FactionSyndicate':'Картель Хаттов'}
for key, label in expected.items():
    check(key in by_id, 'Faction missing: '+key)
    if key in by_id: check(by_id[key].findtext('label') == label, 'Faction label mismatch: '+key)

campaign = (root/'Source/Campaign.cs').read_text(encoding='utf-8')
for token in ('SW_FactionDominion','PlayerGoodwill > -50','Rand.RangeInclusive(18, 24)','Rand.RangeInclusive(30, 45)', 'FreeColonistsCount < 3','IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)','swNextImperialRaid'):
    check(token in campaign, 'Missing raid safeguard/trigger: '+token)
for points in ('300f','480f','700f','900f'):
    check(points in campaign, 'Missing research-era points cap '+points)

armor = ET.parse(root/'Defs/GalacticArmor.xml').getroot()
field = next((x for x in armor if x.findtext('defName') == 'SW_FieldArmor'), None)
check(field is not None, 'Field armor missing')
if field is not None:
    stats = field.find('statBases')
    check(float(stats.findtext('ArmorRating_Sharp')) == .86, 'Field armor sharp rating')
    check(float(stats.findtext('ArmorRating_Blunt')) == .56, 'Field armor blunt rating')
    check(float(stats.findtext('ArmorRating_Heat')) == .38, 'Field armor heat rating')
    check(float(field.findtext('equippedStatOffsets/MoveSpeed')) == -.18, 'Field armor movement penalty')

for path in root.rglob('*.xml'):
    try: ET.parse(path)
    except Exception as exc: errors.append(f'{path}: {exc}')
print(f'Imperial raid static checks: {checks} checks, {len(errors)} errors')
for error in errors: print('ERROR:', error)
raise SystemExit(1 if errors else 0)
