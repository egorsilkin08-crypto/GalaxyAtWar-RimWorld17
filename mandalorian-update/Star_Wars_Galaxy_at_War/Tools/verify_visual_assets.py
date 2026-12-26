"""Static visual asset audit for Galaxy at War. Does not replace an in-game render test."""
from pathlib import Path
from PIL import Image, ImageChops
import hashlib, json

ROOT = Path(__file__).resolve().parent.parent
TEX = ROOT / 'Textures'
errors, warnings, checks = [], [], 0

def check(ok, message, warning=False):
    global checks
    checks += 1
    if not ok:
        (warnings if warning else errors).append(message)

# Walker animation: every direction must provide four readable RGBA frames.
walker_dir = TEX / 'SWGAW' / 'Droids'
for direction in ('south', 'north', 'east', 'west'):
    frames = []
    for frame in range(8):
        path = walker_dir / f'Walker_{direction}_{frame}.png'
        check(path.is_file(), f'Missing walker frame: {path.name}')
        if not path.is_file():
            continue
        with Image.open(path) as im:
            im.load()
            check(im.mode == 'RGBA', f'{path.name}: expected RGBA, got {im.mode}')
            check(im.size == (256, 256), f'{path.name}: expected 256x256, got {im.size}')
            alpha = im.getchannel('A')
            bbox = alpha.getbbox()
            check(bbox is not None, f'{path.name}: fully transparent frame')
            if bbox:
                l, t, r, b = bbox
                check(l >= 2 and t >= 2 and r <= 254 and b <= 254,
                      f'{path.name}: sprite touches/crosses canvas edge', warning=True)
            frames.append(im.copy())
    if len(frames) == 8:
        unique = {hashlib.sha256(im.tobytes()).hexdigest() for im in frames}
        check(len(unique) == 8, f'{direction}: animation contains duplicate frames')
        for i in range(7):
            diff = ImageChops.difference(frames[i], frames[i+1]).convert('RGB')
            changed = sum(1 for px in diff.getdata() if max(px) > 10)
            check(changed >= 30, f'{direction}: frames {i}/{i+1} differ too little ({changed} pixels)', warning=True)

# Trooper apparel: directional body variants and helmet directions must exist.
app = TEX / 'SWGAW' / 'Apparel'
for armor in ('TrooperLineArmor', 'TrooperScoutArmor', 'TrooperHeavyArmor'):
    for body in ('Male', 'Female', 'Thin', 'Hulk', 'Fat', 'Child', 'Baby'):
        for direction in ('south', 'north', 'east', 'west'):
            p = app / f'{armor}_{body}_{direction}.png'
            check(p.is_file(), f'Missing trooper body texture: {p.name}')
            if p.is_file():
                with Image.open(p) as im:
                    im.load()
                    check(im.mode in ('RGBA', 'RGB'), f'{p.name}: unsupported mode {im.mode}')
                    check(im.width >= 64 and im.height >= 64, f'{p.name}: suspiciously small texture')
for helmet in ('TrooperLineHelmet', 'TrooperScoutHelmet', 'TrooperHeavyHelmet', 'TrooperOfficerHelmet'):
    for direction in ('south', 'north', 'east', 'west'):
        p = app / f'{helmet}_{direction}.png'
        check(p.is_file(), f'Missing helmet direction: {p.name}')

report = {
    'checks': checks,
    'errors': errors,
    'warnings': warnings,
    'walker_frames': 32,
    'trooper_armor_sets': 3,
    'trooper_body_variants_per_set': 7,
    'directions': 4,
    'runtime_test': 'NOT PERFORMED; static file audit only'
}
out = ROOT / 'VISUAL_ASSET_QA_REPORT.json'
out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(report, ensure_ascii=False, indent=2))
raise SystemExit(1 if errors else 0)
