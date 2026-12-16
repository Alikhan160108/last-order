import os
import sys
import gzip
import math
import struct
import time

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sdf
import design as D
import generate as G
import hair as HAIR

RATIOS = {0: 0.18, 1: 0.24, 2: 0.2}
LOOK_RATIO = {'Monster': 0.85}


def arg(name, default=None):
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for i, a in enumerate(argv):
        if a == name and i + 1 < len(argv):
            return argv[i + 1]
        if a == name:
            return True
    return default


def log(*a):
    print('[chars]', *a, flush=True)


def u2b(v):
    return v[:, [0, 2, 1]]


def make_mesh(name, verts_u, faces_u):
    me = bpy.data.meshes.new(name)
    vb = u2b(verts_u).astype(np.float32)
    faces = faces_u[:, ::-1].astype(np.int32)
    k = faces.shape[1]
    me.vertices.add(len(vb))
    me.vertices.foreach_set('co', vb.ravel())
    me.loops.add(faces.size)
    me.loops.foreach_set('vertex_index', faces.ravel())
    me.polygons.add(len(faces))
    me.polygons.foreach_set('loop_start', np.arange(0, faces.size, k, dtype=np.int32))
    me.update()
    me.validate()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def read_mesh(obj, evaluated=True):
    dg = bpy.context.evaluated_depsgraph_get()
    src = obj.evaluated_get(dg) if evaluated else obj
    me = src.to_mesh()
    me.calc_loop_triangles()
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get('co', co)
    tri = np.empty(len(me.loop_triangles) * 3, dtype=np.int32)
    me.loop_triangles.foreach_get('vertices', tri)
    src.to_mesh_clear()
    return u2b(co.reshape(-1, 3).astype(np.float64)), tri.reshape(-1, 3)[:, ::-1].copy()


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def sculpts(look, P):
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
    for s in [body, head] + hands:
        s.prepare()
    return c, [(body, G.CELLS['body'], 0, None), (head, G.CELLS['head'], 1, body),
               (hands[0], G.CELLS['hand'], 2, body), (hands[1], G.CELLS['hand'], 2, body)]


def generate(look, P, ratio_scale=1.0):
    c, parts = sculpts(look, P)
    V, T, part, col, info, bones, wts, nrm, mats_all = [], [], [], [], [], [], [], [], []
    base = 0
    only = arg('--parts')
    for i, (sc, cell, pid, cull) in enumerate(parts):
        if only and str(pid) not in only.split(','):
            continue
        v, q = G.part_mesh(sc, cell, cull, log)
        obj = make_mesh(f'{look}_part{i}', v, q)
        mod = obj.modifiers.new('dec', 'DECIMATE')
        mod.ratio = min(1.0, RATIOS[pid] * ratio_scale)
        v, t = read_mesh(obj)
        bpy.data.objects.remove(obj, do_unlink=True)
        log(f'  decimated part {i}: verts={len(v)} tris={len(t)}')
        mats = sc.materials(v, cell * 0.45, D.NMAT)
        color = np.zeros((len(v), 4))
        for m in range(D.NMAT):
            w = mats[:, m]
            sel = w > 0
            if sel.any():
                color[sel] += D.vertex_color(look, m, v[sel], c.hp, pid) * w[sel, None]
        dominant = mats.argmax(axis=1)
        mt = np.array([D.MAT_TYPE(m) for m in range(D.NMAT)])[dominant]
        mats_all.append(dominant)
        bi, bw = sdf.top4(sc.bone_weights(v, D.NBONES))
        n = sc.gradient(v, cell * 0.35)
        mn = sdf.vertex_normals(v, t)
        bad = np.einsum('ij,ij->i', n, mn) < 0.2
        n[bad] = mn[bad]
        V.append(v)
        T.append(t + base)
        part.append(np.full(len(v), pid))
        col.append(color)
        info.append(np.stack([np.ones(len(v)), mt], 1))
        bones.append(bi)
        wts.append(bw)
        nrm.append(n)
        base += len(v)
    if not arg('--no-hair'):
        t0 = time.time()
        hv, ht, hn, hc = HAIR.strands(c, parts[1][0], look)
        for bro in (HAIR.brows(c, parts[1][0], look), HAIR.moustache(c, parts[1][0], look)):
            if bro is None:
                continue
            ht = np.concatenate([ht, bro[1] + len(hv)])
            hv = np.concatenate([hv, bro[0]])
            hn = np.concatenate([hn, bro[2]])
            hc = np.concatenate([hc, bro[3]])
        V.append(hv)
        T.append(ht + base)
        part.append(np.full(len(hv), 3))
        mats_all.append(np.full(len(hv), D.MHair))
        col.append(hc)
        info.append(np.stack([np.ones(len(hv)), np.full(len(hv), 2.0)], 1))
        bi = np.zeros((len(hv), 4), dtype=np.int32)
        bi[:, 0] = D.BHead
        bw = np.zeros((len(hv), 4))
        bw[:, 0] = 1
        bones.append(bi)
        wts.append(bw)
        nrm.append(hn)
        base += len(hv)
        log(f'  hair verts={len(hv)} {time.time() - t0:.1f}s')
    mesh = dict(verts=np.concatenate(V), tris=np.concatenate(T), part=np.concatenate(part), color=np.concatenate(col),
                info=np.concatenate(info), bones=np.concatenate(bones), weights=np.concatenate(wts), normals=np.concatenate(nrm), mat=np.concatenate(mats_all))
    return c, mesh


def bake_ao(mesh, samples):
    obj = make_mesh('ao_bake', mesh['verts'], mesh['tris'])
    me = obj.data
    attr = me.color_attributes.new('ao', 'FLOAT_COLOR', 'POINT')
    me.color_attributes.active_color = attr
    mat = bpy.data.materials.new('ao_mat')
    me.materials.append(mat)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    if scene.world is None:
        scene.world = bpy.data.worlds.new('w')
    scene.world.light_settings.distance = 0.12
    bpy.context.view_layer.update()
    for o in list(scene.objects):
        if o is not None and o != obj:
            o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    t = time.time()
    bpy.ops.object.bake(type='AO', target='VERTEX_COLORS', use_clear=True)
    data = np.empty(len(me.vertices) * 4, dtype=np.float32)
    me.color_attributes['ao'].data.foreach_get('color', data)
    bpy.data.objects.remove(obj, do_unlink=True)
    ao = data.reshape(-1, 4)[:, 0].astype(np.float64)
    log(f'  ao baked {time.time() - t:.1f}s mean={ao.mean():.3f}')
    return ao


def finish(c, mesh, ao):
    ao = np.clip(ao, 0.0, 1.0)
    ao = 0.25 + 0.75 * ao
    col = mesh['color']
    col[:, 0] *= 1 + (ao - 1) * 0.35
    col[:, 1] *= 1 + (ao - 1) * 0.4
    col[:, 2] *= 1 + (ao - 1) * 0.42
    dark = np.isin(mesh['mat'], [D.MMouth, D.MSocket])
    col[dark, :3] *= ao[dark, None]
    mesh['info'][:, 0] = ao
    mesh['shapes'] = G.shapes(mesh, c)
    base_n = sdf.vertex_normals(mesh['verts'], mesh['tris'])
    mesh['shape_normals'] = {}
    for k, d in mesh['shapes'].items():
        moved = np.linalg.norm(d, axis=1) > 1e-7
        dn = np.zeros_like(d)
        if moved.any():
            dn = sdf.vertex_normals(mesh['verts'] + d, mesh['tris']) - base_n
            dn[~moved] = 0
        mesh['shape_normals'][k] = dn


def export(c, mesh, path):
    v = mesh['verts']
    n = len(v)
    out = bytearray()
    out += b'LOH2'
    out += struct.pack('<iii', n, len(mesh['tris']), len(mesh['shapes']))
    out += v.astype('<f4').tobytes()
    out += mesh['normals'].astype('<f4').tobytes()
    out += mesh['color'].astype('<f4').tobytes()
    out += mesh['info'].astype('<f4').tobytes()
    out += mesh['bones'].astype('<i4').tobytes()
    out += mesh['weights'].astype('<f4').tobytes()
    out += mesh['tris'].astype('<i4').tobytes()
    for name, d in mesh['shapes'].items():
        b = name.encode('utf-8')
        out += struct.pack('<i', len(b)) + b
        out += d.astype('<f4').tobytes()
        out += mesh['shape_normals'][name].astype('<f4').tobytes()
    out += struct.pack('<i', len(c.eyes))
    for e, r in c.eyes:
        out += struct.pack('<4f', e[0], e[1], e[2], r)
    sole = float(v[:, 1].min())
    top = float(v[:, 1].max())
    ankle = float((c.P[D.BFt(0)][1] + c.P[D.BFt(1)][1]) * 0.5)
    out += struct.pack('<3f', sole, top, ankle)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with gzip.open(path, 'wb', compresslevel=6) as f:
        f.write(bytes(out))
    log(f'  exported {path} verts={n} tris={len(mesh["tris"])} size={os.path.getsize(path) // 1024}KB sole={sole:.3f} top={top:.3f}')


def preview_material():
    mat = bpy.data.materials.new('preview')
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    col = nt.nodes.new('ShaderNodeAttribute')
    col.attribute_name = 'col'
    skin = nt.nodes.new('ShaderNodeAttribute')
    skin.attribute_name = 'skin'
    rough = nt.nodes.new('ShaderNodeMath')
    rough.operation = 'MULTIPLY_ADD'
    rough.inputs[1].default_value = -0.75
    rough.inputs[2].default_value = 0.95
    nt.links.new(col.outputs['Color'], bsdf.inputs['Base Color'])
    nt.links.new(col.outputs['Alpha'], rough.inputs[0])
    nt.links.new(rough.outputs[0], bsdf.inputs['Roughness'])
    sss = nt.nodes.new('ShaderNodeMath')
    sss.operation = 'MULTIPLY'
    sss.inputs[1].default_value = 0.35
    nt.links.new(skin.outputs['Fac'], sss.inputs[0])
    nt.links.new(sss.outputs[0], bsdf.inputs['Subsurface Weight'])
    bsdf.inputs['Subsurface Radius'].default_value = (1.0, 0.35, 0.2)
    bsdf.inputs['Subsurface Scale'].default_value = 0.004
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return mat


def eye_material(iris, monster):
    mat = bpy.data.materials.new('eye')
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    nt.links.new(tc.outputs['Object'], sep.inputs[0])
    nt.links.new(sep.outputs['Y'], ramp.inputs[0])
    el = ramp.color_ramp.elements
    sclera = (0.62, 0.55, 0.45, 1) if monster else (0.78, 0.74, 0.7, 1)
    el[0].position = 0.0
    el[0].color = sclera
    el[1].position = 0.86
    el[1].color = sclera
    e = el.new(0.875)
    e.color = (*iris, 1)
    e = el.new(0.955)
    e.color = (iris[0] * 0.5, iris[1] * 0.5, iris[2] * 0.5, 1)
    e = el.new(0.965 if not monster else 0.99)
    e.color = (0.01, 0.01, 0.01, 1)
    nt.links.new(ramp.outputs[0], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.08
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return mat


def preview(c, mesh, look, outdir):
    clear_scene()
    obj = make_mesh(look, mesh['verts'], mesh['tris'])
    me = obj.data
    a = me.color_attributes.new('col', 'FLOAT_COLOR', 'POINT')
    a.data.foreach_set('color', mesh['color'].astype(np.float32).ravel())
    s = me.attributes.new('skin', 'FLOAT', 'POINT')
    s.data.foreach_set('value', (mesh['info'][:, 1] == 0).astype(np.float32))
    me.normals_split_custom_set_from_vertices(u2b(mesh['normals']).astype(np.float32).tolist())
    me.materials.append(preview_material())
    obj.shape_key_add(name='Basis')
    for k, d in mesh['shapes'].items():
        sk = obj.shape_key_add(name=k)
        sk.data.foreach_set('co', u2b(mesh['verts'] + d).astype(np.float32).ravel())
    irises = {'Sasha': (0.1, 0.045, 0.02), 'Arkady': (0.13, 0.2, 0.25), 'Monster': (0.5, 0.45, 0.2)}
    emat = eye_material(irises[look], c.monster)
    for e, r in c.eyes:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=1.0)
        eye = bpy.context.active_object
        eye.location = Vector(u2b(e[None])[0])
        eye.scale = (r, r, r)
        bpy.ops.object.shade_smooth()
        eye.data.materials.append(emat)

    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = int(arg('--samples', 64))
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 900
    scene.render.resolution_y = 900
    scene.view_settings.view_transform = 'AgX'
    world = scene.world or bpy.data.worlds.new('w')
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (0.05, 0.045, 0.04, 1)
    world.node_tree.nodes['Background'].inputs[1].default_value = 1.0

    def light(name, kind, loc, energy, color, size=0.5):
        ld = bpy.data.lights.new(name, kind)
        ld.energy = energy
        ld.color = color
        if kind == 'AREA':
            ld.size = size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        target = Vector(u2b(c.hp[None])[0]) + Vector((0, 0, 0.05))
        lo.rotation_euler = (target - lo.location).to_track_quat('-Z', 'Y').to_euler()
        return lo
    hb = Vector(u2b(c.hp[None])[0])
    light('key', 'AREA', hb + Vector((-0.9, 1.2, 0.6)), 120, (1.0, 0.88, 0.75), 0.8)
    light('fill', 'AREA', hb + Vector((1.2, 1.0, 0.1)), 35, (0.75, 0.82, 1.0), 1.0)
    light('rim', 'AREA', hb + Vector((0.5, -1.2, 0.5)), 90, (0.9, 0.9, 1.0), 0.6)
    light('low', 'AREA', hb + Vector((0.0, 2.0, -1.3)), 60, (1.0, 0.9, 0.8), 1.5)

    cam_data = bpy.data.cameras.new('cam')
    cam = bpy.data.objects.new('cam', cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    def shot(name, eye_u, target_u, lens, keys=None):
        for kb in obj.data.shape_keys.key_blocks[1:]:
            kb.value = (keys or {}).get(kb.name, 0.0)
        e = Vector(u2b(np.asarray(eye_u)[None])[0])
        t = Vector(u2b(np.asarray(target_u)[None])[0])
        cam.location = e
        cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler()
        cam_data.lens = lens
        cam_data.clip_start = 0.01
        scene.render.filepath = os.path.join(outdir, f'{look}_{name}.png')
        bpy.ops.render.render(write_still=True)
        log('  render', scene.render.filepath)

    hp = c.hp
    face = hp + np.array([0, 0.065, 0.06])
    which = arg('--shots', 'face,three,side,body,blink,talk').split(',')
    if 'face' in which:
        shot('face', face + np.array([0.0, 0.0, 0.62]), face, 85)
    if 'three' in which:
        shot('three', face + np.array([0.36, 0.04, 0.5]), face, 85)
    if 'side' in which:
        shot('side', face + np.array([0.62, 0.0, -0.02]), face - np.array([0, 0, 0.03]), 85)
    if 'blink' in which:
        shot('blink', face + np.array([0.06, 0.01, 0.45]), face + np.array([0, 0.005, 0]), 85, {'BlinkL': 1.0, 'BlinkR': 1.0})
    if 'talk' in which:
        shot('talk', face + np.array([0.06, -0.01, 0.45]), face + np.array([0, -0.03, 0]), 85, {'JawOpen': 1.0, 'Wide': 0.4})
    if 'body' in which:
        mid = np.array([hp[0], hp[1] * 0.52, hp[2]])
        shot('body', mid + np.array([1.2, 0.25, 3.4]), mid, 50)
        shot('back', mid + np.array([-1.0, 0.3, -3.4]), mid, 50)
    if 'profile' in which:
        mid = np.array([hp[0], hp[1] * 0.75, hp[2]])
        shot('profile', mid + np.array([2.2, 0.1, 0.0]), mid, 50)
    if 'hand' in which:
        h = c.P[D.BFi(1)]
        shot('hand', h + np.array([0.25, 0.05, 0.3]), h + np.array([0, -0.05, 0]), 70)


def main():
    looks = arg('--looks', 'Sasha,Arkady,Monster').split(',')
    out = arg('--out', os.path.join(HERE, 'out'))
    prev = arg('--preview')
    scale = float(arg('--ratio', 1.0))
    for look in looks:
        t = time.time()
        clear_scene()
        _, P = G.load_rig(os.path.join(HERE, 'rigs', f'rig_{look}.json'))
        log(look)
        cache = arg('--cache')
        cached = os.path.join(cache, f'{look}.npz') if cache else None
        if cached and arg('--reuse') and os.path.exists(cached):
            c, _ = sculpts(look, P)
            data = np.load(cached)
            mesh = {k: data[k] for k in data.files}
            log('  reused', cached)
        else:
            c, mesh = generate(look, P, scale * LOOK_RATIO.get(look, 1.0))
            if cached:
                os.makedirs(cache, exist_ok=True)
                np.savez(cached, **mesh)
        ao = bake_ao(mesh, int(arg('--ao', 32)))
        finish(c, mesh, ao)
        if not arg('--no-export'):
            export(c, mesh, os.path.join(out, f'Human_{look}.bin.gz'))
        if prev:
            preview(c, mesh, look, prev)
        log(f'{look} done {time.time() - t:.1f}s')


main()
