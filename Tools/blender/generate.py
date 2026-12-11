import json
import math
import time
import numpy as np
import sdf
import design as D

CELLS = {'body': 0.0048, 'head': 0.00125, 'hand': 0.0016}


def load_rig(path):
    data = json.load(open(path, encoding='utf-8'))
    names = [b['name'] for b in data['bones']]
    P = np.array([data['bones'][names.index(n)]['pos'] for n in D.RIG], dtype=np.float64)
    return data['persona'], P


def part_mesh(sc, cell, body=None, log=print):
    t = time.time()
    verts, quads = sdf.polygonize(sc, cell)
    verts = sc.project(verts, cell)
    if body is not None:
        inside = body.eval(verts) < -0.003
        quads = quads[~inside[quads].all(axis=1)]
    verts, quads, _ = sdf.compact(verts, quads)
    log(f'  part cell={cell * 1000:.2f}mm verts={len(verts)} quads={len(quads)} {time.time() - t:.1f}s')
    return verts, quads


def build(look, P, log=print):
    c = D.Ctx(look, P)
    body = sdf.Sculpt()
    head = sdf.Sculpt()
    hands = [sdf.Sculpt(), sdf.Sculpt()]
    if c.monster:
        D.monster_body(body, c)
    else:
        D.human_body(body, c)
    D.head(head, c)
    for s in range(2):
        D.hand(hands[s], c, s)
    body.prepare()
    parts = [(body, CELLS['body'], 0, None), (head, CELLS['head'], 1, body),
             (hands[0], CELLS['hand'], 2, body), (hands[1], CELLS['hand'], 2, body)]
    V, Q, part, col, info, bones, wts = [], [], [], [], [], [], []
    base = 0
    for sc, cell, pid, cull in parts:
        v, q = part_mesh(sc, cell, cull, log)
        mats = sc.materials(v, cell * 0.45, D.NMAT)
        color = np.zeros((len(v), 4))
        for m in range(D.NMAT):
            w = mats[:, m]
            sel = w > 0
            if sel.any():
                color[sel] += D.vertex_color(look, m, v[sel], c.hp, pid) * w[sel, None]
        dominant = mats.argmax(axis=1)
        mt = np.array([D.MAT_TYPE(m) for m in range(D.NMAT)])[dominant]
        acc = sc.bone_weights(v, D.NBONES)
        bi, bw = sdf.top4(acc)
        V.append(v)
        Q.append(q + base)
        part.append(np.full(len(v), pid))
        col.append(color)
        info.append(np.stack([np.ones(len(v)), mt], 1))
        bones.append(bi)
        wts.append(bw)
        base += len(v)
    mesh = dict(verts=np.concatenate(V), quads=np.concatenate(Q), part=np.concatenate(part),
                color=np.concatenate(col), info=np.concatenate(info), bones=np.concatenate(bones), weights=np.concatenate(wts))
    mesh['tris'] = sdf.triangulate(mesh['verts'], mesh['quads'])
    mesh['normals'] = sdf.vertex_normals(mesh['verts'], mesh['tris'])
    mesh['ctx'] = c
    mesh['shapes'] = shapes(mesh, c)
    return mesh


def rotate_x(d, ang):
    ca, sa = np.cos(ang), np.sin(ang)
    return np.stack([d[:, 0], d[:, 1] * ca - d[:, 2] * sa, d[:, 1] * sa + d[:, 2] * ca], 1)


def blink(mesh, c, which):
    v = mesh['verts']
    out = np.zeros_like(v)
    e, R = c.eyes[which]
    lid_up, lid_dn, slope = c.lid
    sel = mesh['part'] == 1
    d = v - e
    r = np.linalg.norm(d, axis=1)
    sel &= (r < R * 2.1) & (r > R * 0.6) & (d[:, 2] > -R * 0.5)
    d, r = d[sel], r[sel]
    az = np.arctan2(d[:, 0], d[:, 2])
    el = np.arcsin(np.clip(d[:, 1] / r, -1, 1))
    el_u = np.arcsin(np.clip((lid_up + np.abs(d[:, 0]) * slope) / r, -1, 1))
    el_l = np.arcsin(np.clip(-lid_dn / r, -1, 1))
    el_c = el_l + (el_u - el_l) * 0.3
    mid = (el_u + el_l) * 0.5
    w_r = sdf.smoothstep(R * 2.1, R * 1.4, r)
    w_az = sdf.smoothstep(1.6, 1.1, np.abs(az))
    upper = el >= mid
    w_up = 1.0 - sdf.smoothstep(el_u + 0.12, el_u + 0.95, el)
    w_lo = 1.0 - sdf.smoothstep(-(el_l - 0.1), -(el_l - 0.65), -el)
    delta = np.where(upper, -(el_u - el_c) * w_up, (el_c - el_l) * w_lo) * w_r * w_az
    el2 = el + delta
    rc = np.cos(el2)
    nd = np.stack([r * rc * np.sin(az), r * np.sin(el2), r * rc * np.cos(az)], 1)
    out[np.nonzero(sel)[0]] = nd - d
    return out


def jaw(mesh, c, angle):
    v = mesh['verts']
    sel = mesh['part'] == 1
    q = v - c.hp
    my = c.mouth[1] - c.hp[1]
    lat = np.maximum(0.0, np.abs(q[:, 0]) - 0.013)
    split = my + lat * 0.55
    band = 0.0007 + lat * 0.7
    w = sdf.smoothstep(band, -band, q[:, 1] - split)
    w *= sdf.smoothstep(-0.012, 0.028, q[:, 2])
    w *= np.where(q[:, 1] < -0.035, sdf.smoothstep(-0.105, -0.04, q[:, 1]), 1.0)
    w *= sel
    d = v - c.jaw_pivot
    return rotate_x(d, angle * w) - d


def mouth_shape(mesh, c, kind):
    v = mesh['verts']
    q = v - c.hp
    my = c.mouth[1] - c.hp[1]
    mz = c.mouth[2] - c.hp[2]
    sel = (mesh['part'] == 1).astype(float)
    ax = np.abs(q[:, 0])
    sgn = np.sign(q[:, 0])
    corner = np.exp(-(((ax - 0.021) / 0.013) ** 2 + ((q[:, 1] - my) / 0.013) ** 2 + ((q[:, 2] - mz + 0.004) / 0.016) ** 2))
    lips = np.exp(-((q[:, 0] / 0.024) ** 4 + ((q[:, 1] - my) / 0.011) ** 2 + ((q[:, 2] - mz) / 0.014) ** 2))
    out = np.zeros_like(v)
    if kind == 'Wide':
        out[:, 0] = sgn * 0.0042 * corner + q[:, 0] * 0.12 * lips
        out[:, 1] = 0.0012 * corner
        out[:, 2] = -0.0018 * corner
    else:
        out[:, 0] = -sgn * 0.0055 * corner - q[:, 0] * 0.22 * lips
        out[:, 1] = -(q[:, 1] - my) * 0.08 * lips
        out[:, 2] = 0.0045 * lips + 0.002 * corner
    return out * sel[:, None]


def shapes(mesh, c):
    res = {}
    if not c.monster:
        res['BlinkL'] = blink(mesh, c, 0)
        res['BlinkR'] = blink(mesh, c, 1)
    res['JawOpen'] = jaw(mesh, c, math.radians(14.0 if c.monster else 10.0))
    res['Wide'] = mouth_shape(mesh, c, 'Wide')
    res['Round'] = mouth_shape(mesh, c, 'Round')
    return res


if __name__ == '__main__':
    import sys
    look, P = load_rig(sys.argv[1])
    t = time.time()
    m = build(look, P)
    print(look, len(m['verts']), len(m['tris']), f'{time.time() - t:.1f}s')
    np.savez(sys.argv[2], **{k: v for k, v in m.items() if k not in ('ctx', 'shapes')})
