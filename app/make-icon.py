# Writes icon.ico: a green disc with a play triangle, drawn here so that nothing from the game is used. Needs only Python.
import struct, zlib, os

def picture(n):
    rows, s = [], 4
    for y in range(n):
        row = bytearray([0])
        for x in range(n):
            total = [0, 0, 0, 0]
            for i in range(s * s):
                u, v = (x + (i % s + .5) / s) / n * 2 - 1, (y + (i // s + .5) / s) / n * 2 - 1
                r = (u * u + v * v) ** .5
                if r > .97: c = (0, 0, 0, 0)
                elif r > .80: c = (28, 34, 31, 255)
                elif -.30 < u < .48 and abs(v) < (.48 - u) * .58: c = (20, 26, 22, 255)
                else: c = (120, 220, 60, 255)
                for k in range(3): total[k] += c[k] * c[3]
                total[3] += c[3]
            a = total[3]
            row += bytes([total[k] // a if a else 0 for k in range(3)] + [a // (s * s)])
        rows.append(bytes(row))
    def chunk(kind, data): return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', n, n, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(b''.join(rows), 9)) + chunk(b'IEND', b'')

sizes = [16, 32, 48, 256]
images = [picture(n) for n in sizes]
offset = 6 + 16 * len(sizes)
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'icon.ico'), 'wb') as f:
    f.write(struct.pack('<HHH', 0, 1, len(sizes)))
    for n, data in zip(sizes, images):
        f.write(struct.pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32, len(data), offset))
        offset += len(data)
    for data in images: f.write(data)
