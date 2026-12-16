"""
Toykit: shared building blocks for the Toypocalypse toys, run inside Blender (4.5 LTS).

- Palette: one shared palette texture for all toys (GDD art style). Every face samples the center of one
  swatch cell, so the whole cast shares one texture and one material.
- ToyModel: faceted low-poly primitives (beveled boxes, cylinders, spheres, tori, springs). Every part is
  rigidly bound to one bone (weight 1), like the separate pieces of a real toy. Parts are joined into one
  skinned mesh at the end, so a toy is one draw call per material.
- Rig and clip helpers: bones are given in armature space; poses are written as world-space intents
  (move forward, pitch forward, ...) and converted to bone-local values, so clips read like the motion.
- Export: one FBX with mesh, armature and every action as its own take, plus preview renders.

World convention while building: Z is up, the toy looks along -Y, its left side is +X.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

FORWARD = Vector((0.0, -1.0, 0.0))
UP = Vector((0.0, 0.0, 1.0))
LEFT = Vector((1.0, 0.0, 0.0))

# Rotation axes for pose intents. Positive angles: PITCH leans the top of a bone forward, YAW turns it to the
# toy's left, SIDE tips the top towards +X (the toy's left side).
PITCH = (1.0, 0.0, 0.0)
YAW = (0.0, 0.0, 1.0)
SIDE = (0.0, 1.0, 0.0)


# --------------------------------------------------------------------------------------------------------------
# Palette
# --------------------------------------------------------------------------------------------------------------

class Palette:
    """Named color cells on a square texture. Cell index 0 is bottom left, rows go up (UV origin)."""

    def __init__(self, columns, cell_pixels, swatches):
        # swatches: name -> (index, (r, g, b) in sRGB 0..1, glow)
        self.columns = columns
        self.cell_pixels = cell_pixels
        self.swatches = swatches

    @property
    def size(self):
        return self.columns * self.cell_pixels

    def uv(self, name):
        index = self.swatches[name][0]
        column = index % self.columns
        row = index // self.columns
        return ((column + 0.5) / self.columns, (row + 0.5) / self.columns)

    def is_glow(self, name):
        return self.swatches[name][2]

    def create_image(self, path):
        size = self.size
        image = bpy.data.images.new("ToyPalette", size, size, alpha=False)
        pixels = [0.0] * (size * size * 4)
        for i in range(size * size):
            pixels[i * 4 + 3] = 1.0

        for name, (index, color, _) in self.swatches.items():
            column = index % self.columns
            row = index // self.columns
            for y in range(row * self.cell_pixels, (row + 1) * self.cell_pixels):
                for x in range(column * self.cell_pixels, (column + 1) * self.cell_pixels):
                    offset = (y * size + x) * 4
                    pixels[offset] = color[0]
                    pixels[offset + 1] = color[1]
                    pixels[offset + 2] = color[2]

        image.pixels[:] = pixels
        os.makedirs(os.path.dirname(path), exist_ok=True)
        image.filepath_raw = path
        image.file_format = "PNG"
        image.save()
        return image


def toy_materials(image, glow_strength):
    """'Toy' (palette) and 'ToyGlow' (palette plus emission). Unity maps them to its own materials by name."""

    def make(name, emission):
        material = bpy.data.materials.new(name)
        material.use_nodes = True
        nodes = material.node_tree.nodes
        links = material.node_tree.links
        bsdf = nodes.get("Principled BSDF")
        texture = nodes.new("ShaderNodeTexImage")
        texture.image = image
        texture.interpolation = "Closest"
        links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.75
        if emission > 0.0:
            links.new(texture.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = emission
        return material

    return make("Toy", 0.0), make("ToyGlow", glow_strength)


# --------------------------------------------------------------------------------------------------------------
# Geometry
# --------------------------------------------------------------------------------------------------------------

def rotation(*steps):
    """Rotation matrix (3x3) from (axis, degrees) steps applied in order, axes in world space."""
    result = Matrix.Identity(3)
    for axis, degrees in steps:
        result = Matrix.Rotation(math.radians(degrees), 3, Vector(axis)) @ result
    return result


def track(direction):
    """Rotation (3x3) that turns +Z onto direction."""
    direction = Vector(direction).normalized()
    up = "X" if abs(direction.dot(Vector((0.0, 1.0, 0.0)))) > 0.9 else "Y"
    return direction.to_track_quat("Z", up).to_matrix()


def hull_bmesh(points):
    """Convex hull of the points as a faceted solid; coplanar triangles merge into one facet."""
    bm = bmesh.new()
    verts = [bm.verts.new(Vector(p)) for p in points]
    result = bmesh.ops.convex_hull(bm, input=verts)
    loose = [v for v in result["geom_interior"] + result["geom_unused"] if isinstance(v, bmesh.types.BMVert)]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1.0), verts=list(bm.verts), edges=list(bm.edges))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    return bm


def surface_rotation(normal, spin=0.0):
    """Rotation (3x3) for a part lying on a surface: local -Y along the normal, local X horizontal,
    then spun by spin degrees around the normal."""
    n = Vector(normal).normalized()
    tangent = Vector((0.0, 0.0, 1.0)).cross(n)
    tangent = Vector((1.0, 0.0, 0.0)) if tangent.length < 1e-4 else tangent.normalized()
    up = n.cross(tangent)
    basis = Matrix((tangent, -n, up)).transposed()
    return basis @ Matrix.Rotation(math.radians(spin), 3, Vector((0.0, 1.0, 0.0)))


class ToyModel:
    """Collects rigid, palette-colored parts. Every part belongs to one bone."""

    def __init__(self, name, palette, materials, collection):
        self.name = name
        self.palette = palette
        self.materials = materials
        self.collection = collection
        self.parts = []

    # -- primitives ------------------------------------------------------------------------------------------

    def box(self, bone, color, size, center, rot=None, bevel=0.0, offset=(0.0, 0.0, 0.0), taper=0.0, face_color=None):
        """Chamfered box. taper narrows the top in X (0.2 = top 20 % narrower; negative widens it)."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
        if taper != 0.0:
            for vertex in bm.verts:
                t = vertex.co.z / size[2] + 0.5
                vertex.co.x *= 1.0 - taper * t
        self._bevel(bm, bevel, min(size))
        self._place(bm, center, rot, offset)
        return self._finish(bm, bone, color, face_color)

    def hull(self, bone, color, points, center, rot=None, face_color=None):
        """Faceted solid from the convex hull of points (relative to center)."""
        bm = hull_bmesh(points)
        self._place(bm, center, rot)
        return self._finish(bm, bone, color, face_color)

    def ring(self, bone, color, outer, inner, thickness, center, axis=(0.0, 0.0, 1.0), segments=12):
        """Flat washer: the bow of a wind-up key, joint plates."""
        bm = bmesh.new()
        layers = []
        for z in (-thickness * 0.5, thickness * 0.5):
            outer_ring = []
            inner_ring = []
            for i in range(segments):
                angle = 2.0 * math.pi * i / segments
                direction = Vector((math.cos(angle), math.sin(angle), 0.0))
                outer_ring.append(bm.verts.new(direction * outer + Vector((0.0, 0.0, z))))
                inner_ring.append(bm.verts.new(direction * inner + Vector((0.0, 0.0, z))))
            layers.append((outer_ring, inner_ring))
        (bottom_outer, bottom_inner), (top_outer, top_inner) = layers
        for i in range(segments):
            k = (i + 1) % segments
            bm.faces.new((top_outer[i], top_outer[k], top_inner[k], top_inner[i]))
            bm.faces.new((bottom_outer[k], bottom_outer[i], bottom_inner[i], bottom_inner[k]))
            bm.faces.new((bottom_outer[i], bottom_outer[k], top_outer[k], top_outer[i]))
            bm.faces.new((bottom_inner[k], bottom_inner[i], top_inner[i], top_inner[k]))
        self._place(bm, center, track(axis))
        return self._finish(bm, bone, color)

    def box_between(self, bone, color, start, end, width, depth, bevel=0.0):
        start = Vector(start)
        end = Vector(end)
        length = (end - start).length
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector((width, depth, length)), verts=bm.verts)
        self._bevel(bm, bevel, min(width, depth, length))
        self._place(bm, (start + end) * 0.5, track(end - start))
        return self._finish(bm, bone, color)

    def cylinder(self, bone, color, radius, depth, center, axis=(0.0, 0.0, 1.0), segments=8, radius_top=None,
                 bevel=0.0, scale=(1.0, 1.0, 1.0), face_front=False):
        bm = bmesh.new()
        top = radius if radius_top is None else radius_top
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                              radius2=top, depth=depth)
        if face_front:
            # Put a flat side (not an edge) at the front, so panels and rivets sit on a face.
            bmesh.ops.rotate(bm, cent=Vector(), matrix=Matrix.Rotation(math.pi / segments, 3, "Z"), verts=bm.verts)
        bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
        self._bevel(bm, bevel, min(radius, top if top > 0.0 else radius, depth))
        self._place(bm, center, track(axis))
        return self._finish(bm, bone, color)

    def cone(self, bone, color, radius, depth, center, axis=(0.0, 0.0, 1.0), segments=6):
        """Pointed cone; the tip points along axis."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                              radius2=0.0, depth=depth)
        self._place(bm, center, track(axis))
        return self._finish(bm, bone, color)

    def sphere(self, bone, color, radii, center, segments=8, rings=6, rot=None, face_color=None):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
        bmesh.ops.scale(bm, vec=Vector(radii), verts=bm.verts)
        self._place(bm, center, rot)
        return self._finish(bm, bone, color, face_color)

    def gem(self, bone, color, radius, center, subdivisions=1):
        """Low icosphere: rivets, knobs, tails."""
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
        self._place(bm, center)
        return self._finish(bm, bone, color)

    def torus(self, bone, color, major, minor, center, axis=(0.0, 0.0, 1.0), segments=10, sides=5):
        bm = bmesh.new()
        rings = []
        for i in range(segments):
            angle = 2.0 * math.pi * i / segments
            radial = Vector((math.cos(angle), math.sin(angle), 0.0))
            ring = []
            for j in range(sides):
                phi = 2.0 * math.pi * j / sides
                position = radial * (major + minor * math.cos(phi)) + Vector((0.0, 0.0, minor * math.sin(phi)))
                ring.append(bm.verts.new(position))
            rings.append(ring)
        for i in range(segments):
            a = rings[i]
            b = rings[(i + 1) % segments]
            for j in range(sides):
                k = (j + 1) % sides
                bm.faces.new((a[j], b[j], b[k], a[k]))
        self._place(bm, center, track(axis))
        return self._finish(bm, bone, color)

    def spring(self, bone, color, start, end, coil_radius, wire_radius, turns, steps_per_turn=10, sides=5):
        """Coil spring from start to end."""
        start = Vector(start)
        end = Vector(end)
        length = (end - start).length
        bm = bmesh.new()
        count = int(turns * steps_per_turn)
        rings = []
        for i in range(count + 1):
            t = i / count
            angle = 2.0 * math.pi * turns * t
            radial = Vector((math.cos(angle), math.sin(angle), 0.0))
            center = radial * coil_radius + Vector((0.0, 0.0, length * t))
            tangent = Vector((-math.sin(angle) * 2.0 * math.pi * turns * coil_radius,
                              math.cos(angle) * 2.0 * math.pi * turns * coil_radius, length)).normalized()
            binormal = tangent.cross(radial).normalized()
            normal = binormal.cross(tangent).normalized()
            ring = []
            for j in range(sides):
                phi = 2.0 * math.pi * j / sides
                ring.append(bm.verts.new(center + (normal * math.cos(phi) + binormal * math.sin(phi)) * wire_radius))
            rings.append(ring)
        for i in range(count):
            a = rings[i]
            b = rings[i + 1]
            for j in range(sides):
                k = (j + 1) % sides
                bm.faces.new((a[j], a[k], b[k], b[j]))
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
        self._place(bm, start, track(end - start))
        return self._finish(bm, bone, color)

    # -- internals -------------------------------------------------------------------------------------------

    @staticmethod
    def _bevel(bm, bevel, smallest):
        if bevel <= 0.0:
            return
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, smallest * 0.4), segments=1, profile=0.5,
                        affect="EDGES", clamp_overlap=True)

    @staticmethod
    def _place(bm, center, rot=None, offset=(0.0, 0.0, 0.0)):
        rot = Matrix.Identity(3) if rot is None else rot
        center = Vector(center) + rot @ Vector(offset)
        matrix = Matrix.Translation(center) @ rot.to_4x4()
        bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)

    def _finish(self, bm, bone, color, face_color=None):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        uv_layer = bm.loops.layers.uv.new("UVMap")
        for face in bm.faces:
            swatch = face_color(face) if face_color is not None else color
            face.material_index = 1 if self.palette.is_glow(swatch) else 0
            face.smooth = False
            uv = self.palette.uv(swatch)
            for loop in face.loops:
                loop[uv_layer].uv = uv

        mesh = bpy.data.meshes.new(f"{self.name}_part")
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(self.materials[0])
        mesh.materials.append(self.materials[1])
        obj = bpy.data.objects.new(mesh.name, mesh)
        self.collection.objects.link(obj)
        group = obj.vertex_groups.new(name=bone)
        group.add(list(range(len(mesh.vertices))), 1.0, "REPLACE")
        self.parts.append(obj)
        return obj

    def join(self):
        """Joins all parts into one mesh object named after the toy."""
        view_layer = bpy.context.view_layer
        for obj in view_layer.objects:
            obj.select_set(False)
        for part in self.parts:
            part.select_set(True)
        view_layer.objects.active = self.parts[0]
        bpy.ops.object.join()
        joined = view_layer.objects.active
        joined.name = self.name
        joined.data.name = self.name
        joined.select_set(False)
        return joined


# --------------------------------------------------------------------------------------------------------------
# Rig
# --------------------------------------------------------------------------------------------------------------

def build_armature(name, bones, collection):
    """bones: list of (name, head, tail, parent or None) in armature space (= world, armature at origin)."""
    data = bpy.data.armatures.new(name)
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    view_layer = bpy.context.view_layer
    view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    edit_bones = {}
    for bone_name, head, tail, parent in bones:
        bone = data.edit_bones.new(bone_name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        bone.roll = 0.0
        bone.use_deform = True
        bone.use_connect = False
        if parent is not None:
            bone.parent = edit_bones[parent]
        edit_bones[bone_name] = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.select_set(False)
    for pose_bone in obj.pose.bones:
        pose_bone.rotation_mode = "QUATERNION"
    return obj


def bind(mesh_obj, armature_obj):
    mesh_obj.parent = armature_obj
    modifier = mesh_obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = armature_obj


def stretch_to(armature_obj, bone, target_bone):
    """The bone always reaches the target bone's head (springs between hips and feet)."""
    pose_bone = armature_obj.pose.bones[bone]
    constraint = pose_bone.constraints.new("STRETCH_TO")
    constraint.target = armature_obj
    constraint.subtarget = target_bone
    constraint.volume = "NO_VOLUME"
    constraint.keep_axis = "PLANE_X"
    constraint.rest_length = armature_obj.data.bones[bone].length


class Clips:
    """Writes actions with world-space pose intents."""

    def __init__(self, armature_obj, fps):
        self.armature = armature_obj
        self.fps = fps
        self.action = None
        if armature_obj.animation_data is None:
            armature_obj.animation_data_create()

    def begin(self, name, length):
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        action.use_frame_range = True
        action.frame_start = 0
        action.frame_end = length
        self.armature.animation_data.action = action
        self.action = action
        # Every bone starts at rest, so a clip never inherits a pose from another clip.
        for pose_bone in self.armature.pose.bones:
            self._key(pose_bone, 0, Vector(), Quaternion(), Vector((1.0, 1.0, 1.0)))
        return action

    def pose(self, frame, bone, move=(0.0, 0.0, 0.0), rot=(), scale=(1.0, 1.0, 1.0)):
        """move: meters in world axes; rot: (axis, degrees) steps in world axes; scale: bone-local (y = along bone)."""
        pose_bone = self.armature.pose.bones[bone]
        rest = pose_bone.bone.matrix_local.to_3x3()
        inverse = rest.inverted()
        location = inverse @ Vector(move)
        quaternion = Quaternion()
        for axis, degrees in rot:
            local_axis = (inverse @ Vector(axis)).normalized()
            quaternion = Quaternion(local_axis, math.radians(degrees)) @ quaternion
        self._key(pose_bone, frame, location, quaternion, Vector(scale))

    def rest(self, frame, bones):
        for bone in bones:
            self.pose(frame, bone)

    def finish(self):
        """Linear spins stay linear; everything else eases."""
        self.armature.animation_data.action = None
        self.action = None

    @staticmethod
    def _key(pose_bone, frame, location, quaternion, scale):
        pose_bone.location = location
        pose_bone.rotation_quaternion = quaternion
        pose_bone.scale = scale
        pose_bone.keyframe_insert("location", frame=frame)
        pose_bone.keyframe_insert("rotation_quaternion", frame=frame)
        pose_bone.keyframe_insert("scale", frame=frame)


# --------------------------------------------------------------------------------------------------------------
# Output
# --------------------------------------------------------------------------------------------------------------

def export_fbx(path, armature_obj, mesh_obj):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    view_layer = bpy.context.view_layer
    for obj in view_layer.objects:
        obj.select_set(False)
    armature_obj.select_set(True)
    mesh_obj.select_set(True)
    view_layer.objects.active = armature_obj
    armature_obj.animation_data.action = None
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="STRIP",
        embed_textures=False,
    )


def setup_preview(scene, background):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True
    scene.display.shading.show_object_outline = False
    scene.render.resolution_x = 900
    scene.render.resolution_y = 900
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("PreviewWorld")
    world.color = background
    scene.world = world
    scene.view_settings.view_transform = "Standard"

    camera_data = bpy.data.cameras.new("PreviewCamera")
    camera_data.lens = 60.0
    camera = bpy.data.objects.new("PreviewCamera", camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    return camera


def render_preview(scene, camera, path, location, target, armature_obj=None, action=None, frame=0):
    camera.location = Vector(location)
    direction = Vector(target) - camera.location
    camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    if armature_obj is not None:
        armature_obj.animation_data.action = action
    scene.frame_set(frame)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
