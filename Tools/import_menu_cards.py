"""Bake only the native pixel card's narrow jacket strip; retain HD originals.

The source UV crop is (0,.44,1,.12), drawn at 155 x 18.6 logical pixels.
Sample its pixel centres exactly, so settled cards retain their current image.
"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1] / 'Assets/StreamingAssets/Vivid'

def main():
    target = ROOT / 'CardArt'
    target.mkdir(exist_ok=True)
    count = 0
    for path in sorted((ROOT / 'Art').glob('song_*_0.png')):
        with Image.open(path) as image:
            image = image.convert('RGBA')
            xs = [min(image.width-1, int((x+.5)/155*image.width)) for x in range(155)]
            ys = [min(image.height-1, int((.44+(y+.5)/18.6*.12)*image.height)) for y in range(19)]
            strip = Image.new('RGBA', (155,19))
            strip.putdata([image.getpixel((x,y)) for y in ys for x in xs])
            strip.save(target / path.name, optimize=True)
            count += 1
    print(f'Baked {count} card strips, {count*155*19*4/1024**2:.2f} MiB decoded GPU data; HD sources unchanged.')

if __name__ == '__main__':
    main()
