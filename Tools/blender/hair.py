import math
import numpy as np
import sdf
import design as D

STYLES = {
    'Sasha': dict(count=1750, length=(0.034, 0.055), side=(0.011, 0.019), width=0.0026, thick=0.0007, rings=7,
                  crown=(0.012, 0.19, -0.05), forward=0.45, drift=0.3, gravity=0.3, lift=0.0018, jitter=0.12, layers=0.0045),
    'Arkady': dict(count=2600, length=(0.03, 0.042), side=(0.012, 0.019), width=0.0017, thick=0.00045, rings=7,
                   crown=(0.0, 0.2, 0.07), forward=-0.9, drift=0.0, gravity=0.45, lift=0.0007, jitter=0.025, layers=0.0011),
    'Monster': dict(count=260, length=(0.07, 0.16), side=(0.05, 0.11), width=0.0012, thick=0.0007, rings=9,
                    crown=(0.0, 0.25, 0.0), forward=-0.2, drift=0.0, gravity=1.6, lift=0.002, jitter=0.35, layers=0.006),
}

BROWS = {
    'Sasha': dict(count=170, length=(0.0055, 0.0085), width=0.00045, thick=0.0002, rings=3, lift=0.0003),
    'Arkady': dict(count=190, length=(0.007, 0.011), width=0.0005, thick=0.00022, rings=3, lift=0.0005),
}


def surface_hit(sc, origin, d):
    lo = np.zeros(len(d))
    hi = np.full(len(d), 0.25)
    for _ in range(24):
        mid = (lo + hi) * 0.5
        inside = sc.eval(origin + d * mid[:, None]) < 0
        lo = np.where(inside, mid, lo)
        hi = np.where(inside, hi, mid)
    return origin + d * lo[:, None]


def roots(c, sc, n, rng):
    center = c.H(0, 0.1, 0.0)
    out = []
    while sum(len(x) for x in out) < n:
        d = rng.normal(size=(n * 3, 3))
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        d = d[d[:, 1] > -0.35]
        lo = np.zeros(len(d))
        hi = np.full(len(d), 0.25)
        for _ in range(22):
            mid = (lo + hi) * 0.5
            inside = sc.eval(center + d * mid[:, None]) < 0
            lo = np.where(inside, mid, lo)
            hi = np.where(inside, hi, mid)
        p = center + d * lo[:, None]
        mats = sc.materials(p, 0.0006, D.NMAT)
        keep = mats.argmax(axis=1) == D.MHair
        out.append(p[keep])
    return np.concatenate(out)[:n]


def strands(c, sc, look, seed=7):
    st = STYLES[look]
    rng = np.random.default_rng(seed)
    hp = c.hp
    p = roots(c, sc, st['count'], rng)
    n = len(p)
    q = p - hp
    high = sdf.inv_lerp(0.07, 0.16, q[:, 1])
    side_l = rng.uniform(st['side'][0], st['side'][1], n)
    top_l = rng.uniform(st['length'][0], st['length'][1], n)
    length = side_l + (top_l - side_l) * high
    crown = c.H(*st['crown'])
    rings = st['rings']
    step = length / (rings - 1)
    nrm = sc.gradient(p, 0.0006)
    path = [p - nrm * 0.0012]
    normals = [nrm]
    cur = p.copy()
    wob = rng.normal(size=(n, 3)) * st['jitter']
    layer = rng.random(n) ** 1.5 * st.get('layers', 0.004)
    for k in range(1, rings):
        t = k / (rings - 1)
        nrm = sc.gradient(cur, 0.0006)
        rel = cur - crown
        flow = rel / np.maximum(np.linalg.norm(rel, axis=1, keepdims=True), 1e-9)
        flow = flow + np.array([st['drift'], 0, st['forward']]) * sdf.inv_lerp(0.02, 0.09, (cur - hp)[:, 2])[:, None]
        flow = flow + np.array([0, -st['gravity'], 0]) * (0.3 + t)
        flow = flow + wob * (0.5 + t) + rng.normal(size=(n, 3)) * 0.03
        tang = flow - nrm * np.einsum('ij,ij->i', flow, nrm)[:, None]
        tang /= np.maximum(np.linalg.norm(tang, axis=1, keepdims=True), 1e-9)
        cur = cur + tang * step[:, None]
        lift = st['lift'] * (0.35 + 0.65 * t) + layer * min(1.0, t * 3.0)
        for _ in range(2):
            d = sc.eval(cur)
            g = sc.gradient(cur, 0.0006)
            cur = cur + g * (lift - d)[:, None]
        path.append(cur.copy())
        normals.append(g)
    path = np.stack(path, 1)
    normals = np.stack(normals, 1)
    return tubes(path, normals, st, rng, look, c)


def tubes(path, normals, st, rng, look, c, mat=D.MHair):
    n, rings, _ = path.shape
    tang = np.gradient(path, axis=1)
    tang /= np.maximum(np.linalg.norm(tang, axis=2, keepdims=True), 1e-12)
    nn = normals - tang * np.einsum('ijk,ijk->ij', normals, tang)[:, :, None]
    nn /= np.maximum(np.linalg.norm(nn, axis=2, keepdims=True), 1e-12)
    bn = np.cross(tang, nn)
    t = np.linspace(0, 1, rings)
    taper = 1.0 - t ** 2.2 * 0.88
    scale = 0.7 + rng.random(n) * 0.6
    w = st['width'] * taper[None, :] * scale[:, None]
    h = st['thick'] * taper[None, :] * scale[:, None]
    ang = np.array([0.0, 2.0 / 3.0, 4.0 / 3.0]) * math.pi
    sides = len(ang)
    off = (np.cos(ang)[None, None, :, None] * bn[:, :, None, :] * w[:, :, None, None] +
           np.sin(ang)[None, None, :, None] * nn[:, :, None, :] * h[:, :, None, None])
    verts = (path[:, :, None, :] + off).reshape(-1, 3)
    per = sides
    vn = (np.cos(ang)[None, None, :, None] * bn[:, :, None, :] + np.sin(ang)[None, None, :, None] * nn[:, :, None, :])
    vn = vn.reshape(-1, 3)
    tris = []
    for s in range(per):
        s2 = (s + 1) % per
        for r in range(rings - 1):
            base = np.arange(n) * rings * per
            a = base + r * per + s
            b = base + r * per + s2
            cc = base + (r + 1) * per + s2
            d = base + (r + 1) * per + s
            tris.append(np.stack([a, b, cc], 1))
            tris.append(np.stack([a, cc, d], 1))
    tris = np.concatenate(tris)
    fn = np.cross(verts[tris[:, 1]] - verts[tris[:, 0]], verts[tris[:, 2]] - verts[tris[:, 0]])
    cen = verts[tris].mean(axis=1)
    axis_pt = path.reshape(-1, 3)[(tris[:, 0] // per)]
    if np.mean(np.einsum('ij,ij->i', fn, cen - axis_pt)) < 0:
        tris = tris[:, ::-1]
    col = D.palette(look, mat)
    tone = 0.75 + rng.random(n) * 0.5
    root = np.repeat(np.repeat(t[None, :], n, 0)[:, :, None], per, 2).reshape(-1)
    color = np.tile(col, (len(verts), 1))
    color[:, :3] *= np.repeat(tone, rings * per)[:, None]
    color[:, :3] *= (0.55 + 0.45 * np.clip(root * 2.5, 0, 1))[:, None]
    if look == 'Arkady':
        color[:, :3] *= (1.0 + 0.15 * root)[:, None]
    return verts, tris, vn, color


def brows(c, sc, look, seed=11):
    if look not in BROWS:
        return None
    st = BROWS[look]
    rng = np.random.default_rng(seed)
    allp, alln = [], []
    for sx in (-1.0, 1.0):
        n = st['count']
        u = rng.random(n) ** 0.9
        x = sx * (0.012 + u * 0.043)
        y = 0.1 + np.sin(u * math.pi * 0.85) * 0.0055 - u * 0.0045 + rng.normal(size=n) * 0.0013 * (1 - u * 0.45)
        target = c.hp + np.stack([x, y, np.full(n, 0.09)], 1)
        origin = c.H(0, 0.075, 0.0)
        d = target - origin
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        root = surface_hit(sc, origin, d)
        nrm = sc.gradient(root, 0.0005)
        inner = sdf.inv_lerp(0.25, 0.05, u)
        want = np.stack([sx * (1 - inner * 0.75), 0.25 - u * 0.55 + inner * 0.9, np.zeros(n)], 1) + rng.normal(size=(n, 3)) * 0.12
        tang = want - nrm * np.einsum('ij,ij->i', want, nrm)[:, None]
        tang /= np.maximum(np.linalg.norm(tang, axis=1, keepdims=True), 1e-9)
        length = rng.uniform(st['length'][0], st['length'][1], n) * (1 - 0.35 * u)
        rings = st['rings']
        path = [root - nrm * 0.0004]
        norms = [nrm]
        for k in range(1, rings):
            t = k / (rings - 1)
            p = root + tang * (length * t)[:, None] + nrm * (st['lift'] * t)
            path.append(p)
            norms.append(nrm)
        allp.append(np.stack(path, 1))
        alln.append(np.stack(norms, 1))
    return tubes(np.concatenate(allp), np.concatenate(alln), st, rng, look, c, D.MBrow)


def moustache(c, sc, look, seed=5):
    if look != 'Arkady':
        return None
    st = dict(width=0.00055, thick=0.00025, rings=4)
    rng = np.random.default_rng(seed)
    n = 420
    x = rng.uniform(-0.024, 0.024, n)
    y = 0.0125 + rng.random(n) * 0.0115 - np.abs(x) * 0.12
    target = c.hp + np.stack([x, y, np.full(n, 0.11)], 1)
    origin = c.H(0, 0.02, 0.05)
    d = target - origin
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    root = surface_hit(sc, origin, d)
    nrm = sc.gradient(root, 0.0005)
    want = np.stack([np.sign(x) * (0.25 + np.abs(x) * 25), -np.ones(n), np.full(n, 0.35)], 1) + rng.normal(size=(n, 3)) * 0.12
    tang = want - nrm * np.einsum('ij,ij->i', want, nrm)[:, None]
    tang /= np.maximum(np.linalg.norm(tang, axis=1, keepdims=True), 1e-9)
    length = rng.uniform(0.008, 0.013, n)
    path, norms = [root - nrm * 0.0004], [nrm]
    for k in range(1, st['rings']):
        t = k / (st['rings'] - 1)
        p = root + tang * (length * t)[:, None] + nrm * (0.0016 * math.sin(t * math.pi * 0.8))
        path.append(p)
        norms.append(nrm)
    return tubes(np.stack(path, 1), np.stack(norms, 1), st, rng, look, c, D.MHair)
