#!/usr/bin/env python3
"""Croc sprite pipeline: AI-generated frames on a magenta chroma key -> keyed,
aligned animation cells -> a packed RGBA atlas blob (SWSP1) loaded by
Swompi.Core.CrocSprites.

    python3 Tools/Sprites/build_sprites.py

Inputs  Tools/Sprites/raw/<frame>.png   (generated frames on a #FF00FF key, 1098x976)
        Tools/Sprites/frames/<name>.png (used instead of raw/ when raw/ is absent)
Writes  Tools/Sprites/frames/<name>.png   keyed, aligned frames (all the same size, 192 px tall)
        Assets/Resources/Sprites/croc.bytes   atlas blob for the game (deflated RGBA)
        Docs/sprites/croc_sheet.png           labelled contact sheet for humans

Blob layout (little endian):
  'S','W','S','P','1'  version i32 (=1)  count i32
  per frame:  u16 nameLen, utf8 name, i32 x, y, w, h   (rect inside the atlas)
  i32 atlasW, i32 atlasH, i32 rawBytes, i32 packedBytes
  packedBytes bytes of raw deflate (zlib wbits=-15) holding atlasW*atlasH*4 RGBA bytes
  (straight alpha, row 0 = top).  packedBytes == 0 means the RGBA data follows raw.

The frame order below is mirrored by the constants in CrocSprites.cs.
"""
import os, struct, sys, zlib
from PIL import Image, ImageDraw
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
RAW = os.path.join(ROOT, 'Tools', 'Sprites', 'raw')
FRAMES_DIR = os.path.join(ROOT, 'Tools', 'Sprites', 'frames')
RES = os.path.join(ROOT, 'Assets', 'Resources', 'Sprites')
DOCS = os.path.join(ROOT, 'Docs', 'sprites')

# frame name -> raw generation file (order = CrocSprites.Idle0 .. Sad1)
FRAMES = [
    ('idle0',  'orig_croc_clean.png'),   # original pose: hunched, snout down-left, hand to the tap
    ('idle1',  'orig_croc_breath.png'),  # breathing in (belly fuller)
    ('blink',  'orig_croc_blink.png'),   # eyes closed
    ('happy0', 'orig_croc_happy.png'),   # laughing, open toothy mouth
    ('happy1', 'orig_croc_cheer.png'),   # cheering, fist up, tail wagging
    ('sad0',   'orig_croc_sad.png'),     # drooping, sad eyes
    ('sad1',   'orig_croc_tear.png'),    # crying, tear rolling down
]

TARGET_H = 192          # final cell height in sprite px
PAD = 2                 # transparent margin kept around the union silhouette
COLS = 4                # atlas columns (7 frames -> 4 x 2)

def key_magenta(im):
    """Turn the magenta chroma key into alpha by measuring each pixel's distance from the
    background colour (max channel difference), then un-mix the key colour from soft edges.
    Returns float RGBA 0..1."""
    rgb = np.asarray(im.convert('RGB')).astype(np.float32) / 255.0
    h, w, _ = rgb.shape
    # background reference = median of the image border
    border = np.concatenate([rgb[0], rgb[-1], rgb[:, 0], rgb[:, -1]], axis=0)
    bg = np.median(border, axis=0)
    diff = np.abs(rgb - bg[None, None, :]).max(axis=2)
    T0, T1 = 0.14, 0.48
    alpha = np.clip((diff - T0) / (T1 - T0), 0.0, 1.0)
    out = np.zeros((h, w, 4), dtype=np.float32)
    # un-mix the background from soft edge pixels:  p = a * fg + (1 - a) * bg
    safe = np.maximum(alpha, 1e-3)
    fg = (rgb - (1.0 - alpha)[..., None] * bg[None, None, :]) / safe[..., None]
    fg = np.where(alpha[..., None] >= 0.999, rgb, fg)
    fg = np.clip(fg, 0.0, 1.0)
    out[..., :3] = np.where(alpha[..., None] > 0.0, fg, 0.0)
    out[..., 3] = alpha
    return out

def rgba_to_img(f):
    u = (np.clip(f, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    return Image.fromarray(u, 'RGBA')

def keyed_scaled():
    """Key + downscale every raw frame to TARGET_H (all frames share the raw size), or load the
    already-keyed aligned frames when raw/ is not present.
    Returns (frames, from_raw)."""
    have_raw = all(os.path.exists(os.path.join(RAW, src)) for _, src in FRAMES)
    if have_raw:
        ref = Image.open(os.path.join(RAW, FRAMES[0][1]))
        sw, sh = ref.size
        tw, th = int(round(sw * TARGET_H / sh)), TARGET_H
        out = []
        for name, src in FRAMES:
            img = rgba_to_img(key_magenta(Image.open(os.path.join(RAW, src))))
            out.append((name, img.resize((tw, th), Image.LANCZOS)))
        return out, True
    out = []
    for name, _ in FRAMES:
        p = os.path.join(FRAMES_DIR, name + '.png')
        if not os.path.exists(p):
            raise SystemExit('missing sprite frame: ' + p)
        out.append((name, Image.open(p).convert('RGBA')))
    return out, False

def main():
    os.makedirs(FRAMES_DIR, exist_ok=True)
    os.makedirs(RES, exist_ok=True)
    os.makedirs(DOCS, exist_ok=True)

    frames, from_raw = keyed_scaled()
    if not from_raw:
        # already aligned cells (frames/ input): keep them as they are
        cells = frames
        fw, fh = frames[0][1].size
    else:
        # common trim box across all frames (the character stays put between frames)
        alpha = np.stack([np.asarray(im)[..., 3] for _, im in frames], axis=0)
        any_a = (alpha > 8).any(axis=0)
        ys, xs = np.nonzero(any_a)
        tw, th = frames[0][1].size
        x0, x1 = max(0, xs.min() - PAD), min(tw, xs.max() + 1 + PAD)
        y0, y1 = max(0, ys.min() - PAD), min(th, ys.max() + 1 + PAD)
        fw, fh = int(x1 - x0), int(y1 - y0)
        cells = [(name, im.crop((int(x0), int(y0), int(x1), int(y1)))) for name, im in frames]

    for name, im in cells:
        im.save(os.path.join(FRAMES_DIR, name + '.png'))

    # shelf-pack the aligned cells into an atlas
    rows = (len(cells) + COLS - 1) // COLS
    atlas_w, atlas_h = COLS * fw, rows * fh
    atlas = np.zeros((atlas_h, atlas_w, 4), dtype=np.uint8)
    rects = []
    for i, (name, im) in enumerate(cells):
        cx, cy = (i % COLS) * fw, (i // COLS) * fh
        atlas[cy:cy + fh, cx:cx + fw] = np.asarray(im)
        rects.append((name, cx, cy, fw, fh))

    raw = atlas.tobytes()
    co = zlib.compressobj(9, zlib.DEFLATED, -15)
    packed = co.compress(raw) + co.flush()
    blob = bytearray()
    blob += b'SWSP1'
    blob += struct.pack('<ii', 1, len(cells))
    for name, x, y, w, h in rects:
        n = name.encode('utf-8')
        blob += struct.pack('<H', len(n)) + n
        blob += struct.pack('<iiii', x, y, w, h)
    blob += struct.pack('<iiii', atlas_w, atlas_h, len(raw), len(packed))
    blob += packed
    out = os.path.join(RES, 'croc.bytes')
    with open(out, 'wb') as fo:
        fo.write(blob)
    print('frames %d  cell %dx%d  atlas %dx%d  raw %d  blob %d -> %s'
          % (len(cells), fw, fh, atlas_w, atlas_h, len(raw), len(blob), out))

    # labelled contact sheet on a neutral background
    sheet = Image.new('RGB', (atlas_w, atlas_h), (52, 66, 98))
    for name, x, y, w, h in rects:
        tile = cells[[c[0] for c in cells].index(name)][1]
        sheet.paste(tile, (x, y), tile)
    draw = ImageDraw.Draw(sheet)
    for name, x, y, w, h in rects:
        draw.rectangle([x + 4, y + 4, x + 8 + 6 * len(name), y + 18], fill=(18, 24, 40))
        draw.text((x + 7, y + 6), name, fill=(230, 240, 255))
    sp = os.path.join(DOCS, 'croc_sheet.png')
    sheet.save(sp)
    print('sheet ->', sp)

if __name__ == '__main__':
    main()
