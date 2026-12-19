"""Builds the villager and deer models in Blender and writes them as .mdl files.

Run through tools/build-models.sh (blender --background --python this -- OUT_DIR).

Each figure is a list of pieces. A piece is a handful of simple solids that are
fused into one skin (voxel remesh), smoothed and reduced to a triangle budget.
Ambient occlusion is then baked into the vertex colours.

For person.gdshader the colour alpha names the part (1 main clothing, 0.85 a
hood in a dye of its own, 0.75 second garment, 0.5 hair, 0 own colour) and the tag names the limb (1, 2
legs; 3, 4 arms), plus LOWER below the knee or elbow, SHOE for a shoe under a
skirt and HAND for the hands; a long skirt (with no limb) is tagged SKIRT.
A limb is made of rigid pieces that share a ball at the joint, so bending it
neither tears nor stretches. The joints are those of Art/PersonRig.cs.
animal.gdshader reads only the tags 1 and 2.
Blender axes: Z up, the figure faces -Y. An adult is about 1.05 tall.
"""
import math
import os
import struct
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

MAIN, HOOD, SECOND, HAIR, OWN = 1.0, 0.85, 0.75, 0.5, 0.0
SKIN = (0.86, 0.66, 0.52)
LEATHER = (0.21, 0.14, 0.09)
CREAM = (0.88, 0.84, 0.74)
DARK = (0.07, 0.05, 0.045)
WHITE = (1.0, 1.0, 1.0)
LINEN = (0.93, 0.91, 0.85)
LOWER, SHOE, HAND, SKIRT = 0.5, 0.6, 0.75, 0.25


# --- Solids -------------------------------------------------------------------

def ball(bm, centre, radii, u=16, v=10):
    matrix = Matrix.Translation(Vector(centre)) @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0, matrix=matrix)


def limb(bm, start, r0, end, r1, segments=12):
    p0, p1 = Vector(start), Vector(end)
    along = p1 - p0
    turn = Vector((0.0, 0.0, 1.0)).rotation_difference(along).to_matrix().to_4x4()
    matrix = Matrix.Translation((p0 + p1) / 2.0) @ turn
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=r0, radius2=r1, depth=along.length, matrix=matrix)
    ball(bm, p0, (r0, r0, r0), 12, 8)
    ball(bm, p1, (r1, r1, r1), 12, 8)


def lathe(bm, profile, segments=28, fold=None, y_shift=0.0):
    """Stacked ellipses: profile is (z, radius x, radius y); fold(z, angle) swells the radius."""
    rings = []
    for z, rx, ry in profile:
        ring = []
        for i in range(segments):
            angle = math.tau * i / segments
            k = 1.0 + (fold(z, angle) if fold else 0.0)
            ring.append(bm.verts.new((rx * k * math.cos(angle), (ry * k * math.sin(angle)) + y_shift, z)))
        rings.append(ring)
    for lower, upper in zip(rings, rings[1:]):
        for i in range(segments):
            j = (i + 1) % segments
            bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])


def interpolate(profile, z):
    for (z0, x0, y0), (z1, x1, y1) in zip(profile, profile[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            return x0 + ((x1 - x0) * t), y0 + ((y1 - y0) * t)
    return profile[-1][1], profile[-1][2]


def front_panel(bm, profile, z0, z1, half_angle, swell, rows=8, columns=8):
    """An open sheet hugging the front of a lathe profile (aprons)."""
    grid = []
    for row in range(rows + 1):
        z = z0 + ((z1 - z0) * row / rows)
        rx, ry = interpolate(profile, z)
        line = []
        for column in range(columns + 1):
            angle = -math.pi / 2.0 + (half_angle * ((2.0 * column / columns) - 1.0))
            line.append(bm.verts.new((rx * swell * math.cos(angle), ry * swell * math.sin(angle), z)))
        grid.append(line)
    for row in range(rows):
        for column in range(columns):
            face = bm.faces.new((grid[row][column], grid[row][column + 1], grid[row + 1][column + 1], grid[row + 1][column]))
            face.normal_update()
            centre = face.calc_center_median()
            if face.normal.dot(Vector((centre.x, centre.y, 0.0))) < 0.0:
                face.normal_flip()


# --- Pieces -------------------------------------------------------------------

class Piece:
    def __init__(self, name, part, tag, colour, shape, triangles, fuse=True, voxel=0.007, smooth=6, recalc=True):
        self.name = name
        self.part = part
        self.tag = tag
        self.colour = colour
        self.shape = shape
        self.triangles = triangles
        self.fuse = fuse
        self.voxel = voxel
        self.smooth = smooth
        self.recalc = recalc


def realise(piece):
    """Returns (positions, normals, triangles) of the finished piece."""
    bm = bmesh.new()
    piece.shape(bm)
    if piece.recalc:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new(piece.name)
    bm.to_mesh(mesh)
    bm.free()
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    obj = bpy.data.objects.new(piece.name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if piece.fuse:
        remesh = obj.modifiers.new("fuse", "REMESH")
        remesh.mode = "VOXEL"
        remesh.voxel_size = piece.voxel
        remesh.use_smooth_shade = True
        smooth = obj.modifiers.new("smooth", "SMOOTH")
        smooth.factor = 0.5
        smooth.iterations = piece.smooth

    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    count = sum(len(p.vertices) - 2 for p in obj.evaluated_get(graph).data.polygons)
    if count > piece.triangles:
        decimate = obj.modifiers.new("reduce", "DECIMATE")
        decimate.ratio = piece.triangles / count
    obj.modifiers.new("triangles", "TRIANGULATE")
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    evaluated = obj.evaluated_get(graph)
    result = evaluated.to_mesh()
    positions = [v.co.copy() for v in result.vertices]
    normals = [n.vector.copy() for n in result.vertex_normals]
    triangles = [tuple(p.vertices) for p in result.polygons]
    evaluated.to_mesh_clear()
    bpy.data.objects.remove(obj)
    return positions, normals, triangles


def hemisphere(count):
    directions = []
    for i in range(count):
        z = (i + 0.5) / count
        radius = math.sqrt(1.0 - (z * z))
        angle = i * 2.399963
        directions.append(Vector((radius * math.cos(angle), radius * math.sin(angle), z)))
    return directions


def to_srgb(value):
    value = max(0.0, min(1.0, value))
    return 12.92 * value if value <= 0.0031308 else (1.055 * (value ** (1.0 / 2.4))) - 0.055


def to_linear(value):
    return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4


def build(name, pieces, out_dir):
    done = [(piece, *realise(piece)) for piece in pieces]

    # One tree of everything, to bake how much sky each vertex sees.
    all_points, all_triangles = [], []
    for _, positions, _, triangles in done:
        base = len(all_points)
        all_points.extend(positions)
        all_triangles.extend((a + base, b + base, c + base) for a, b, c in triangles)
    tree = BVHTree.FromPolygons(all_points, all_triangles)
    rays = hemisphere(28)

    vertices, indices = [], []
    for piece, positions, normals, triangles in done:
        base = len(vertices)
        for point, normal in zip(positions, normals):
            side = normal.orthogonal().normalized()
            other = normal.cross(side)
            blocked = 0.0
            total = 0.0
            for ray in rays:
                direction = (side * ray.x) + (other * ray.y) + (normal * ray.z)
                total += ray.z
                if tree.ray_cast(point + (normal * 0.004), direction, 0.16)[0] is not None:
                    blocked += ray.z
            light = 1.0 - (0.72 * blocked / total)
            # A touch darker towards the ground, lighter on what faces up.
            light *= 0.9 + (0.1 * max(0.0, normal.z))
            if piece.part > 0.25:
                # The shader supplies the colour; rgb is how much of it shows.
                colour = tuple(c * light for c in piece.colour)
            else:
                colour = tuple(to_srgb(to_linear(c) * light) for c in piece.colour)
            # Game axes: Y up, facing +Z.
            vertices.append((point.x, point.z, -point.y, normal.x, normal.z, -normal.y, colour[0], colour[1], colour[2], piece.part, piece.tag))
        # The game's front faces wind the other way.
        for a, b, c in triangles:
            indices.extend((a + base, c + base, b + base))

    path = os.path.join(out_dir, name + ".mdl")
    with open(path, "wb") as out:
        out.write(b"B2MD")
        out.write(struct.pack("<III", 1, len(vertices), len(indices)))
        for vertex in vertices:
            out.write(struct.pack("<11f", *vertex))
        out.write(struct.pack("<%dI" % len(indices), *indices))
    top = max(v[1] for v in vertices)
    print("MODEL %s vertices=%d triangles=%d height=%.3f" % (name, len(vertices), len(indices) // 3, top))


# --- People -------------------------------------------------------------------

def head_pieces(z, scale, lips):
    """Head, face and neck; z is the height of the middle of the skull."""
    s = scale

    def skull(bm):
        limb(bm, (0, 0, z - (0.115 * s)), 0.036 * s, (0, -0.004, z - (0.05 * s)), 0.036 * s)
        ball(bm, (0, 0, z), (0.066 * s, 0.078 * s, 0.085 * s))
        ball(bm, (0, -0.02 * s, z - (0.04 * s)), (0.052 * s, 0.055 * s, 0.05 * s))
        ball(bm, (0, -0.08 * s, z - (0.013 * s)), (0.012 * s, 0.016 * s, 0.02 * s))
        ball(bm, (0, -0.06 * s, z + (0.016 * s)), (0.05 * s, 0.02 * s, 0.012 * s))
        for side in (-1, 1):
            ball(bm, (side * 0.066 * s, 0.005, z - (0.01 * s)), (0.01 * s, 0.018 * s, 0.024 * s))

    pieces = [Piece("head", OWN, 0, SKIN, skull, 300, voxel=0.004, smooth=4)]
    for side in (-1, 1):
        pieces.append(Piece("eye", OWN, 0, DARK,
                            lambda bm, side=side: ball(bm, (side * 0.027 * s, -0.070 * s, z + (0.002 * s)), (0.009 * s, 0.006 * s, 0.008 * s), 8, 6),
                            24, fuse=False))
    pieces.append(Piece("mouth", OWN, 0, lips,
                        lambda bm: ball(bm, (0, -0.069 * s, z - (0.04 * s)), (0.019 * s, 0.006 * s, 0.005 * s), 8, 6), 24, fuse=False))
    return pieces


def man(variant):
    pieces = []
    for side, tag in ((-1, 1), (1, 2)):
        # Low turnshoes with the top turned down, and close-fitting hose.
        def shoe(bm, side=side):
            ball(bm, (side * 0.07, -0.04, 0.034), (0.044, 0.093, 0.034))
            limb(bm, (side * 0.07, 0, 0.035), 0.043, (side * 0.07, 0, 0.1), 0.045)
            limb(bm, (side * 0.07, 0, 0.088), 0.05, (side * 0.07, 0, 0.112), 0.049)

        def shin(bm, side=side):
            limb(bm, (side * 0.07, 0, 0.09), 0.041, (side * 0.071, 0, 0.29), 0.05)

        def thigh(bm, side=side):
            limb(bm, (side * 0.071, 0, 0.29), 0.05, (side * 0.075, 0, 0.56), 0.066)

        pieces.append(Piece("shoe", OWN, tag + LOWER, LEATHER, shoe, 90))
        pieces.append(Piece("shin", SECOND, tag + LOWER, WHITE, shin, 70))
        pieces.append(Piece("thigh", SECOND, tag, WHITE, thigh, 90))

    # The tunic reaches to just above the knee and flares a little.
    tunic_profile = [(0.322, 0.176, 0.134), (0.34, 0.176, 0.134), (0.40, 0.16, 0.12), (0.45, 0.146, 0.108), (0.50, 0.128, 0.098), (0.535, 0.128, 0.098),
                     (0.62, 0.145, 0.105), (0.72, 0.158, 0.108), (0.80, 0.150, 0.096), (0.85, 0.128, 0.083), (0.885, 0.07, 0.06), (0.90, 0.05, 0.05)]

    def tunic(bm):
        lathe(bm, tunic_profile, fold=lambda z, a: 0.045 * math.sin(a * 7.0) * min(1.0, max(0.0, (0.5 - z) / 0.16)))
        ball(bm, (0, -0.02, 0.72), (0.13, 0.10, 0.10))
        for side in (-1, 1):
            ball(bm, (side * 0.148, 0, 0.828), (0.052, 0.056, 0.05))

    pieces.append(Piece("tunic", MAIN, 0, WHITE, tunic, 340))
    pieces.append(Piece("belt", OWN, 0, LEATHER,
                        lambda bm: lathe(bm, [(0.497, 0.133, 0.103), (0.503, 0.138, 0.108), (0.532, 0.138, 0.108), (0.538, 0.133, 0.103)], segments=16),
                        96, fuse=False))
    pieces.append(Piece("buckle", OWN, 0, (0.74, 0.60, 0.26),
                        lambda bm: ball(bm, (0, -0.108, 0.5175), (0.018, 0.007, 0.018), 8, 6), 24, fuse=False))

    def pouch(bm):
        ball(bm, (0.118, -0.062, 0.468), (0.034, 0.02, 0.042))
        ball(bm, (0.118, -0.074, 0.49), (0.034, 0.012, 0.018))

    pieces.append(Piece("pouch", OWN, 0, LEATHER, pouch, 60, voxel=0.004, smooth=2))
    pieces.append(Piece("collar", SECOND, 0, WHITE,
                        lambda bm: lathe(bm, [(0.872, 0.074, 0.064), (0.888, 0.066, 0.058), (0.905, 0.052, 0.05)], segments=14), 60, fuse=False))

    for side, tag in ((-1, 3), (1, 4)):
        def sleeve(bm, side=side):
            limb(bm, (side * 0.16, 0, 0.83), 0.048, (side * 0.186, -0.004, 0.67), 0.043)

        def forearm(bm, side=side):
            limb(bm, (side * 0.186, -0.004, 0.67), 0.043, (side * 0.192, -0.03, 0.545), 0.038)

        pieces.append(Piece("sleeve", MAIN, tag, WHITE, sleeve, 80))
        pieces.append(Piece("forearm", MAIN, tag + LOWER, WHITE, forearm, 80))
        pieces.append(Piece("hand", OWN, tag + HAND, SKIN,
                            lambda bm, side=side: ball(bm, (side * 0.194, -0.038, 0.497), (0.025, 0.031, 0.044), 10, 7), 40, fuse=False))

    pieces.extend(head_pieces(0.985, 1.0, (0.55, 0.32, 0.28)))

    def hair(bm):
        ball(bm, (0, 0.006, 1.006), (0.073, 0.083, 0.066))
        ball(bm, (0, 0.04, 0.972), (0.068, 0.052, 0.08))
        ball(bm, (0, -0.04, 1.03), (0.062, 0.046, 0.03))

    pieces.append(Piece("hair", HAIR, 0, WHITE, hair, 170, voxel=0.005, smooth=3))
    if variant == 0:
        # A hood over the head, open at the face, with a long tail down the back,
        # joined to a short cape over the shoulders.
        def hood(bm):
            ball(bm, (0, 0.024, 0.995), (0.088, 0.08, 0.104), 20, 14)
            ball(bm, (0, 0.03, 0.905), (0.078, 0.07, 0.045))
            limb(bm, (0, 0.085, 1.04), 0.03, (0, 0.13, 0.9), 0.016, 8)
            limb(bm, (0, 0.13, 0.9), 0.016, (0, 0.135, 0.8), 0.011, 8)

        def cape(bm):
            # Wide enough at the shoulders that the swinging sleeves stay under it.
            lathe(bm, [(0.752, 0.23, 0.152), (0.78, 0.238, 0.157), (0.83, 0.236, 0.15), (0.858, 0.218, 0.134), (0.876, 0.184, 0.114), (0.892, 0.11, 0.09), (0.906, 0.074, 0.07)],
                  segments=30, fold=lambda z, a: 0.03 * math.sin(a * 9.0) * max(0.0, (0.8 - z) / 0.05))

        pieces.append(Piece("hood", HOOD, 0, WHITE, hood, 260, voxel=0.004, smooth=3))
        pieces.append(Piece("cape", HOOD, 0, WHITE, cape, 260, voxel=0.005, smooth=3))
    if variant == 1:
        # A bearded man in a straw hat.
        def hat(bm):
            lathe(bm, [(1.028, 0.150, 0.150), (1.038, 0.150, 0.150), (1.046, 0.08, 0.08)], segments=18, y_shift=0.004)
            ball(bm, (0, 0.004, 1.05), (0.074, 0.08, 0.05))

        pieces.append(Piece("hat", OWN, 0, (0.80, 0.68, 0.42), hat, 150, voxel=0.005, smooth=2))
        pieces.append(Piece("beard", HAIR, 0, WHITE,
                            lambda bm: ball(bm, (0, -0.04, 0.936), (0.048, 0.04, 0.042), 10, 7), 60, fuse=False))
    return pieces


def woman(variant):
    pieces = []
    for side, tag in ((-1, 1), (1, 2)):
        def shoe(bm, side=side):
            ball(bm, (side * 0.06, -0.045, 0.03), (0.04, 0.085, 0.03))
            limb(bm, (side * 0.06, 0, 0.03), 0.035, (side * 0.06, 0, 0.13), 0.035)

        pieces.append(Piece("shoe", OWN, tag + SHOE, LEATHER, shoe, 60))

    skirt_profile = [(0.045, 0.200, 0.190), (0.07, 0.208, 0.198), (0.20, 0.188, 0.172), (0.36, 0.152, 0.136), (0.48, 0.118, 0.098), (0.548, 0.10, 0.082)]

    def fold(z, angle):
        return 0.075 * math.sin(angle * 9.0) * max(0.0, min(1.0, (0.46 - z) / 0.4))

    pieces.append(Piece("skirt", MAIN, SKIRT, WHITE, lambda bm: lathe(bm, skirt_profile, segments=54, fold=fold), 420, voxel=0.006, smooth=3))

    def bodice(bm):
        lathe(bm, [(0.535, 0.102, 0.084), (0.60, 0.112, 0.09), (0.70, 0.128, 0.098), (0.79, 0.134, 0.09), (0.84, 0.118, 0.078), (0.875, 0.06, 0.055), (0.89, 0.045, 0.045)])
        ball(bm, (0, -0.045, 0.705), (0.10, 0.06, 0.055))
        for side in (-1, 1):
            ball(bm, (side * 0.128, 0, 0.815), (0.045, 0.048, 0.045))

    pieces.append(Piece("bodice", SECOND, 0, WHITE, bodice, 280))
    if variant == 0:
        pieces.append(Piece("apron", OWN, SKIRT, CREAM, lambda bm: front_panel(bm, skirt_profile, 0.13, 0.545, 0.5, 1.14), 128, fuse=False, recalc=False))
    pieces.append(Piece("waistband", OWN, 0, LEATHER,
                        lambda bm: lathe(bm, [(0.532, 0.108, 0.090), (0.540, 0.111, 0.093), (0.556, 0.111, 0.093), (0.562, 0.107, 0.089)], segments=16), 96, fuse=False))

    for side, tag in ((-1, 3), (1, 4)):
        def sleeve(bm, side=side):
            ball(bm, (side * 0.14, 0, 0.80), (0.044, 0.046, 0.052))
            limb(bm, (side * 0.14, 0, 0.82), 0.04, (side * 0.164, -0.005, 0.66), 0.037)

        def forearm(bm, side=side):
            limb(bm, (side * 0.164, -0.005, 0.66), 0.037, (side * 0.17, -0.034, 0.548), 0.032)

        pieces.append(Piece("sleeve", OWN, tag, CREAM, sleeve, 90))
        pieces.append(Piece("forearm", OWN, tag + LOWER, CREAM, forearm, 80))
        pieces.append(Piece("hand", OWN, tag + HAND, SKIN,
                            lambda bm, side=side: ball(bm, (side * 0.172, -0.043, 0.507), (0.022, 0.028, 0.04), 10, 7), 40, fuse=False))

    pieces.extend(head_pieces(0.968, 0.93, (0.68, 0.30, 0.30)))

    def hair(bm):
        ball(bm, (0, 0.008, 0.99), (0.069, 0.079, 0.062))
        ball(bm, (0, 0.045, 0.95), (0.064, 0.05, 0.08))
        ball(bm, (0, -0.036, 1.008), (0.058, 0.044, 0.03))
        for side in (-1, 1):
            ball(bm, (side * 0.05, 0.012, 0.95), (0.025, 0.045, 0.06))
        if variant == 0:
            ball(bm, (0, 0.08, 0.972), (0.04, 0.036, 0.04))

    if variant == 0:
        # A linen coif over the crown and the bun, the hair showing at the front and sides.
        def coif(bm):
            ball(bm, (0, 0.024, 0.988), (0.071, 0.072, 0.072), 18, 12)
            ball(bm, (0, 0.08, 0.972), (0.046, 0.042, 0.046))

        pieces.append(Piece("hair", HAIR, 0, WHITE, hair, 200, voxel=0.005, smooth=3))
        pieces.append(Piece("coif", OWN, 0, LINEN, coif, 170, voxel=0.004, smooth=3))
    else:
        # A veil over the head falling to the shoulders, and a wimple round the
        # neck and chin, over a plain skirt: no hair shows.
        def veil(bm):
            ball(bm, (0, 0.024, 0.985), (0.079, 0.076, 0.09), 20, 14)
            ball(bm, (0, 0.06, 0.885), (0.09, 0.048, 0.1))
            for side in (-1, 1):
                ball(bm, (side * 0.06, 0.03, 0.9), (0.03, 0.045, 0.08))

        def wimple(bm):
            lathe(bm, [(0.845, 0.092, 0.08), (0.875, 0.078, 0.074), (0.9, 0.07, 0.072), (0.922, 0.066, 0.07)], segments=20, y_shift=-0.004)

        pieces.append(Piece("veil", OWN, 0, LINEN, veil, 240, voxel=0.004, smooth=3))
        pieces.append(Piece("wimple", OWN, 0, LINEN, wimple, 120, voxel=0.004, smooth=2))
    return pieces


# --- Deer ---------------------------------------------------------------------

def deer():
    """A stag, about 1.3 long and 0.75 at the shoulder. Legs swing in diagonal pairs about y = 0.6."""
    hide = (0.43, 0.30, 0.19)
    shank = (0.25, 0.17, 0.11)
    pale = (0.80, 0.72, 0.58)
    bone = (0.82, 0.76, 0.62)

    def body(bm):
        ball(bm, (0, 0.04, 0.70), (0.145, 0.42, 0.165))
        ball(bm, (0, -0.27, 0.70), (0.135, 0.20, 0.185))
        ball(bm, (0, 0.35, 0.715), (0.148, 0.20, 0.175))
        limb(bm, (0, -0.38, 0.77), 0.10, (0, -0.55, 1.0), 0.062)
        ball(bm, (0, -0.60, 1.055), (0.058, 0.095, 0.068))
        limb(bm, (0, -0.65, 1.04), 0.044, (0, -0.755, 1.012), 0.03)

    pieces = [Piece("body", OWN, 0, hide, body, 460, voxel=0.008, smooth=5)]
    pieces.append(Piece("rump", OWN, 0, pale, lambda bm: ball(bm, (0, 0.535, 0.70), (0.085, 0.035, 0.09), 10, 7), 40, fuse=False))
    pieces.append(Piece("tail", OWN, 0, pale, lambda bm: ball(bm, (0, 0.575, 0.755), (0.035, 0.035, 0.06), 8, 6), 30, fuse=False))
    pieces.append(Piece("nose", OWN, 0, DARK, lambda bm: ball(bm, (0, -0.782, 1.012), (0.02, 0.016, 0.018), 8, 6), 24, fuse=False))
    for side in (-1, 1):
        pieces.append(Piece("eye", OWN, 0, DARK,
                            lambda bm, side=side: ball(bm, (side * 0.05, -0.635, 1.08), (0.01, 0.014, 0.012), 8, 6), 20, fuse=False))
        pieces.append(Piece("ear", OWN, 0, hide,
                            lambda bm, side=side: ball(bm, (side * 0.085, -0.545, 1.115), (0.03, 0.02, 0.05), 8, 6), 30, fuse=False))

        def antler(bm, side=side):
            limb(bm, (side * 0.035, -0.565, 1.10), 0.015, (side * 0.13, -0.52, 1.29), 0.011, 8)
            limb(bm, (side * 0.13, -0.52, 1.29), 0.011, (side * 0.11, -0.60, 1.44), 0.006, 8)
            limb(bm, (side * 0.085, -0.545, 1.21), 0.009, (side * 0.165, -0.64, 1.31), 0.005, 8)
            limb(bm, (side * 0.13, -0.52, 1.29), 0.009, (side * 0.205, -0.49, 1.40), 0.005, 8)

        pieces.append(Piece("antler", OWN, 0, bone, antler, 130, voxel=0.004, smooth=2))

        # Diagonal pairs move together: front left with hind right.
        for y, radius, bend, tag in ((-0.30, 0.052, -0.02, 1 if side < 0 else 2), (0.37, 0.068, 0.07, 2 if side < 0 else 1)):
            def thigh(bm, side=side, y=y, radius=radius, bend=bend):
                limb(bm, (side * 0.085, y, 0.64), radius, (side * 0.085, y + bend, 0.34), 0.03)

            def shin(bm, side=side, y=y, bend=bend):
                limb(bm, (side * 0.085, y + bend, 0.34), 0.027, (side * 0.085, y, 0.04), 0.02)
                ball(bm, (side * 0.085, y - 0.012, 0.025), (0.026, 0.034, 0.025))

            pieces.append(Piece("thigh", OWN, tag, hide, thigh, 70))
            pieces.append(Piece("shin", OWN, tag, shank, shin, 70, voxel=0.005))
    return pieces


# --- Livestock (Phase 8) ------------------------------------------------------------

def legs(pieces, colour, hoof, front_y, back_y, hip_z, spread, thigh_r, length, foot=None):
    """Four legs in diagonal pairs (tags 1 and 2), from the body down to the ground."""
    for side in (-1, 1):
        for y, tag in ((front_y, 1 if side < 0 else 2), (back_y, 2 if side < 0 else 1)):
            def leg(bm, side=side, y=y):
                limb(bm, (side * spread, y, hip_z), thigh_r, (side * spread, y, hip_z * 0.45), thigh_r * 0.7)
                limb(bm, (side * spread, y, hip_z * 0.45), thigh_r * 0.6, (side * spread, y, 0.03), thigh_r * 0.5)

            pieces.append(Piece("leg", OWN, tag, colour, leg, 60, voxel=0.006))
            if hoof is not None:
                pieces.append(Piece("hoof", OWN, tag, hoof,
                                    lambda bm, side=side, y=y: ball(bm, (side * spread, y - 0.01, 0.025), (thigh_r * 0.6, thigh_r * 0.75, 0.025), 8, 6), 24, fuse=False))


def cow():
    """A cow, about 1.6 long and 1.1 at the shoulder, facing -Y (+Z in game)."""
    hide = (0.48, 0.30, 0.18)
    patch = (0.90, 0.86, 0.78)

    def body(bm):
        ball(bm, (0, 0.05, 0.92), (0.30, 0.62, 0.30))
        ball(bm, (0, -0.42, 0.95), (0.27, 0.24, 0.30))
        ball(bm, (0, 0.50, 0.90), (0.28, 0.22, 0.28))
        limb(bm, (0, -0.58, 1.02), 0.16, (0, -0.80, 1.05), 0.12)
        ball(bm, (0, -0.88, 1.02), (0.12, 0.17, 0.13))
        ball(bm, (0, -1.02, 0.95), (0.11, 0.08, 0.09))

    pieces = [Piece("body", OWN, 0, hide, body, 520, voxel=0.01, smooth=5)]
    pieces.append(Piece("patch", OWN, 0, patch, lambda bm: ball(bm, (0.16, 0.1, 1.02), (0.17, 0.32, 0.2), 12, 8), 60, fuse=False))
    pieces.append(Piece("patch2", OWN, 0, patch, lambda bm: ball(bm, (-0.2, 0.35, 0.95), (0.13, 0.2, 0.18), 10, 7), 50, fuse=False))
    pieces.append(Piece("muzzle", OWN, 0, (0.78, 0.6, 0.55), lambda bm: ball(bm, (0, -1.06, 0.93), (0.1, 0.05, 0.07), 10, 6), 30, fuse=False))
    pieces.append(Piece("udder", OWN, 0, (0.88, 0.66, 0.6), lambda bm: ball(bm, (0, 0.38, 0.62), (0.1, 0.1, 0.07), 10, 6), 30, fuse=False))
    pieces.append(Piece("tail", OWN, 0, hide, lambda bm: limb(bm, (0, 0.7, 1.05), 0.025, (0, 0.76, 0.6), 0.02, 8), 30, fuse=False))
    for side in (-1, 1):
        pieces.append(Piece("horn", OWN, 0, (0.86, 0.8, 0.66),
                            lambda bm, side=side: limb(bm, (side * 0.08, -0.86, 1.12), 0.02, (side * 0.2, -0.86, 1.2), 0.01, 8), 24, fuse=False))
        pieces.append(Piece("ear", OWN, 0, hide,
                            lambda bm, side=side: ball(bm, (side * 0.15, -0.84, 1.08), (0.07, 0.025, 0.04), 8, 6), 24, fuse=False))
        pieces.append(Piece("eye", OWN, 0, DARK,
                            lambda bm, side=side: ball(bm, (side * 0.1, -0.96, 1.06), (0.015, 0.015, 0.015), 6, 5), 16, fuse=False))
    legs(pieces, hide, DARK, -0.4, 0.45, 0.72, 0.17, 0.08, 0.7)
    return pieces


def sheep():
    """A sheep, about 1.0 long, a woolly body on thin dark legs."""
    wool = (0.88, 0.85, 0.76)
    face = (0.18, 0.15, 0.13)

    def fleece(bm):
        ball(bm, (0, 0.02, 0.58), (0.24, 0.40, 0.22))
        for i in range(9):
            a = i * 2.39996
            ball(bm, (0.17 * math.cos(a), 0.3 * math.sin(a * 1.3), 0.62 + 0.08 * math.sin(a * 2.1)), (0.13, 0.13, 0.12), 10, 7)

    pieces = [Piece("fleece", OWN, 0, wool, fleece, 420, voxel=0.008, smooth=3)]

    def head(bm):
        limb(bm, (0, -0.34, 0.66), 0.07, (0, -0.48, 0.72), 0.06)
        ball(bm, (0, -0.54, 0.72), (0.07, 0.11, 0.08))

    pieces.append(Piece("head", OWN, 0, face, head, 120, voxel=0.005))
    for side in (-1, 1):
        pieces.append(Piece("ear", OWN, 0, face,
                            lambda bm, side=side: ball(bm, (side * 0.09, -0.5, 0.77), (0.05, 0.02, 0.025), 8, 6), 20, fuse=False))
    legs(pieces, face, None, -0.25, 0.27, 0.45, 0.12, 0.035, 0.45)
    return pieces


def chicken():
    """A hen, about 0.35 tall."""
    feathers = (0.72, 0.46, 0.22)

    def body(bm):
        ball(bm, (0, 0.02, 0.2), (0.1, 0.14, 0.1))
        ball(bm, (0, -0.1, 0.3), (0.06, 0.06, 0.07))
        ball(bm, (0, 0.13, 0.27), (0.06, 0.06, 0.08))

    pieces = [Piece("body", OWN, 0, feathers, body, 160, voxel=0.004, smooth=3)]
    pieces.append(Piece("comb", OWN, 0, (0.8, 0.12, 0.1), lambda bm: ball(bm, (0, -0.1, 0.38), (0.012, 0.035, 0.025), 8, 6), 20, fuse=False))
    pieces.append(Piece("wattle", OWN, 0, (0.8, 0.12, 0.1), lambda bm: ball(bm, (0, -0.155, 0.27), (0.01, 0.012, 0.02), 6, 5), 12, fuse=False))
    pieces.append(Piece("beak", OWN, 0, (0.9, 0.7, 0.2), lambda bm: limb(bm, (0, -0.15, 0.31), 0.015, (0, -0.19, 0.3), 0.003, 8), 16, fuse=False))
    for side in (-1, 1):
        tag = 1 if side < 0 else 2

        def leg(bm, side=side):
            limb(bm, (side * 0.035, 0.0, 0.12), 0.012, (side * 0.035, -0.01, 0.0), 0.01, 8)
            ball(bm, (side * 0.035, -0.03, 0.005), (0.02, 0.035, 0.006), 6, 4)

        pieces.append(Piece("leg", OWN, tag, (0.9, 0.7, 0.25), leg, 30, fuse=False))
    return pieces


def main():
    out_dir = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for variant in (0, 1):
        build("man%d" % variant, man(variant), out_dir)
        build("woman%d" % variant, woman(variant), out_dir)
    build("deer", deer(), out_dir)
    build("cow", cow(), out_dir)
    build("sheep", sheep(), out_dir)
    build("chicken", chicken(), out_dir)


main()
