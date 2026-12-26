"""Static coverage audit for the ten bespoke Mandalorian armor colorways."""
from pathlib import Path
import xml.etree.ElementTree as ET
ROOT = Path(__file__).resolve().parents[1]
APPAREL = ROOT / 'Textures' / 'SWGAW' / 'Apparel'
COLORS = ('Red', 'Blue', 'Green', 'Yellow', 'White', 'Purple', 'Copper', 'Sand', 'Burgundy', 'Graphite')
BODIES = ('Male', 'Female', 'Hulk', 'Fat', 'Thin', 'Child', 'Baby')
DIRECTIONS = ('north', 'south', 'east', 'west')
armor = ET.parse(ROOT / 'Defs' / 'GalacticMandalorianArmor.xml').getroot()
things = {x.findtext('defName'): x for x in armor.findall('ThingDef')}
errors = []
for color in COLORS:
    armor_id = f'SW_MandalorianArmor_Clan{color}'
    helmet_id = f'SW_MandalorianHelmet_Clan{color}'
    for def_id, tex in ((armor_id, f'Clan{color}'), (helmet_id, f'Clan{color}Helmet')):
        node = things.get(def_id)
        if node is None:
            errors.append(f'Missing Def {def_id}')
        else:
            gd = node.find('graphicData/texPath')
            wg = node.find('apparel/wornGraphicPath')
            if gd is None or gd.text != f'SWGAW/Apparel/{tex}': errors.append(f'{def_id}: graphicData path mismatch')
            if wg is None or wg.text != f'SWGAW/Apparel/{tex}': errors.append(f'{def_id}: wornGraphicPath mismatch')
    for body in BODIES:
        for direction in DIRECTIONS:
            path = APPAREL / f'Clan{color}_{body}_{direction}.png'
            if not path.is_file(): errors.append(f'Missing body sprite {path.name}')
    for direction in DIRECTIONS:
        path = APPAREL / f'Clan{color}Helmet_{direction}.png'
        if not path.is_file(): errors.append(f'Missing helmet sprite {path.name}')
print(f'Colorways: {len(COLORS)}; body sprites expected: {len(COLORS)*len(BODIES)*len(DIRECTIONS)}; helmet sprites expected: {len(COLORS)*len(DIRECTIONS)}')
print(f'Checks: {len(COLORS)*(2+len(BODIES)*len(DIRECTIONS)+len(DIRECTIONS))}; errors: {len(errors)}')
for error in errors: print('FAIL:', error)
raise SystemExit(bool(errors))
