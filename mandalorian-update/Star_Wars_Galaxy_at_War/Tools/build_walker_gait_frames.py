from PIL import Image
from pathlib import Path
import math, shutil

ROOT = Path(__file__).resolve().parents[1]
DROID = ROOT / 'Textures' / 'SWGAW' / 'Droids'
BACKUP = ROOT / 'VISUAL_BACKUPS_20261225' / 'walker_pre_independent_stride'
BACKUP.mkdir(parents=True, exist_ok=True)
# The existing directional base sprites are retained as the neutral pose.
# Each leg half is independently sheared around its hip anchor, producing
# alternating stride poses without changing the 256x256 canvas or body scale.
PHASES = [(0, 0), (1, -1), (-1, 1), (-0.5, 0.5)]
MAX_SHEAR = 7.0
for direction in ('south', 'north', 'east', 'west'):
    base_path = DROID / f'Walker_{direction}.png'
    base = Image.open(base_path).convert('RGBA')
    if base.size != (256, 256):
        raise SystemExit(f'{base_path}: expected 256x256, got {base.size}')
    # Keep the original gait assets before replacing them.
    for frame in range(4):
        old = DROID / f'Walker_{direction}_{frame}.png'
        if old.exists():
            shutil.copy2(old, BACKUP / old.name)
    shutil.copy2(base_path, BACKUP / base_path.name)

    for frame, (left_sign, right_sign) in enumerate(PHASES):
        canvas = base.copy()
        # Cut each leg-side from the neutral image below the hip line. The split
        # is directional but deliberately conservative to avoid touching torso.
        split = 128
        top = 112 if direction in ('south', 'east', 'west') else 108
        for side, sign in (('left', left_sign), ('right', right_sign)):
            x0, x1 = (38, split + 2) if side == 'left' else (split - 2, 218)
            region = Image.new('RGBA', base.size, (0, 0, 0, 0))
            crop = base.crop((x0, top, x1, 256))
            # Feathered vertical shear: hip stays fixed, foot moves most.
            w, h = crop.size
            shifted = Image.new('RGBA', crop.size, (0, 0, 0, 0))
            dx = int(round(sign * MAX_SHEAR))
            # Affine mapping maps destination y to source y and offsets x
            # progressively from the hip to the foot.
            shifted = crop.transform(
                (w, h), Image.Transform.AFFINE,
                (1, -dx / max(1, h), 0, 0, 1, 0),
                resample=Image.Resampling.BICUBIC
            )
            region.alpha_composite(shifted, (x0, top))
            # Erase the neutral leg region from canvas before compositing its pose.
            erase = Image.new('L', base.size, 0)
            from PIL import ImageDraw
            draw = ImageDraw.Draw(erase)
            draw.rectangle((x0, top, x1-1, 255), fill=255)
            # Preserve upper body by limiting erase to pixels belonging to lower body.
            alpha = base.getchannel('A')
            lower_alpha = Image.new('L', base.size, 0)
            lower_alpha.paste(alpha.crop((0, top, 256, 256)), (0, top))
            import PIL.ImageChops
            erase = PIL.ImageChops.multiply(erase, lower_alpha)
            canvas.putalpha(PIL.ImageChops.subtract(canvas.getchannel('A'), erase))
            canvas.alpha_composite(region)
        out = DROID / f'Walker_{direction}_{frame}.png'
        canvas.save(out)

print('Generated 16 articulated stride frames (4 directions x 4 poses).')
