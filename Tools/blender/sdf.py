import math
import numpy as np

F = np.float32


def v3(x, y, z):
    return np.array([x, y, z], dtype=np.float64)


def euler(x=0.0, y=0.0, z=0.0):
    ax, ay, az = math.radians(x), math.radians(y), math.radians(z)
    cx, sx = math.cos(ax), math.sin(ax)
    cy, sy = math.cos(ay), math.sin(ay)
    cz, sz = math.cos(az), math.sin(az)
    rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return ry @ rx @ rz


def look_rotation(forward, up):
    f = np.asarray(forward, dtype=np.float64)
    f = f / np.linalg.norm(f)
    r = np.cross(np.asarray(up, dtype=np.float64), f)
    r = r / max(np.linalg.norm(r), 1e-12)
    u = np.cross(f, r)
    return np.stack([r, u, f], axis=1)


def _hash(ix, iy, iz):
    h = (ix * 374761393 + iy * 668265263 + iz * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h = h ^ (h >> 16)
    return (h & 0xFFFFFF).astype(np.float64) / 16777215.0


def noise(p):
    p = np.asarray(p, dtype=np.float64)
    fl = np.floor(p)
    i = fl.astype(np.int64)
    t = p - fl
    t = t * t * (3.0 - 2.0 * t)
    ix, iy, iz = i[..., 0], i[..., 1], i[..., 2]
    tx, ty, tz = t[..., 0], t[..., 1], t[..., 2]

    def h(dx, dy, dz):
        return _hash(ix + dx, iy + dy, iz + dz)

    a = h(0, 0, 0) + (h(1, 0, 0) - h(0, 0, 0)) * tx
    b = h(0, 1, 0) + (h(1, 1, 0) - h(0, 1, 0)) * tx
    c = h(0, 0, 1) + (h(1, 0, 1) - h(0, 0, 1)) * tx
    d = h(0, 1, 1) + (h(1, 1, 1) - h(0, 1, 1)) * tx
    ab = a + (b - a) * ty
    cd = c + (d - c) * ty
    return ab + (cd - ab) * tz


def fbm(p):
    p = np.asarray(p, dtype=np.float64)
    return noise(p) * 0.6 + noise(p * 2.13 + 7.1) * 0.3 + noise(p * 4.37 + 3.3) * 0.1


def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def smax(a, b, k):
    return -smin(-a, -b, k)


def smoothstep(e0, e1, x):
    t = np.clip((np.asarray(x, dtype=np.float64) - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def inv_lerp(a, b, x):
    return np.clip((np.asarray(x, dtype=np.float64) - a) / (b - a), 0.0, 1.0)


def mix(*pairs):
    return lambda p: list(pairs)


class Prim:
    def __init__(self, shape, bone, mat, k):
        self.shape = shape
        self.bone = bone
        self.mat = mat
        self.k = k
        self.subtract = False
        self.rot = np.eye(3)
        self.round = 0.0
        self.bias = 0.0
        self.bump = 0.0
        self.bump_freq = 40.0
        self.displace = None
        self.clip = None
        self.weights = None
        self.soft = 0.018
        self.shell = 0.0
        self.no_weight = False
        self.extra = 0.0
        self.cut_band = None

    def prepare(self):
        extra = self.bump + 0.01 + (0.02 if self.displace is not None else 0.0) + self.shell + self.extra
        if self.shape == 'cone':
            self.center = (self.a + self.b) * 0.5
            self.radius = np.linalg.norm(self.b - self.a) * 0.5 + max(self.ra, self.rb) + extra
            self.ba = self.b - self.a
            self.l2 = float(self.ba @ self.ba)
            self.rr = self.ra - self.rb
            self.a2 = self.l2 - self.rr * self.rr
            self.il2 = 1.0 / max(self.l2, 1e-12)
        elif self.shape == 'ellipsoid':
            self.center = self.c
            self.radius = float(np.max(self.r)) + extra
        else:
            self.center = self.c
            self.radius = float(np.linalg.norm(self.r)) + extra

    def raw(self, p):
        if self.shape == 'cone':
            if self.l2 < 1e-12:
                return np.linalg.norm(p - self.a, axis=-1) - self.ra
            pa = p - self.a
            y = pa @ self.ba
            z = y - self.l2
            w = pa * self.l2 - y[:, None] * self.ba
            x2 = np.einsum('ij,ij->i', w, w)
            y2 = y * y * self.l2
            z2 = z * z * self.l2
            k = math.copysign(1.0, self.rr) * self.rr * self.rr * x2
            d3 = (np.sqrt(np.maximum(x2 * self.a2 * self.il2, 0.0)) + y * self.rr) * self.il2 - self.ra
            d1 = np.sqrt(x2 + z2) * self.il2 - self.rb
            d2 = np.sqrt(x2 + y2) * self.il2 - self.ra
            return np.where(np.sign(z) * self.a2 * z2 > k, d1, np.where(np.sign(y) * self.a2 * y2 < k, d2, d3))
        q = (p - self.c) @ self.rot
        if self.shape == 'ellipsoid':
            r = self.r
            k0 = np.linalg.norm(q / r, axis=-1)
            k1 = np.linalg.norm(q / (r * r), axis=-1)
            return np.where(k1 < 1e-9, -float(np.min(r)), k0 * (k0 - 1.0) / np.maximum(k1, 1e-9))
        qq = np.abs(q) - self.r + self.round
        m = np.maximum(qq, 0.0)
        return np.linalg.norm(m, axis=-1) + np.minimum(np.max(qq, axis=-1), 0.0) - self.round

    def dist(self, p):
        d = self.raw(p)
        if self.bump > 0:
            d = d + (noise(p * self.bump_freq) - 0.5) * 2.0 * self.bump
        if self.displace is not None:
            d = d + self.displace(p)
        if self.shell > 0:
            d = np.abs(d) - self.shell
        if self.clip is not None:
            d = smax(d, self.clip(p), 0.004)
        return d


class Sculpt:
    def __init__(self):
        self.prims = []

    def add(self, p):
        self.prims.append(p)
        return p

    def cone(self, a, b, ra, rb, bone, mat, k=0.012):
        p = Prim('cone', bone, mat, k)
        p.a, p.b, p.ra, p.rb = np.asarray(a, float), np.asarray(b, float), float(ra), float(rb)
        return self.add(p)

    def ellipsoid(self, c, r, bone, mat, k=0.012, rot=None):
        p = Prim('ellipsoid', bone, mat, k)
        p.c, p.r = np.asarray(c, float), np.asarray(r, float) * np.ones(3)
        if rot is not None:
            p.rot = rot
        return self.add(p)

    def box(self, c, half, round_, bone, mat, k=0.012, rot=None):
        p = Prim('box', bone, mat, k)
        p.c, p.r, p.round = np.asarray(c, float), np.asarray(half, float), float(round_)
        if rot is not None:
            p.rot = rot
        return self.add(p)

    def cut(self, p):
        p.subtract = True
        return p

    def prepare(self):
        for p in self.prims:
            p.prepare()

    def bounds(self):
        lo = np.full(3, 1e9)
        hi = np.full(3, -1e9)
        for p in self.prims:
            if p.subtract:
                continue
            lo = np.minimum(lo, p.center - p.radius)
            hi = np.maximum(hi, p.center + p.radius)
        return lo - 0.01, hi + 0.01

    def near(self, center, radius, margin):
        return [p for p in self.prims if np.linalg.norm(p.center - center) < p.radius + radius + p.k + margin]

    @staticmethod
    def eval_list(prims, p):
        d = np.full(len(p), 1e3)
        for pr in prims:
            if pr.subtract:
                d = smax(d, -pr.dist(p), pr.k)
            else:
                d = smin(d, pr.dist(p), pr.k)
        return d

    def blocks(self, p, size=0.05):
        keys = np.floor(p / size).astype(np.int64)
        uniq, inv = np.unique(keys, axis=0, return_inverse=True)
        inv = inv.reshape(-1)
        order = np.argsort(inv, kind='stable')
        counts = np.bincount(inv, minlength=len(uniq))
        start = 0
        half = size * 0.5
        for u, c in zip(uniq, counts):
            idx = order[start:start + c]
            start += c
            center = (u + 0.5) * size
            yield idx, center, half * math.sqrt(3.0)

    def eval(self, p, margin=0.02):
        p = np.asarray(p, dtype=np.float64)
        out = np.empty(len(p))
        for idx, c, r in self.blocks(p):
            out[idx] = self.eval_list(self.near(c, r, margin), p[idx])
        return out

    def gradient(self, p, e):
        g = np.zeros_like(p)
        for a in range(3):
            o = np.zeros(3)
            o[a] = e
            g[:, a] = self.eval(p + o) - self.eval(p - o)
        n = np.linalg.norm(g, axis=1, keepdims=True)
        return np.where(n > 1e-12, g / np.maximum(n, 1e-12), np.array([0.0, 1.0, 0.0]))

    def project(self, p, cell, iters=3):
        origin = p.copy()
        for _ in range(iters):
            d = self.eval(p)
            p = p - self.gradient(p, cell * 0.25) * d[:, None]
        far = np.linalg.norm(p - origin, axis=1) > cell * 1.5
        p[far] = origin[far]
        return p

    def materials(self, p, tau, nmat):
        out = np.zeros((len(p), nmat))
        for idx, c, r in self.blocks(p):
            q = p[idx]
            prims = self.near(c, r, 0.02)
            add = [pr for pr in prims if not pr.subtract]
            if not add:
                out[idx, 0] = 1
                continue
            scores = np.stack([pr.dist(q) - pr.bias for pr in add])
            best = scores.min(axis=0)
            acc = np.zeros((len(q), nmat))
            for pr, sc in zip(add, scores):
                w = np.exp(-(sc - best) / tau)
                w[w < 1e-3] = 0
                acc[:, pr.mat] += w
            total = acc.sum(axis=1)
            for pr in prims:
                if pr.subtract and pr.mat >= 0:
                    d = pr.dist(q)
                    band = pr.cut_band if pr.cut_band is not None else max(tau * 3.0, 0.0035)
                    w = np.where(np.abs(d) < band, total * 30.0 * np.exp(-np.abs(d) / (band * 0.35)), 0.0)
                    acc[:, pr.mat] += w
            out[idx] = acc / np.maximum(acc.sum(axis=1, keepdims=True), 1e-12)
        return out

    def bone_weights(self, p, nbones):
        acc_all = np.zeros((len(p), nbones))
        for idx, c, r in self.blocks(p):
            q = p[idx]
            prims = [pr for pr in self.near(c, r, 0.08) if not pr.subtract and not pr.no_weight]
            if not prims:
                acc_all[idx, 0] = 1
                continue
            ds = np.stack([pr.dist(q) for pr in prims])
            dmin = ds.min(axis=0)
            acc = np.zeros((len(q), nbones))
            for pr, d in zip(prims, ds):
                w = np.exp(-np.maximum(d - dmin, 0.0) / pr.soft)
                w[w < 1e-4] = 0
                if pr.weights is not None:
                    for bone, bw in pr.weights(q):
                        acc[:, bone] += w * bw
                else:
                    acc[:, pr.bone] += w
            acc_all[idx] = acc
        return acc_all


def top4(acc):
    order = np.argsort(-acc, axis=1)[:, :4]
    w = np.take_along_axis(acc, order, axis=1)
    s = w.sum(axis=1, keepdims=True)
    bad = s[:, 0] <= 0
    w = w / np.maximum(s, 1e-12)
    w[bad] = [1, 0, 0, 0]
    order[bad] = 0
    return order.astype(np.int32), w


EDGES = [(0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7)]


def polygonize(sculpt, cell, lo=None, hi=None, block=28):
    sculpt.prepare()
    if lo is None:
        lo, hi = sculpt.bounds()
    n = np.ceil((hi - lo) / cell).astype(int) + 1
    nx, ny, nz = int(n[0]), int(n[1]), int(n[2])
    V = np.empty((nx, ny, nz), dtype=np.float32)
    br = block * cell * math.sqrt(3.0) * 0.5
    for bx in range(0, nx, block):
        for by in range(0, ny, block):
            for bz in range(0, nz, block):
                ex, ey, ez = min(bx + block, nx), min(by + block, ny), min(bz + block, nz)
                c = lo + (np.array([bx + ex - 1, by + ey - 1, bz + ez - 1]) * 0.5) * cell
                prims = sculpt.near(c, br, cell * 3)
                if not any(not p.subtract for p in prims):
                    V[bx:ex, by:ey, bz:ez] = cell * 4
                    continue
                gx, gy, gz = np.meshgrid(np.arange(bx, ex), np.arange(by, ey), np.arange(bz, ez), indexing='ij')
                pts = lo + np.stack([gx.ravel(), gy.ravel(), gz.ravel()], axis=1) * cell
                V[bx:ex, by:ey, bz:ez] = Sculpt.eval_list(prims, pts).reshape(ex - bx, ey - by, ez - bz)
    S = V < 0
    corners = [S[(c & 1):nx - 1 + (c & 1), ((c >> 1) & 1):ny - 1 + ((c >> 1) & 1), ((c >> 2) & 1):nz - 1 + ((c >> 2) & 1)] for c in range(8)]
    cnt = np.zeros(corners[0].shape, dtype=np.int8)
    for c in corners:
        cnt += c
    active = (cnt > 0) & (cnt < 8)
    ci, cj, ck = np.nonzero(active)
    cellmap = np.full(active.shape, -1, dtype=np.int32)
    cellmap[ci, cj, ck] = np.arange(len(ci), dtype=np.int32)
    acc = np.zeros((len(ci), 3))
    num = np.zeros(len(ci))
    for c0, c1 in EDGES:
        o0 = np.array([c0 & 1, (c0 >> 1) & 1, (c0 >> 2) & 1])
        o1 = np.array([c1 & 1, (c1 >> 1) & 1, (c1 >> 2) & 1])
        v0 = V[ci + o0[0], cj + o0[1], ck + o0[2]].astype(np.float64)
        v1 = V[ci + o1[0], cj + o1[1], ck + o1[2]].astype(np.float64)
        cross = (v0 < 0) != (v1 < 0)
        t = np.where(cross, v0 / np.where(cross, v0 - v1, 1.0), 0.0)
        pos = o0[None, :] + (o1 - o0)[None, :] * t[:, None]
        acc += pos * cross[:, None]
        num += cross
    verts = lo + (np.stack([ci, cj, ck], axis=1) + acc / np.maximum(num, 1)[:, None]) * cell

    quads = []
    for axis in range(3):
        sl0 = [slice(None)] * 3
        sl1 = [slice(None)] * 3
        sl0[axis] = slice(0, -1)
        sl1[axis] = slice(1, None)
        diff = S[tuple(sl0)] != S[tuple(sl1)]
        idx = np.nonzero(diff)
        i, j, k = idx
        ii = [i, j, k]
        o = [a for a in range(3) if a != axis]
        keep = np.ones(len(i), dtype=bool)
        for a in o:
            keep &= (ii[a] > 0) & (ii[a] < [nx, ny, nz][a] - 1)
        ii = [x[keep] for x in ii]
        inside_low = S[ii[0], ii[1], ii[2]]

        def cellidx(da, db):
            c = [x.copy() for x in ii]
            c[o[0]] = c[o[0]] + da
            c[o[1]] = c[o[1]] + db
            return cellmap[c[0], c[1], c[2]]

        q = np.stack([cellidx(-1, -1), cellidx(0, -1), cellidx(0, 0), cellidx(-1, 0)], axis=1)
        ok = (q >= 0).all(axis=1)
        q = q[ok]
        inside_low = inside_low[ok]
        out = np.zeros((len(q), 3))
        out[:, axis] = np.where(inside_low, 1.0, -1.0)
        n = np.cross(verts[q[:, 2]] - verts[q[:, 0]], verts[q[:, 3]] - verts[q[:, 1]])
        flip = np.einsum('ij,ij->i', n, out) < 0
        q[flip] = q[flip][:, ::-1]
        quads.append(q)
    quads = np.concatenate(quads, axis=0)
    return verts, quads


def compact(verts, faces):
    used = np.unique(faces)
    remap = np.full(len(verts), -1, dtype=np.int64)
    remap[used] = np.arange(len(used))
    return verts[used], remap[faces], used


def triangulate(verts, quads):
    a, b, c, d = quads[:, 0], quads[:, 1], quads[:, 2], quads[:, 3]
    short = np.linalg.norm(verts[a] - verts[c], axis=1) <= np.linalg.norm(verts[b] - verts[d], axis=1)
    t1 = np.where(short[:, None], np.stack([a, b, c], 1), np.stack([b, c, d], 1))
    t2 = np.where(short[:, None], np.stack([a, c, d], 1), np.stack([b, d, a], 1))
    return np.concatenate([t1, t2], axis=0)


def vertex_normals(verts, tris):
    fn = np.cross(verts[tris[:, 1]] - verts[tris[:, 0]], verts[tris[:, 2]] - verts[tris[:, 0]])
    n = np.zeros_like(verts)
    for k in range(3):
        np.add.at(n, tris[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
