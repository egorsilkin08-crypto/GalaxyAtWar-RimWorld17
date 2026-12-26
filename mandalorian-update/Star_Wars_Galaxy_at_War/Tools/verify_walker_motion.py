"""Static AT-ST walk-cycle audit. Does not claim to validate in-game animation."""
from pathlib import Path
from PIL import Image, ImageChops
import hashlib, json
import numpy as np
from scipy import ndimage
root = Path(__file__).resolve().parent.parent
folder = root / 'Textures' / 'SWGAW' / 'Droids'
errors, warnings, checks = [], [], 0
frames_by_direction = {}
for direction in ('north', 'east', 'south', 'west'):
    frames = []
    for index in range(8):
        path = folder / f'Walker_{direction}_{index}.png'
        checks += 1
        if not path.is_file():
            errors.append(f'Missing {path.name}')
            continue
        with Image.open(path) as im:
            im.load()
            checks += 3
            if im.mode != 'RGBA': errors.append(f'{path.name}: mode {im.mode}, expected RGBA')
            if im.size != (256, 256): errors.append(f'{path.name}: size {im.size}, expected 256x256')
            if im.getchannel('A').getbbox() is None: errors.append(f'{path.name}: empty frame')
            # Detect detached lower-leg debris that appears as floating shards.
            alpha = np.array(im.getchannel('A')) > 0
            labels, nlabels = ndimage.label(alpha, structure=np.ones((3, 3), dtype=np.uint8))
            if nlabels > 1:
                sizes = np.bincount(labels.ravel())
                largest = int(np.argmax(sizes[1:]) + 1)
                for component in range(1, nlabels + 1):
                    if component == largest:
                        continue
                    ys, xs = np.where(labels == component)
                    if len(ys) >= 12 and float(ys.mean()) >= 145:
                        errors.append(f'{path.name}: detached lower-leg fragment ({len(ys)} px)')
            frames.append(im.copy())
    frames_by_direction[direction] = len(frames)
    if len(frames) == 8:
        checks += 4
        hashes = [hashlib.sha256(im.tobytes()).hexdigest() for im in frames]
        if len(set(hashes)) != 8: errors.append(f'{direction}: duplicate frames')
        for i in range(7):
            diff = ImageChops.difference(frames[i], frames[i+1]).convert('RGB')
            changed = sum(1 for px in diff.getdata() if max(px) > 10)
            if changed < 30: errors.append(f'{direction}: frames {i}/{i+1} effectively identical ({changed} pixels)')
            elif changed < 500: warnings.append(f'{direction}: frames {i}/{i+1} have only {changed} changed pixels')
# Static configuration checks.
xml = root / 'Defs' / 'GalacticMobileDroids.xml'
text = xml.read_text(encoding='utf-8')
checks += 3
if '<size>(2,2)</size>' not in text: errors.append('Walker footprint is not 2x2')
if '<drawSize>(2.8,2.8)</drawSize>' not in text: errors.append('Walker draw size is not 2.8x2.8')
if 'SWGalactic.Graphic_Multi_AnimatedWalker' not in text: errors.append('Animated graphic class not referenced')
code = root / 'Source' / 'WalkerAnimation.cs'
checks += 2
if not code.is_file(): errors.append('WalkerAnimation.cs missing')
else:
    src = code.read_text(encoding='utf-8')
    if 'pawn.pather.Moving' not in src: errors.append('Movement state is not checked')
    if 'cycleLength = 14' not in src or 'cycleLength - gaitStep' not in src: errors.append('Eight-pose ping-pong gait is not configured')
    if 'frameInterval = 4' not in src: errors.append('Walker frame interval is not configured')
report = {
    'checks': checks,
    'errors': errors,
    'warnings': warnings,
    'frames_by_direction': frames_by_direction,
    'total_frames_expected': 32,
    'footprint': '2x2',
    'draw_size': '2.8x2.8',
    'runtime_animation_test': 'NOT PERFORMED',
    'animation_sequence': [0, 1, 2, 3, 4, 5, 6, 7, 6, 5, 4, 3, 2, 1],
    'frame_interval_ticks': 4,
    'gait_articulation_note': 'Sprite-based full-frame gait only; independent anatomical leg articulation is not implemented. Runtime test in RimWorld is not performed.'
}
(root / 'WALKER_MOTION_QA_REPORT.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(report, ensure_ascii=False, indent=2))
raise SystemExit(1 if errors else 0)
