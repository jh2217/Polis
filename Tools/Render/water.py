# Renders a map's ground and water as a PNG, from the CSVs Probes/SceneMap writes: ground in greens by height, water in
# blues by depth (full blue at 2 m), one 5-pixel square per vertex, north up. Standard library only.
#
#   python water.py <folder with heights.csv and depth.csv> [output.png]
import os
import struct
import sys
import zlib

folder = sys.argv[1] if len(sys.argv) > 1 else '.'
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(folder, 'water.png')
heights = [[int(v) for v in line.split(',')] for line in open(os.path.join(folder, 'heights.csv'))]
depth = [[float(v) for v in line.split(',')] for line in open(os.path.join(folder, 'depth.csv'))]
rows, cols, scale = len(heights), len(heights[0]), 5
low = min(min(r) for r in heights)
high = max(max(r) for r in heights)

image = []
for y in range(rows - 1, -1, -1):
    row = []
    for x in range(cols):
        shade = int(60 + 180 * (heights[y][x] - low) / max(1, high - low))
        colour = (shade // 2, shade, shade // 2)
        if depth[y][x] > 0.01:
            s = min(1.0, depth[y][x] / 2.0)
            colour = (int(120 * (1 - s)), int(170 * (1 - s) + 60 * s), int(230 * (1 - s) + 140 * s))
        row.extend([colour] * scale)
    image.extend([row] * scale)


def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)


raw = b''.join(b'\x00' + bytes(v for px in r for v in px) for r in image)
png = (b'\x89PNG\r\n\x1a\n'
       + chunk(b'IHDR', struct.pack('>IIBBBBB', cols * scale, rows * scale, 8, 2, 0, 0, 0))
       + chunk(b'IDAT', zlib.compress(raw, 9))
       + chunk(b'IEND', b''))
open(out, 'wb').write(png)
print('wrote', os.path.abspath(out))
