"""Generate a 2:1 rink albedo. Coordinates cover one complete rink; all marks are original."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

W, H = 2048, 1024
rng = np.random.default_rng(45193)
x = (np.arange(W, dtype=np.float32)[None, :] + .5) / W
y = (np.arange(H, dtype=np.float32)[:, None] + .5) / H

def noise(width, height):
    coarse = rng.normal(0, 1, (height, width)).astype("float32")
    return np.asarray(Image.fromarray(coarse).resize((W, H), Image.Resampling.BICUBIC))

def gaussian(v):
    return np.exp(-.5 * v * v)

# The broad falloff follows the length of the building and its roof cards.
# Highlights are achromatic; the runtime shader supplies the actual venue tint.
light = (195.0 + 8.5 * gaussian((y - .46) / .37)
         + 4.0 * gaussian((x - .63) / .37)
         - 9.0 * ((x - .49)**2 * 2 + (y - .5)**2)
         + 1.85 * noise(8, 5) + .65 * noise(23, 12))
stretch = .017 * np.sin(2 * np.pi * (x * .84 + .11))
for center, strength, lean in ((.15, 18, .034), (.31, 13, .026), (.69, 17, -.029), (.87, 14, -.014)):
    axis = center + stretch + lean * (x - .5)
    spill = gaussian((y - axis) / .039)
    core = gaussian((y - axis) / .009)
    ribbon = gaussian((y - axis - .006) / .0035)
    groups = np.zeros((1, W), dtype=np.float32)
    for cx, half, value in ((.13, .065, .74), (.37, .088, .93), (.64, .077, 1.), (.87, .067, .82)):
        groups += np.exp(-.70 * np.abs((x - cx) / half)**4) * value
    light += strength * groups * (.70 * spill + .53 * core + .20 * ribbon)

# Long adjacent resurfacer passes have both a wide satin swath and a faint feathered edge.
pass_y = y + .004 * np.sin(2*np.pi*x * .78) + .0035 * (x-.5)**2
for i in range(13):
    axis = (i+.35) / 13
    amount = rng.uniform(-3.8, 3.8)
    light += amount * gaussian((pass_y-axis)/.023)
    light += rng.uniform(.3, 1.15) * gaussian((pass_y-axis+.023)/.0028)
light += noise(10, 300) * .55 + noise(17, 85) * .45
light += rng.normal(0, .52, (H,W)).astype("float32")

# Fresh travelling edges, broad circles and double cuts are antialiased before reduction.
# Draw in pixel coordinates so a curve retains its real-world radius on this 2:1 rink.
factor = 2
marks = Image.new("L", (W*factor, H*factor))
draw = ImageDraw.Draw(marks)
for i in range(350):
    cx, cy = rng.uniform(-120,W+120), rng.uniform(-120,H+120)
    radius = rng.uniform(28, 430)
    theta = rng.uniform(-np.pi, np.pi)
    angle = rng.uniform(.11, 1.65)
    count = max(12, int(radius * angle / 3))
    t = np.linspace(0,1,count)
    a = theta + t * angle
    rx = radius * rng.uniform(.84,1.18)
    stroke = rng.uniform(3.2,11)
    if i % 18 == 0: stroke *= 1.7
    shift = 1.2 if i % 6 == 0 else 0
    for off in ([0,shift] if shift else [0]):
        px = (cx + (rx+off)*np.cos(a))*factor
        py = (cy + (radius+off)*np.sin(a))*factor
        for j in range(1,count):
            intensity = int(255 * min(1,stroke/19) * (.15+.85*np.sin(np.pi*t[j])**.65))
            draw.line((px[j-1],py[j-1],px[j],py[j]), fill=intensity, width=2)
cut = np.asarray(marks.resize((W,H),Image.Resampling.LANCZOS), dtype=np.float32)/255
light += cut*27 - np.roll(cut,1,axis=0)*12

# A neutral base lets the ice shader keep colored rink themes and moving shadows.
rgb = np.stack([light+2.0, light+2.8, light+3.7], axis=2)
rgb = np.rint(np.clip(rgb,0,241)).astype("uint8")
out = Path(__file__).parent / "generated" / "arena-ice.jpg"
out.parent.mkdir(exist_ok=True)
Image.fromarray(rgb).save(out, quality=94, subsampling=0, optimize=True)
print(out.name, Image.open(out).size, np.percentile(rgb, [1,50,99]).tolist())

