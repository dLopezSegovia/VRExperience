"""Same Shore - visual overhaul: prepares the new third-party models for Unity / Quest 3.

   blender -b --factory-startup -P process_new_models.py -- <ModelosNuevos VR dir> <Assets/SameShore/Art/Models/New>

 - Human (RigModels, personal/student use): applies the 0.01 import scale, scales to 1.78 m, faces -Y, decimates
   60k -> ~20k tris, builds a 15-bone armature at joints measured from the silhouette and skins it with
   Blender's heat weights (falls back to nearest-bone for unreached islands).
 - Hawksbill turtle (Sketchfab, rigged): the swim-cycle frame with the front flippers spread flat becomes the
   rest pose (the crawl pose on the sand), the cornea shell is removed, textures are extracted.
 - Seagull (Sketchfab, rigged): cleaned, textures extracted. The flight pose is the rest pose.
 - Beach kit (Rodin): only the boombox has a texture of its own; the other objects get material slots and
   projected UVs (umbrella panels, chair fabric/frame, cooler body/lid/handle, ball panels), are decimated and
   re-pivoted at the bottom centre.
"""
import bpy, bmesh, sys, os, math, shutil
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def drop_junk():
    for o in list(bpy.data.objects):
        if o.name.startswith("Icosphere") or o.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o)


def select_only(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


def export(path, objs):
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE",
                             use_mesh_modifiers=True, path_mode="STRIP", embed_textures=False)
    print("EXPORTED", path)


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def decimate(o, target):
    t = tris(o)
    if t <= target:
        return
    m = o.modifiers.new("dec", "DECIMATE")
    m.ratio = target / t
    m.use_collapse_triangulate = True
    select_only([o])
    bpy.ops.object.modifier_apply(modifier=m.name)
    print("DECIMATED", o.name, t, "->", tris(o))


def save_images(prefix):
    """Writes every image a material uses, named by the socket it feeds (albedo / normal / mrao...)."""
    done = {}
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        for n in m.node_tree.nodes:
            if n.type != "TEX_IMAGE" or n.image is None or n.image.size[0] == 0:
                continue
            role = "tex"
            for l in n.outputs[0].links:
                s = l.to_socket.name.lower()
                role = "albedo" if "base color" in s else "normal" if l.to_node.type == "NORMAL_MAP" else \
                       "rough" if "rough" in s else "metal" if "metal" in s else "occl" if "occl" in s else \
                       "sep" if l.to_node.type in ("SEPARATE_COLOR", "SEPRGB", "SEPARATE_RGB") else role
                if role == "sep":
                    outs = [ll.to_socket.name.lower() for o2 in l.to_node.outputs for ll in o2.links]
                    role = "mr" if any("rough" in x for x in outs) else "sep"
            name = f"{prefix}_{m.name.replace('.', '_')}_{role}"
            if n.image.name in done:
                continue
            done[n.image.name] = name
            img = n.image
            img.filepath_raw = os.path.join(OUT, name + ".png")
            img.file_format = "PNG"
            img.save()
            print("IMAGE", img.name, "->", name, img.size[:])


# ============================================================================================ human
def human():
    reset()
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Human", "UCYNCGX3HB4PNVXGKHHKI5C9B.fbx"))
    drop_junk()
    o = [o for o in bpy.data.objects if o.type == "MESH"][0]
    o.name = "HumanMesh"
    select_only([o])
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    zmin = min(v.co.z for v in o.data.vertices)
    zmax = max(v.co.z for v in o.data.vertices)
    k = 1.78 / (zmax - zmin)
    # faces -X in the file: turn to face -Y (Blender front), feet on z = 0, centred on the body axis
    M = Matrix.Rotation(math.radians(90), 4, "Z") @ Matrix.Scale(k, 4) @ Matrix.Translation((0, 0, -zmin))
    o.data.transform(M)
    cx = 0.02   # body axis (measured from the leg / torso / head silhouettes)
    o.data.transform(Matrix.Translation((-cx, 0, 0)))
    decimate(o, 20000)
    for p in o.data.polygons:
        p.use_smooth = True

    # joints (character's left = +X, facing -Y); measured from horizontal slices of the scaled mesh
    def P(x, y, z):
        return Vector((x - cx, y, z))
    J = {
        "hips": P(0.02, 0.02, 0.95), "neck": P(0.025, 0.02, 1.47), "headTop": P(0.04, -0.03, 1.78),
        "shoulder.L": P(0.19, 0.02, 1.42), "elbow.L": P(0.294, 0.05, 1.075), "wrist.L": P(0.36, 0.02, 0.88), "finger.L": P(0.41, 0.02, 0.69),
        "shoulder.R": P(-0.15, 0.0, 1.42), "elbow.R": P(-0.27, 0.0, 1.075), "wrist.R": P(-0.35, -0.06, 0.88), "finger.R": P(-0.40, -0.06, 0.71),
        "hip.L": P(0.113, 0.02, 0.9), "knee.L": P(0.105, 0.025, 0.5), "ankle.L": P(0.103, 0.07, 0.08), "toe.L": P(0.13, -0.13, 0.02),
        "hip.R": P(-0.073, 0.02, 0.9), "knee.R": P(-0.08, 0.025, 0.5), "ankle.R": P(-0.087, 0.07, 0.08), "toe.R": P(-0.11, -0.13, 0.02),
    }
    arm_data = bpy.data.armatures.new("HumanRig")
    arm = bpy.data.objects.new("HumanRig", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    select_only([arm])
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def bone(name, a, b, parent=None, connect=False):
        e = eb.new(name)
        e.head, e.tail = J[a], J[b]
        e.roll = 0
        if parent:
            e.parent = eb[parent]
            e.use_connect = connect
        return e
    bone("Hips", "hips", "neck")          # pelvis + spine in one segment (the avatar has one torso)
    bone("Head", "neck", "headTop", "Hips", True)
    for s in ("L", "R"):
        bone("UpperArm." + s, "shoulder." + s, "elbow." + s, "Hips")
        bone("Forearm." + s, "elbow." + s, "wrist." + s, "UpperArm." + s, True)
        bone("Hand." + s, "wrist." + s, "finger." + s, "Forearm." + s, True)
        bone("Thigh." + s, "hip." + s, "knee." + s, "Hips")
        bone("Shin." + s, "knee." + s, "ankle." + s, "Thigh." + s, True)
        bone("Foot." + s, "ankle." + s, "toe." + s, "Shin." + s, True)
    bpy.ops.object.mode_set(mode="OBJECT")

    select_only([o, arm])
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    # vertices the heat solver could not reach (separate islands): nearest bone segment
    groups = {g.index: g.name for g in o.vertex_groups}
    segs = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}

    def seg_dist(p, a, b):
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / max(1e-9, ab.dot(ab))))
        return (p - (a + ab * t)).length
    fixed = 0
    for v in o.data.vertices:
        if sum(g.weight for g in v.groups) > 1e-4:
            continue
        best = min(segs, key=lambda n: seg_dist(v.co, *segs[n]))
        o.vertex_groups[best].add([v.index], 1.0, "REPLACE")
        fixed += 1
    print("HUMAN unweighted vertices fixed:", fixed, "tris", tris(o))
    for name, (a, b) in segs.items():
        print("HUMANBONE", name, tuple(round(x, 4) for x in a), tuple(round(x, 4) for x in b))
    export(os.path.join(OUT, "Human_Rigged.fbx"), [arm, o])
    for f in ("texture.jpg", "texture_N.jpg"):
        shutil.copyfile(os.path.join(SRC, "Human", f), os.path.join(OUT, "Human_" + f.replace("texture", "albedo").replace("albedo_N", "normal")))


# ============================================================================================ turtle
def turtle():
    reset()
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, "model_50a_-_hawksbill_sea_turtle.glb"))
    drop_junk()
    save_images("Hawksbill")
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for m in list(meshes):
        if any(s.material and s.material.name == "outer" for s in m.material_slots):
            bpy.data.objects.remove(m)       # transparent cornea shell: would render as a white ball
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    # crawl pose = swim-cycle frame 6 (front flippers spread flat), applied as the rest pose
    bpy.context.scene.frame_set(6)
    for m in meshes:
        select_only([m])
        mod = next(md for md in m.modifiers if md.type == "ARMATURE")
        bpy.ops.object.modifier_copy(modifier=mod.name)
        bpy.ops.object.modifier_apply(modifier=m.modifiers[0].name)   # bake the pose into the mesh
    select_only([arm])
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    if arm.animation_data:
        arm.animation_data.action = None
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for m in meshes:
        for p in m.data.polygons:
            p.use_smooth = True
    export(os.path.join(OUT, "Hawksbill_Crawl.fbx"), [arm] + meshes)


# ============================================================================================ seagull
def gull():
    reset()
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, "seagull.glb"))
    drop_junk()
    save_images("Seagull")
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    for b in arm.data.bones:
        print("GULLBONE", b.name, tuple(round(x, 3) for x in arm.matrix_world @ b.head_local),
              tuple(round(x, 3) for x in arm.matrix_world @ b.tail_local), b.parent.name if b.parent else None)
    if arm.animation_data:
        arm.animation_data.action = None
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for m in meshes:
        for p in m.data.polygons:
            p.use_smooth = True
    export(os.path.join(OUT, "Seagull_Rigged.fbx"), [arm] + meshes)


# ============================================================================================ beach kit
def islands(bm):
    bm.faces.ensure_lookup_table()
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        st, isl = [f], []
        while st:
            x = st.pop()
            if x.index in seen:
                continue
            seen.add(x.index)
            isl.append(x)
            for e in x.edges:
                st.extend(e.link_faces)
        out.append(isl)
    return out


def kit_mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def kit():
    reset()
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "beach-kit", "source", "Beach kit Rodin.fbx"))
    drop_junk()
    objs = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    select_only(list(objs.values()))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    targets = {"Beach boombox": 7000, "Coolbox": 6000, "Beach chair": 5000, "Beach umbrella": 5400, "Beach ball": 960}
    for name, target in targets.items():
        o = objs[name]
        # pivot at the bottom centre
        vs = [v.co for v in o.data.vertices]
        mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        piv = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
        if name == "Beach umbrella":
            # the pole axis: centre of the lowest 10 cm of vertices
            low = [v for v in vs if v.z < mn.z + 0.1]
            piv = Vector((sum(v.x for v in low) / len(low), sum(v.y for v in low) / len(low), mn.z))
        o.data.transform(Matrix.Translation(-piv))
        o.location = (0, 0, 0)
        decimate(o, target)
        size = mx - mn
        print("KIT", name, "size", tuple(round(x, 3) for x in size), "tris", tris(o))
        if name == "Beach boombox":
            o.data.materials.clear()
            o.data.materials.append(kit_mat("Boombox"))
            continue
        bm = bmesh.new()
        bm.from_mesh(o.data)
        uv = bm.loops.layers.uv.verify()
        isl = islands(bm)
        isl.sort(key=lambda fs: -sum(f.calc_area() for f in fs))
        print("KIT", name, "islands", len(isl), [round(sum(f.calc_area() for f in fs), 3) for fs in isl[:6]])
        h = size.z
        o.data.materials.clear()
        if name == "Beach umbrella":
            # slot 0 canopy (panels around the axis), slot 1 pole and tips
            for m in ("UmbrellaCanopy", "UmbrellaPole"):
                o.data.materials.append(kit_mat(m))
            for f in bm.faces:
                c = f.calc_center_median()
                pole = Vector((c.x, c.y)).length < 0.12 and c.z < h * 0.8
                f.material_index = 1 if pole else 0
                for l in f.loops:
                    p = l.vert.co
                    a = (math.atan2(p.y, p.x) / (2 * math.pi)) % 1.0
                    # avoid the seam wrap inside a face
                    if f.calc_center_median().x < 0 and abs(p.y) < 1e-4:
                        a = 0.5
                    l[uv].uv = (a * 8.0, Vector((p.x, p.y)).length)
        elif name == "Beach chair":
            for m in ("ChairFrame", "ChairFabric"):
                o.data.materials.append(kit_mat(m))
            # one connected mesh: the sling lies between the side tubes (|x| < 0.47 of the 0.63 half-width)
            for f in bm.faces:
                c = f.calc_center_median()
                f.material_index = 1 if abs(c.x) < size.x * 0.37 and c.z > h * 0.12 else 0
                for l in f.loops:
                    p = l.vert.co
                    l[uv].uv = (p.x / max(size.x, 1e-3) * 3.0, (p.y + p.z) * 1.5)
        elif name == "Coolbox":
            for m in ("CoolerBody", "CoolerLid", "CoolerHandle"):
                o.data.materials.append(kit_mat(m))
            # one connected mesh: tub below, wider lid band from 43 % to 78 % of the height, handle above
            for f in bm.faces:
                c = f.calc_center_median()
                f.material_index = 2 if c.z > h * 0.79 else 1 if c.z > h * 0.43 else 0
                for l in f.loops:
                    p = l.vert.co
                    n = f.normal
                    l[uv].uv = (p.y, p.z) if abs(n.x) > max(abs(n.y), abs(n.z)) else (p.x, p.z) if abs(n.y) > abs(n.z) else (p.x, p.y)
        elif name == "Beach ball":
            o.data.materials.append(kit_mat("BeachBall"))
            cz = h / 2
            for f in bm.faces:
                for l in f.loops:
                    p = l.vert.co
                    a = (math.atan2(p.y, p.x) / (2 * math.pi)) % 1.0
                    if f.calc_center_median().x < 0 and abs(p.y) < 1e-4:
                        a = 0.5
                    l[uv].uv = (a, (p.z - cz) / h + 0.5)
        bm.to_mesh(o.data)
        bm.free()
        for p in o.data.polygons:
            p.use_smooth = True
    for name in targets:
        o = objs[name]
        o.name = name.replace("Beach ", "Beach").replace(" ", "")
        export(os.path.join(OUT, "Kit_" + o.name + ".fbx"), [o])
    for f in ("texture_diffuse.png", "texture_normal.png", "texture_metallic.png", "texture_roughness.png"):
        shutil.copyfile(os.path.join(SRC, "beach-kit", "textures", f), os.path.join(OUT, "Boombox_" + f.replace("texture_", "")))


STEPS = argv[2].split(",") if len(argv) > 2 else ["human", "turtle", "gull", "kit"]
for step in [globals()[n] for n in STEPS]:
    try:
        step()
    except Exception as e:
        import traceback
        traceback.print_exc()
        print("STEP FAILED", step.__name__, e)
