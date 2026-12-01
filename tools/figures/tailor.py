"""Cuts the men's clothes of MakeHuman's pack to 1912: run by tools/figures/person.py's
dress() inside Blender, after the clothes are sorted into their parts (dress.py).

The pack's men wear today's clothes: an open-necked shirt, a short jacket with patch pockets
open to the chest, a suit with a deep V of lapels and a striped tie. A man of 1912 was
buttoned to the throat, whatever his class. So here:

  - the hand's shirt (a deckhand, a steerage man) loses its turned-down collar and is closed
    to a plain neckband — a collarless shirt —, and over it some wear a waistcoat of wool;
  - the jacket — its patch pockets kept, a Norfolk jacket's, as a second-class passenger or
    a steward might wear — loses its shirt's open collar: a waistcoat of its own cloth fills
    its V to high on the chest, and above it a starched collar stands round the neck with a
    tie knotted under it; white cuffs show at its sleeves;
  - the suit (a first-class man's) has its deep V filled the same, to a waistcoat of its own
    cloth, a stiff wing collar and a dark tie over the pack's striped one, and over it a
    bowler where a man wears a hat.

Everything made here is skinned to the rig by the weights of the cloth or the skin it lies
on — every corner takes those of its nearest — so it moves as what it lies on moves. A
piece in the cloth of a set takes that set's material and its unwrap, laid over a plain
stretch of that cloth (borrowed()), so it is the same weave under the same tint; a piece of
its own (a waistcoat of the hand's, a collar, a tie, a bowler) is laid out in metres on
its cloth, so the game's wool or linen tiles on it.
"""

import math

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree


def smoothstep(low, high, value):
    share = min(max((value - low) / (high - low), 0.0), 1.0)
    return share * share * (3.0 - 2.0 * share)


def slot_of(obj, part):
    return next(index for index, material in enumerate(obj.data.materials) if material.name.endswith("." + part))


def tree(obj, slots=None):
    """A BVH of a mesh's faces as it rests, all of them or those of some material slots."""
    return trees(((obj, slots),))


def trees(sources):
    """A BVH of the faces of several meshes as they rest: (mesh, its slots or None for all)."""
    corners, polygons = [], []
    for obj, slots in sources:
        base = len(corners)
        corners.extend(vert.co.copy() for vert in obj.data.vertices)
        polygons.extend(
            tuple(base + index for index in polygon.vertices)
            for polygon in obj.data.polygons
            if slots is None or polygon.material_index in slots
        )
    return BVHTree.FromPolygons(corners, polygons)


def islands(obj):
    """Each island of a mesh's unwrap: its faces, and their bounds and slots."""
    layer = obj.data.uv_layers.active.data
    parent = list(range(len(obj.data.polygons)))

    def find(at):
        while parent[at] != at:
            parent[at] = parent[parent[at]]
            at = parent[at]
        return at

    seen = {}
    for polygon in obj.data.polygons:
        for loop in polygon.loop_indices:
            uv = layer[loop].uv
            key = (obj.data.loops[loop].vertex_index, round(uv.x, 5), round(uv.y, 5))
            if key in seen:
                a, b = find(seen[key]), find(polygon.index)
                if a != b:
                    parent[a] = b
            else:
                seen[key] = polygon.index
    groups = {}
    for polygon in obj.data.polygons:
        groups.setdefault(find(polygon.index), []).append(polygon)
    out = []
    for faces in groups.values():
        corners = [obj.data.vertices[index].co for polygon in faces for index in polygon.vertices]
        low = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
        high = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
        out.append(dict(faces=[polygon.index for polygon in faces], low=low, high=high, slots={polygon.material_index for polygon in faces}))
    return out


def cut(obj, test):
    """Takes off a mesh every island of its unwrap test(island) holds true of; how many faces went."""
    gone = set()
    for island in islands(obj):
        if test(island):
            gone.update(island["faces"])
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    mesh.faces.ensure_lookup_table()
    bmesh.ops.delete(mesh, geom=[mesh.faces[index] for index in sorted(gone)], context="FACES")
    bmesh.ops.delete(mesh, geom=[vert for vert in mesh.verts if not vert.link_faces], context="VERTS")
    mesh.to_mesh(obj.data)
    mesh.free()
    return len(gone)


def made(name, mesh, materials, rig):
    """An object of a bmesh made here, hung under the rig with an armature."""
    data = bpy.data.meshes.new(name)
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    for material in materials:
        data.materials.append(material)
    obj.parent = rig
    modifier = obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = rig
    return obj


def weighed(obj, sources, nearest=4, bones=None):
    """Every corner of a mesh made here takes the weights of the nearest corners of what it
    lies on (sources, each a mesh of the rig's), each by how near: so it moves as they move.
    Only the bones named in bones, when it is given, the rest's share given to them: a cuff
    is carried by the forearm and never by the hand."""
    bones = {bone.name for bone in obj.parent.data.bones} & (set(bones) if bones is not None else {bone.name for bone in obj.parent.data.bones})
    points = []
    for source in sources:
        names = {group.index: group.name for group in source.vertex_groups}
        for vert in source.data.vertices:
            weights = {names[entry.group]: entry.weight for entry in vert.groups if names[entry.group] in bones and entry.weight > 0.0}
            if weights:
                points.append((vert.co.copy(), weights))
    near = KDTree(len(points))
    for index, (point, _) in enumerate(points):
        near.insert(point, index)
    near.balance()
    for vert in obj.data.vertices:
        total = {}
        share = 0.0
        for _, index, distance in near.find_n(vert.co, nearest):
            weight = 1.0 / max(distance, 1e-4)
            share += weight
            for bone, value in points[index][1].items():
                total[bone] = total.get(bone, 0.0) + value * weight
        whole = sum(total.values())
        for bone, value in total.items():
            if value / whole > 0.01:
                group = obj.vertex_groups.get(bone) or obj.vertex_groups.new(name=bone)
                group.add([vert.index], value / whole, "REPLACE")


def borrowed(obj, source, slot, anchor, facing):
    """Lays a mesh made here on a stretch of a set's unwrap: the plain cloth round anchor on
    the source (a point a ray toward facing finds), its unwrap's slope there in metres fitted
    and carried over the made mesh's corners, so the weave is as fine and runs the same way."""
    mesh = source.data
    hit = tree(source, {slot}).ray_cast(anchor - facing * 0.5, facing)
    centre = hit[0]
    layer = mesh.uv_layers.active.data
    # Least squares: uv = c + a x + b z over the corners of the slot within a few centimetres.
    rows = []
    for polygon in mesh.polygons:
        if polygon.material_index != slot or (polygon.center - centre).length > 0.05:
            continue
        for loop in polygon.loop_indices:
            co = mesh.vertices[mesh.loops[loop].vertex_index].co
            rows.append((co.x - centre.x, co.z - centre.z, layer[loop].uv.x, layer[loop].uv.y))
    fit = []
    for column in (2, 3):
        # Normal equations of a plane through three unknowns.
        s = [[0.0] * 4 for _ in range(3)]
        for row in rows:
            basis = (1.0, row[0], row[1])
            for i in range(3):
                for j in range(3):
                    s[i][j] += basis[i] * basis[j]
                s[i][3] += basis[i] * row[column]
        fit.append(solve(s))
    side = 1.0 if facing.y < 0.0 else -1.0
    out = obj.data.uv_layers.active.data
    for polygon in obj.data.polygons:
        for loop in polygon.loop_indices:
            co = obj.data.vertices[obj.data.loops[loop].vertex_index].co
            # Seen from the other side, a point's x is mirrored so the cloth is not.
            x, z = co.x * side, co.z - centre.z
            out[loop].uv = tuple(c[0] + c[1] * x + c[2] * z for c in fit)
    return len(rows)


def solve(s):
    """Gauss-Jordan over a 3x4 augmented matrix."""
    for i in range(3):
        pivot = max(range(i, 3), key=lambda row: abs(s[row][i]))
        s[i], s[pivot] = s[pivot], s[i]
        for row in range(3):
            if row != i and abs(s[i][i]) > 1e-12:
                factor = s[row][i] / s[i][i]
                for column in range(i, 4):
                    s[row][column] -= factor * s[i][column]
    return [s[i][3] / s[i][i] if abs(s[i][i]) > 1e-12 else 0.0 for i in range(3)]


# The axis rays are cast out from to find the torso: its middle, front to back.
AXIS_Y = -0.012
# How far out from the axis a ray starts in toward it: past the torso, short of an arm held out.
REACH = 0.34
# How far under a coat what is made under it keeps.
UNDER_COAT = 0.003


def shell(sources, thetas, hem, top, rows, offset, keep=None, envelope=0):
    """A layer of cloth over a garment, cast in toward the torso's axis onto it: a column of
    corners at each angle of thetas (0 to the front, a quarter turn to the figure's left),
    rows of them from hem(theta) up to top(theta), each lifted offset(theta, z) off the
    garment it lands on; keep(theta, z, point) may leave a corner out. With an envelope, it
    stands over the highest of what is within so many corners of it, smoothed — so it lies
    over a fold or a collar's point under it as cloth would, not into it. Returns the bmesh
    and its grid of corners."""
    found = trees(sources)
    mesh = bmesh.new()
    reach = []
    for theta in thetas:
        out = Vector((math.sin(theta), -math.cos(theta), 0.0))
        column = []
        low, high = hem(theta), top(theta)
        for row in range(rows + 1):
            z = low + (high - low) * row / rows if high > low else None
            hit = None if z is None else found.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH)
            # In from outside the torso, so it lands on whatever is outermost.
            column.append(None if hit is None or hit[0] is None else (z, REACH - hit[3]))
        # A ray that slips through a gap in what it is cast on (a pocket's mouth, a seam) is
        # bridged from the rows above and below it, so the cloth has no hole there.
        found_rows = [row for row, cell in enumerate(column) if cell is not None]
        for row, cell in enumerate(column):
            below = [r for r in found_rows if r < row]
            above = [r for r in found_rows if r > row]
            if cell is None and below and above and low < high:
                a, b = below[-1], above[0]
                share = (row - a) / (b - a)
                z = low + (high - low) * row / rows
                column[row] = (z, column[a][1] + (column[b][1] - column[a][1]) * share)
        reach.append(column)
    if envelope > 0:
        count = len(thetas)
        highest = [[None if cell is None else max(
            reach[c][r][1]
            for c in range(max(0, at - envelope), min(count, at + envelope + 1))
            for r in range(max(0, row - envelope), min(rows + 1, row + envelope + 1))
            if reach[c][r] is not None
        ) for row, cell in enumerate(column)] for at, column in enumerate(reach)]
        for _ in range(3):
            highest = [[None if cell is None else sum(
                highest[c][r] for c in range(max(0, at - 1), min(count, at + 2)) for r in range(max(0, row - 1), min(rows + 1, row + 2)) if highest[c][r] is not None
            ) / sum(
                1 for c in range(max(0, at - 1), min(count, at + 2)) for r in range(max(0, row - 1), min(rows + 1, row + 2)) if highest[c][r] is not None
            ) for row, cell in enumerate(column)] for at, column in enumerate(highest)]
        reach = [[None if cell is None else (cell[0], max(cell[1], highest[at][row])) for row, cell in enumerate(column)] for at, column in enumerate(reach)]
    grid = []
    for theta, column in zip(thetas, reach):
        out = Vector((math.sin(theta), -math.cos(theta), 0.0))
        corners = []
        for cell in column:
            if cell is None:
                corners.append(None)
                continue
            z, radial = cell
            point = Vector((0.0, AXIS_Y, z)) + out * (radial + offset(theta, z))
            corners.append(None if keep is not None and not keep(theta, z, point) else mesh.verts.new(point))
        grid.append(corners)
    return mesh, grid


def faced(mesh, grid, wrap):
    """Quads between the corners of a shell's grid, every cell whose four corners are there."""
    faces = []
    count = len(grid)
    for at in range(count if wrap else count - 1):
        left, right = grid[at], grid[(at + 1) % count]
        for row in range(len(left) - 1):
            corners = (left[row], right[row], right[row + 1], left[row + 1])
            if all(corner is not None for corner in corners):
                face = mesh.faces.new(corners)
                face.smooth = True
                faces.append(face)
    mesh.normal_update()
    # Every face looks away from the axis.
    for face in faces:
        centre = face.calc_center_median()
        if face.normal.dot(Vector((centre.x, centre.y - AXIS_Y, 0.0))) < 0.0:
            face.normal_flip()
    return faces


def metres(mesh, radius=0.16):
    """Lays a shell's faces out in metres on their cloth: round the torso and up it."""
    layer = mesh.loops.layers.uv.verify()
    for face in mesh.faces:
        first = None
        for loop in face.loops:
            at = loop.vert.co
            angle = math.atan2(at.x, -(at.y - AXIS_Y))
            if first is not None and angle - first > math.pi:
                angle -= 2.0 * math.pi
            elif first is not None and first - angle > math.pi:
                angle += 2.0 * math.pi
            first = angle if first is None else first
            loop[layer].uv = (angle * radius, at.z)


def buttons(mesh, slot, points, normal_of, radius=0.0065, lift=0.002):
    """A small disc at each point, lying on the cloth (normal_of(point)), in its own slot."""
    layer = mesh.loops.layers.uv.verify()
    for point in points:
        normal = normal_of(point)
        across = normal.cross(Vector((0.0, 0.0, 1.0))).normalized()
        up = across.cross(normal).normalized()
        centre = mesh.verts.new(point + normal * (lift + 0.0015))
        ring = [mesh.verts.new(point + normal * lift + (across * math.cos(a) + up * math.sin(a)) * radius) for a in (2.0 * math.pi * k / 8 for k in range(8))]
        for k in range(8):
            face = mesh.faces.new((centre, ring[k], ring[(k + 1) % 8]))
            face.material_index = slot
            face.smooth = True
            face.normal_update()
            if face.normal.dot(normal) < 0.0:
                face.normal_flip()
            for loop in face.loops:
                loop[layer].uv = (0.5, 0.5)


def table(points):
    """A function of an angle round the torso, either side alike, through (angle, value) points."""

    def at(theta):
        a = abs(math.atan2(math.sin(theta), math.cos(theta)))
        for (a0, v0), (a1, v1) in zip(points, points[1:]):
            if a <= a1:
                share = smoothstep(a0, a1, a) if a1 > a0 else 1.0
                return v0 + (v1 - v0) * share
        return points[-1][1]

    return at


# The bones a cuff is carried by.
FOREARMS = ("lowerarm_l", "lowerarm_r", "lowerarm_twist_01_l", "lowerarm_twist_01_r")


# A waistcoat over the hand's shirt: where its top runs round the torso — a modest V whose
# foot is at the middle of the chest, over the shoulders, a deep armhole each side, across
# the back under the collar — and its hem, at the trousers' waistband all round and down to
# two points in front.
WAISTCOAT_TOP = ((0.0, 1.30), (0.20, 1.36), (0.40, 1.415), (0.56, 1.445), (0.78, 1.45), (0.98, 1.36), (1.14, 1.22), (1.95, 1.22), (2.15, 1.37), (2.35, 1.435), (math.pi, 1.44))
WAISTCOAT_HEM = ((0.0, 0.93), (0.07, 0.905), (0.35, 0.925), (0.75, 0.955), (math.pi, 0.955))
WAISTCOAT_COLUMNS = 80
WAISTCOAT_ROWS = 32
WAISTCOAT_BUTTONS = 5
# How far clear of the shirt it stands at the least — more over the chest and shoulders,
# where the shirt bunches as the arms come down —, and how deep its edge is turned in.
WAISTCOAT_CLEAR = lambda z: 0.004 + 0.007 * smoothstep(1.22, 1.36, z)
WAISTCOAT_TURN = 0.005
# Its welt pockets, one each side: the angle round from the front, the height, the width.
WAISTCOAT_WELTS = ((0.62, 1.075, 0.085),)


def fitted_torso(sources, times=24):
    """A copy of what a waistcoat is fitted over (sources, as trees() takes them), its folds
    and creases smoothed away: the torso's own shape, which the cloth follows."""
    mesh = bmesh.new()
    for obj, _ in sources:
        mesh.from_mesh(obj.data)
    for _ in range(times):
        bmesh.ops.smooth_vert(mesh, verts=mesh.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    tree = BVHTree.FromBMesh(mesh)
    mesh.free()
    return tree


def waistcoat(tex, rig, outfit="Hand"):
    """A working man's waistcoat of wool over the hand's shirt, fitted to his torso: a grid
    round it from the hem to the top, shrunk onto a smoothed copy of the shirt
    (fitted_torso), so it follows the chest, the waist and the back and not the shirt's
    folds, smoothed as cloth and kept a few millimetres clear of the shirt itself, more at
    the waistband; its edges turned in, a row of buttons up its front to the V's foot and a
    welt pocket each side. Moved by the shirt's weights, so it goes where the shirt goes."""
    worn = bpy.data.objects[outfit]
    over = tuple((bpy.data.objects[name], None) for name in (outfit + "Front",) if name in bpy.data.objects)
    smooth = fitted_torso(((worn, None),) + over)
    raw = trees(((worn, None),) + over)
    top, hem = table(WAISTCOAT_TOP), table(WAISTCOAT_HEM)
    lift = lambda z: 0.002 + WAISTCOAT_CLEAR(z) + 0.005 * smoothstep(1.0, 0.95, z)
    thetas = [2.0 * math.pi * step / WAISTCOAT_COLUMNS - math.pi for step in range(WAISTCOAT_COLUMNS)]
    rows = WAISTCOAT_ROWS
    count = len(thetas)
    outs = [Vector((math.sin(theta), -math.cos(theta), 0.0)) for theta in thetas]
    # Each corner stays on its own line out from the torso's axis, at its angle and height,
    # so the cloth can never fold: only how far out it stands is worked out. At least the
    # smoothed torso and its lift, and at least clear of the outermost of the shirt itself
    # (a fold, a pocket's flap); then eased as cloth over its neighbours, never in past either.
    heights = [[hem(theta) + (top(theta) - hem(theta)) * row / rows for row in range(rows + 1)] for theta in thetas]

    def reach_of(tree, out, z):
        hit = tree.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH)
        return None if hit[0] is None else REACH - hit[3]

    fitted = [[reach_of(smooth, out, z) for z in heights[at]] for at, out in enumerate(outs)]
    shirt = [[reach_of(raw, out, z) for z in heights[at]] for at, out in enumerate(outs)]
    need = []
    for at in range(count):
        column = []
        for row, z in enumerate(heights[at]):
            # The shirt's outermost about this corner, not only on its line: a placket's foot or
            # a pocket's edge between two lines is covered too; never more than a hand's breadth
            # of the fitted shape out, where a ray at the armpit finds the sleeve.
            about = [shirt[(at + step) % count][r] for step in (-1, 0, 1) for r in (row - 1, row, row + 1) if 0 <= r <= rows]
            about = [value for value in about if value is not None]
            base = fitted[at][row]
            least = [] if base is None else [base + lift(z)]
            if about:
                over = max(about) + WAISTCOAT_CLEAR(z)
                least.append(over if base is None else min(over, base + 0.03))
            column.append(max(least) if least else None)
        need.append(column)
    # A corner whose rays found nothing is bridged from those above and below it.
    for column in need:
        found = [row for row, value in enumerate(column) if value is not None]
        for row in range(len(column)):
            below = [r for r in found if r < row]
            above = [r for r in found if r > row]
            if column[row] is None and below and above:
                a, b = below[-1], above[0]
                column[row] = column[a] + (column[b] - column[a]) * (row - a) / (b - a)
    radial = [list(column) for column in need]
    for _ in range(12):
        eased = [list(column) for column in radial]
        for at in range(count):
            for row in range(rows + 1):
                if radial[at][row] is None:
                    continue
                around = [radial[(at + 1) % count][row], radial[at - 1][row]]
                around += [radial[at][r] for r in (row - 1, row + 1) if 0 <= r <= rows]
                around = [value for value in around if value is not None]
                if around:
                    eased[at][row] = max(need[at][row], radial[at][row] * 0.5 + sum(around) / len(around) * 0.5)
        radial = eased
    where = [
        [None if value is None else Vector((0.0, AXIS_Y, z)) + out * value for value, z in zip(column, heights[at])]
        for at, (column, out) in enumerate(zip(radial, outs))
    ]
    mesh = bmesh.new()
    grid = [[None if point is None else mesh.verts.new(point) for point in column] for column in where]
    faced(mesh, grid, wrap=True)
    metres(mesh)
    # Its edges turned in, so a cut edge shows the cloth's thickness and not a paper rim.
    mesh.normal_update()
    rim = [edge for edge in mesh.edges if edge.is_boundary]
    turned = bmesh.ops.extrude_edge_only(mesh, edges=rim)
    made_verts = [item for item in turned["geom"] if isinstance(item, bmesh.types.BMVert)]
    for vert in made_verts:
        # In toward the axis, along the line the corner stands on.
        vert.co = vert.co - Vector((vert.co.x, vert.co.y - AXIS_Y, 0.0)).normalized() * WAISTCOAT_TURN
    for face in (item for item in turned["geom"] if isinstance(item, bmesh.types.BMFace)):
        face.smooth = True
    mesh.normal_update()
    surface = BVHTree.FromBMesh(mesh)
    # Its buttons up the front, from above the points to the V's foot.
    points = []
    for step in range(WAISTCOAT_BUTTONS):
        z = 0.985 + (WAISTCOAT_TOP[0][1] - 0.022 - 0.985) * step / (WAISTCOAT_BUTTONS - 1)
        hit = surface.ray_cast(Vector((0.0, -REACH, z)), Vector((0.0, 1.0, 0.0)), REACH * 2.0)
        if hit[0] is not None:
            points.append(hit[0])
    buttons(mesh, 1, points, lambda point: Vector((0.0, -1.0, 0.0)), radius=0.0075, lift=0.001)
    # A welt pocket each side: a strip of the cloth laid along it, a dark slit along its top,
    # each a few pieces following the cloth's curve.
    layer = mesh.loops.layers.uv.verify()
    for angle, z, width in WAISTCOAT_WELTS:
        for side in (1.0, -1.0):
            out = Vector((math.sin(angle * side), -math.cos(angle * side), 0.0))
            hit = surface.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH)
            if hit[0] is None:
                continue
            normal = hit[1] if hit[1].dot(out) > 0.0 else -hit[1]
            across = Vector((0.0, 0.0, 1.0)).cross(normal).normalized()
            up = normal.cross(across).normalized()

            def on_cloth(along, height, rise):
                guess = hit[0] + across * along + up * (height + 0.004 * side * along / width * 2.0)
                near = surface.find_nearest(guess)
                place = near[0] if near[0] is not None else guess
                facing = near[1] if near[0] is not None and near[1].dot(normal) > 0.0 else normal
                return place + facing * rise

            steps = 6
            for low, high, slot, rise in ((-0.006, 0.006, 0, 0.0018), (0.006, 0.0085, 1, 0.0012)):
                lower = [mesh.verts.new(on_cloth(width * (k / steps - 0.5), low, rise)) for k in range(steps + 1)]
                upper = [mesh.verts.new(on_cloth(width * (k / steps - 0.5), high, rise)) for k in range(steps + 1)]
                for k in range(steps):
                    face = mesh.faces.new((lower[k], lower[k + 1], upper[k + 1], upper[k]))
                    face.material_index = slot
                    face.smooth = True
                    face.normal_update()
                    if face.normal.dot(normal) < 0.0:
                        face.normal_flip()
                    for loop in face.loops:
                        loop[layer].uv = ((loop.vert.co - hit[0]).dot(across), loop.vert.co.z)
    obj = made(outfit + "Waistcoat", mesh, (tex.material("Waistcoat", None, None, (0.16, 0.11, 0.075), 0.85), button_material(tex)), rig)
    weighed(obj, (worn,))
    vested(worn, obj)
    return obj


def vested(worn, coat, margin=0.025):
    """The outfit again, NAMEVested, for a man who wears the waistcoat (coat): its shirt cut
    away wherever the waistcoat covers it by more than margin from its edges, so nothing of
    the shirt is left under the cloth to show through it as he moves; the trousers, the
    sleeves and what shows at the V and the armholes kept. FigureLook.Dressed draws it."""
    obj = worn.copy()
    obj.data = worn.data.copy()
    obj.name = obj.data.name = worn.name + "Vested"
    for collection in worn.users_collection:
        collection.objects.link(obj)
    shell = bmesh.new()
    shell.from_mesh(coat.data)
    bmesh.ops.delete(shell, geom=[face for face in shell.faces if face.material_index != 0], context="FACES")
    edges = [vert.co.copy() for vert in shell.verts if any(edge.is_boundary for edge in vert.link_edges)]
    cover = BVHTree.FromBMesh(shell)
    shell.free()
    rim = KDTree(len(edges))
    for index, point in enumerate(edges):
        rim.insert(point, index)
    rim.balance()
    shirt = {index for index, material in enumerate(obj.data.materials) if material is not None and material.name.endswith("Shirt")}

    def covered(point):
        out = Vector((point.x, point.y - AXIS_Y, 0.0))
        if out.length < 1e-4:
            return False
        hit = cover.ray_cast(point, out.normalized(), 0.05)
        return hit[0] is not None and rim.find(hit[0])[2] > margin

    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    hidden = [face for face in mesh.faces if face.material_index in shirt and all(covered(vert.co) for vert in face.verts)]
    bmesh.ops.delete(mesh, geom=hidden, context="FACES")
    mesh.to_mesh(obj.data)
    mesh.free()
    print("tailor:", obj.name, "less", len(hidden), "faces of shirt")
    return obj


def button_material(tex):
    return bpy.data.materials.get("Buttons") or tex.material("Buttons", None, None, (0.03, 0.025, 0.02), 0.35)


# The neck, as the rig has it at rest: the neck bone's foot and head (Blender's game-engine
# rig of MPFB), what a collar is stood round.
NECK_FOOT = Vector((0.0, -0.014, 1.463))
NECK_HEAD = Vector((0.0, -0.044, 1.556))
# No neck is thicker than this off its axis: a ray past it has found a shoulder or the chin.
NECK_MOST = 0.075


def neck_axis(z):
    share = (z - NECK_FOOT.z) / (NECK_HEAD.z - NECK_FOOT.z)
    return NECK_FOOT.lerp(NECK_HEAD, share)


def neckline(phi):
    """Where a collar's foot sits round the neck (phi 0 to the front): lowest at the throat."""
    return 1.452 - 0.020 * (0.5 + 0.5 * math.cos(phi)) ** 2


def collar(name, rig, material, height, worn, around=40, gap=0.0, wings=0.0, flare=0.007, skirt=0.0):
    """A collar stood round the neck: a band from neckline() up so high, as far off the neck as
    the skin of the neck is and a little more at its foot, with its inside
    and its rim, so it is a band of stiff linen and not a ribbon; gap leaves its ends that far
    apart at the top in front (where a tie's knot shows), and wings folds a small point out
    from each end over the tie (a wing collar); skirt spreads its foot that far out over the
    shoulders, lying on them (the shirt's yoke round a neckband). Moved by the skin of the
    neck under it and the shirt round its foot. Laid out in metres round it."""
    body = bpy.data.objects["Body"]
    skin = tree(body)
    shoulders = trees(tuple((obj, None) for obj in worn) + ((body, None),))
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.verify()
    rings = {"out_skirt": [], "out_low": [], "out_high": [], "in_high": [], "in_low": []}
    phis = []
    for step in range(around + 1):
        # From one end in front, round the back, to the other: the ends come apart by the gap at the top.
        phi = 2.0 * math.pi * step / around
        phis.append(phi)
    for phi in phis:
        out = Vector((math.sin(phi), -math.cos(phi), 0.0))
        base = neckline(phi)
        # Lower in front than behind, as a collar is cut.
        tall = height * (0.82 + 0.18 * (0.5 - 0.5 * math.cos(phi)))
        # The neck itself, over where the shoulders and the throat rise into it.
        reach = 0.0
        for z in (base + tall * 0.5, base + tall * 0.75):
            c = neck_axis(z)
            hit = skin.ray_cast(c + out * 0.2, -out, 0.2)
            reach = max(reach, 0.2 - hit[3] if hit[0] is not None else 0.06)
        reach = min(reach, NECK_MOST)
        # A stiff collar stands as a cone, a little wider at its foot.
        reach_low = reach + flare
        reach_high = reach + 0.004
        low_c, high_c = neck_axis(base), neck_axis(base + tall)
        # Its ends in front apart at the top by the gap, and meeting at the foot.
        near_end = min(phi, 2.0 * math.pi - phi)
        end = max(0.0, 1.0 - near_end / 0.5) if gap > 0.0 else 0.0
        twist = gap * 0.5 * end / max(reach_high, 0.01) * (1.0 if phi < math.pi else -1.0)
        o_high = Vector((math.sin(phi + twist), -math.cos(phi + twist), 0.0))
        rings["out_low"].append(mesh.verts.new(low_c + out * reach_low))
        if skirt > 0.0:
            spread = low_c + out * (reach_low + skirt)
            # Down from just over the foot, onto the shoulders or the chest: never from as high as the chin.
            down = shoulders.ray_cast(spread + Vector((0.0, 0.0, 0.02)), Vector((0.0, 0.0, -1.0)), 0.2)
            rings["out_skirt"].append(mesh.verts.new(down[0] + Vector((0.0, 0.0, 0.004)) if down[0] is not None else spread))
        rings["out_high"].append(mesh.verts.new(high_c + o_high * reach_high))
        rings["in_high"].append(mesh.verts.new(high_c + o_high * (reach_high - 0.003)))
        rings["in_low"].append(mesh.verts.new(low_c + out * (reach_low - 0.004)))
    order = (("out_skirt",) if skirt > 0.0 else ()) + ("out_low", "out_high", "in_high", "in_low")
    closed = gap <= 0.0
    for a, b in zip(order, order[1:]):
        for step in range(around if not closed else around):
            nxt = step + 1
            face = mesh.faces.new((rings[a][step], rings[a][nxt], rings[b][nxt], rings[b][step]))
            face.smooth = True
    if closed:
        bmesh.ops.remove_doubles(mesh, verts=mesh.verts, dist=1e-5)
    else:
        # The ends, square across the band's thickness.
        for step in (0, around):
            face = mesh.faces.new([rings[name][step] for name in order])
    if wings > 0.0:
        # Each end's top corner folded down and out: a small triangle standing off the end.
        for index, side in ((0, 1.0), (around, -1.0)):
            top = rings["out_high"][index].co.copy()
            a = mesh.verts.new(top + Vector((0.0, -0.002, 0.0)))
            b = mesh.verts.new(top + Vector((0.0, -0.003, -wings)))
            c = mesh.verts.new(top + Vector((side * wings * 0.9, -0.006, -wings * 0.35)))
            mesh.faces.new((a, b, c))
    mesh.normal_update()
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    for face in mesh.faces:
        face.smooth = True
        for loop in face.loops:
            at = loop.vert.co
            loop[layer].uv = (math.atan2(at.x, -(at.y - NECK_FOOT.y)) * 0.07, at.z)
    obj = made(name, mesh, (material,), rig)
    weighed(obj, (body,) + tuple(worn))
    return obj


def opened(obj, slots, low, wide):
    """Takes the front of a garment's neck off — an open shirt's collar, its revers and the
    points of a turned-down collar lying on its chest —: every face of those slots over low,
    within wide of the middle, on the front of the torso. What a panel closes again (panel()).
    How many faces went."""
    mesh = obj.data
    gone = [
        polygon.index
        for polygon in mesh.polygons
        if polygon.material_index in slots and polygon.center.z > low and abs(polygon.center.x) < wide and polygon.center.y < AXIS_Y
    ]
    work = bmesh.new()
    work.from_mesh(mesh)
    work.faces.ensure_lookup_table()
    bmesh.ops.delete(work, geom=[work.faces[index] for index in gone], context="FACES")
    bmesh.ops.delete(work, geom=[vert for vert in work.verts if not vert.link_faces], context="VERTS")
    work.to_mesh(mesh)
    work.free()
    return len(gone)


def tie(name, rig, material, sources, worn, low, high, knot_at, width=(0.030, 0.044), lift=0.004, rows=16):
    """A four-in-hand tie: its blade from the knot down the shirt's front to under the
    waistcoat (low), as wide as width says at the knot and at its foot, lying on whatever
    is outermost there (sources), and its knot, a small block under the collar's front
    (knot_at, its middle). Moved by the weights of what it lies on (worn)."""
    found = trees(sources)
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.verify()
    rows_of = []
    for row in range(rows + 1):
        z = high - (high - low) * row / rows
        half = (width[0] + (width[1] - width[0]) * row / rows) * 0.5
        line = []
        for x in (-half, -half * 0.5, 0.0, half * 0.5, half):
            hit = found.ray_cast(Vector((x, -REACH, z)), Vector((0.0, 1.0, 0.0)), REACH * 2.0)
            y = hit[0].y if hit[0] is not None else -0.12
            # Its middle stands a little proud of its edges, as a blade folded over its lining does.
            line.append(mesh.verts.new((x, y - lift - 0.002 * (1.0 - abs(x) / max(half, 1e-4)), z)))
        rows_of.append(line)
    for upper, lower in zip(rows_of, rows_of[1:]):
        for at in range(4):
            face = mesh.faces.new((upper[at], upper[at + 1], lower[at + 1], lower[at]))
            face.smooth = True
    mesh.normal_update()
    for face in mesh.faces:
        face.smooth = True
        for loop in face.loops:
            loop[layer].uv = (loop.vert.co.x, loop.vert.co.z)
    # The knot: a block a little wider at the top, standing off the collar's foot.
    kx, ky, kz = knot_at
    corners = []
    for z, half, depth in ((kz + 0.014, 0.015, 0.012), (kz - 0.014, 0.010, 0.010)):
        for x, y in ((-half, ky - depth), (half, ky - depth), (half, ky + 0.002), (-half, ky + 0.002)):
            corners.append(mesh.verts.new((kx + x, y, z)))
    top, bottom = corners[:4], corners[4:]
    for at in range(4):
        face = mesh.faces.new((top[at], bottom[at], bottom[(at + 1) % 4], top[(at + 1) % 4]))
        face.smooth = True
    mesh.faces.new(top)
    middle = Vector((kx, ky - 0.005, kz))
    for face in mesh.faces:
        face.normal_update()
        centre = face.calc_center_median()
        # The blade looks forward; the knot's faces away from its middle.
        away = Vector((0.0, -1.0, 0.0)) if centre.z < kz - 0.016 else centre - middle
        if face.normal.dot(away) < 0.0:
            face.normal_flip()
        for loop in face.loops:
            loop[layer].uv = (loop.vert.co.x, loop.vert.co.z)
    obj = made(name, mesh, (material,), rig)
    weighed(obj, worn)
    return obj


def linen(tex):
    """The starched white of a collar, a shirt's front and its cuffs."""
    return bpy.data.materials.get("Collar") or tex.material("Collar", None, None, (0.85, 0.85, 0.82), 0.5)


def silk(tex):
    return bpy.data.materials.get("Tie") or tex.material("Tie", None, None, (0.04, 0.035, 0.04), 0.4)


# How each coated outfit is closed to the throat: where its shirt's open neck is cut from,
# where its waistcoat's V comes to its point and how fast it opens above it (radians a
# metre), how low its waistcoat and its starched front go, and its collar's height and wings.
COATED = {
    "Suit": dict(shirt_from=1.33, vee_point=1.30, vee_opens=4.0, vest_hem=1.04, bib_hem=1.16, collar=0.056, wings=0.018),
    "Jacket": dict(shirt_from=1.33, vee_point=1.31, vee_opens=4.0, vest_hem=0.93, bib_hem=1.20, collar=0.048, wings=0.0),
}

# How far round the torso what is made in a coat's V goes in under the coat's edge.
TUCK = 0.06


def coated(tex, rig, outfit):
    """A coat's outfit buttoned up as in 1912 (COATED): a starched front closing its shirt's
    open neck under a high stand collar, a tie from the collar's front down under a
    waistcoat of the coat's own cloth, which fills the coat's V to high on the chest — and
    the shirt's open neck cut away under them. Each a mesh of its own, OUTFIT + Front,
    Collar, Tie and Waistcoat, worn with the outfit."""
    told = COATED[outfit]
    worn = bpy.data.objects[outfit]
    body = bpy.data.objects["Body"]
    shirt = slot_of(worn, "Shirt")
    coat_slot = slot_of(worn, "Coat")
    counts = dict(collar=cut(worn, lambda island: shirt in island["slots"] and island["low"].z > 1.39))
    coat = tree(worn, {coat_slot})
    known = {}

    def open_at(z, side):
        key = (round(z, 4), side)
        if key not in known:
            known[key] = vee(coat, z, side)
        return known[key]

    white = linen(tex)
    top = neckline(0.0) + 0.012
    front = strips(
        outfit + "Front", rig, (white,), ((worn, {shirt}), (body, None)), (worn, body), coat, 20, told["bib_hem"], top,
        lambda z: [(-min(open_at(z, -1) + TUCK, 0.9), min(open_at(z, 1) + TUCK, 0.9))], 0.004, columns=21, envelope=2,
    )
    neck = collar(outfit + "Collar", rig, white, told["collar"], (worn,), gap=0.022, wings=told["wings"])
    # The knot stands on whatever is further forward at the collar's front: its foot or the shirt's front.
    front_y = min(
        min(vert.co.y for vert in neck.data.vertices if abs(vert.co.x) < 0.02 and vert.co.z < neckline(0.0) + 0.02),
        min(vert.co.y for vert in front.data.vertices if abs(vert.co.x) < 0.02 and vert.co.z > neckline(0.0) - 0.02),
    )
    knot = (0.0, front_y + 0.002, neckline(0.0) + 0.008)
    cravat = tie(outfit + "Tie", rig, silk(tex), ((front, None),), (worn,), told["vee_point"] - 0.03, neckline(0.0) + 0.002, knot)

    inner = lambda z: max(-0.03, (z - told["vee_point"]) * told["vee_opens"])
    high = told["vee_point"]
    while high < 1.46 and inner(high + 0.005) < open_at(high + 0.005, 1) + TUCK * 0.5:
        high += 0.005
    vest = strips(
        outfit + "Waistcoat", rig, (worn.data.materials[coat_slot],), ((worn, {shirt}), (body, None), (front, None), (cravat, None)), (worn,), coat,
        24, told["vest_hem"], high,
        lambda z: [(-(open_at(z, -1) + TUCK), -inner(z)), (inner(z), open_at(z, 1) + TUCK)], 0.006, columns=9, envelope=1,
    )
    counts["borrowed"] = borrowed(vest, worn, coat_slot, Vector((0.0, 0.0, 1.2)), Vector((0.0, -1.0, 0.0)))
    counts["neck"] = opened(worn, {shirt}, told["shirt_from"], 0.12)
    return counts


def vee(coat, z, side, most=1.2, step=0.01):
    """How far round the torso a coat's V is open at a height, to one side (1 the figure's
    left, -1 its right): the angle out from the middle at which the coat is first met."""
    theta = 0.0
    while theta < most:
        out = Vector((math.sin(theta * side), -math.cos(theta * side), 0.0))
        if coat.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH)[0] is not None:
            return theta
        theta += step
    return most


def strips(name, rig, materials, sources, worn, coat, rows, low, high, spans, lift, columns=10, envelope=1):
    """Cloth in a coat's V, laid row by row: at each of rows + 1 heights from low to high,
    each span spans(z) gives — a (from, to) of angles round the torso — a row of corners
    from one to the other, cast in onto what is outermost (sources) and lifted, never out
    past the coat over it (UNDER_COAT under it). Its corners follow the coat's edge row by
    row, so the edge is the coat's and not a staircase. Moved by the weights of worn."""
    found = trees(sources)
    mesh = bmesh.new()
    pieces = None
    radials = []
    for row in range(rows + 1):
        z = low + (high - low) * row / rows
        line = []
        for start, end in spans(z):
            cells = []
            for at in range(columns):
                theta = start + (end - start) * at / (columns - 1)
                out = Vector((math.sin(theta), -math.cos(theta), 0.0))
                hit = found.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH)
                cells.append((theta, z, REACH - hit[3] if hit[0] is not None else None))
            line.append(cells)
        radials.append(line)
        pieces = len(line) if pieces is None else min(pieces, len(line))
    # The highest of what is round each corner, smoothed, as shell()'s envelope.
    for piece in range(pieces):
        grid = [[cell for cell in line[piece]] for line in radials]
        raised = []
        for row, cells in enumerate(grid):
            raised.append([])
            for at, (theta, z, radial) in enumerate(cells):
                near = [
                    grid[r][c][2]
                    for r in range(max(0, row - envelope), min(len(grid), row + envelope + 1))
                    for c in range(max(0, at - envelope), min(columns, at + envelope + 1))
                    if grid[r][c][2] is not None
                ]
                raised[-1].append(max(near) if near else None)
        corners = []
        for row, cells in enumerate(grid):
            corners.append([])
            for at, (theta, z, radial) in enumerate(cells):
                reach = raised[row][at]
                if reach is None:
                    corners[-1].append(None)
                    continue
                out = Vector((math.sin(theta), -math.cos(theta), 0.0))
                reach += lift
                over = coat.ray_cast(Vector((0.0, AXIS_Y, z)) + out * REACH, -out, REACH) if coat is not None else (None,)
                if over[0] is not None and REACH - over[3] - UNDER_COAT < reach:
                    reach = max(REACH - over[3] - UNDER_COAT, (radial or reach - lift) + 0.0005)
                corners[-1].append(mesh.verts.new(Vector((0.0, AXIS_Y, z)) + out * reach))
        for row in range(len(corners) - 1):
            for at in range(columns - 1):
                quad = (corners[row][at], corners[row][at + 1], corners[row + 1][at + 1], corners[row + 1][at])
                if all(corner is not None for corner in quad):
                    face = mesh.faces.new(quad)
                    face.smooth = True
    mesh.normal_update()
    for face in mesh.faces:
        centre = face.calc_center_median()
        if face.normal.dot(Vector((centre.x, centre.y - AXIS_Y, 0.0))) < 0.0:
            face.normal_flip()
    metres(mesh)
    obj = made(name, mesh, materials, rig)
    weighed(obj, worn)
    return obj


# The hand's shirt closed to a neckband: where its open neck is cut from and how wide, how
# far over the shirt either side the placket that closes it goes and how low, and the band's
# height and how far out its foot spreads onto the shoulders.
PLACKET = dict(shirt_from=1.20, wide=0.10, over=0.12, hem=1.14, band=0.024, skirt=0.035)


def collarless(tex, rig, outfit="Hand"):
    """The hand's shirt as a working man's of 1912: its turned-down collar and its open neck
    cut away, the neck closed by a placket of the shirt's own cloth up to a plain neckband,
    buttoned. Two meshes, HandFront and HandBand, in the shirt's material laid on its cloth
    (borrowed()), so they are the shirt and take its tint."""
    worn = bpy.data.objects[outfit]
    body = bpy.data.objects["Body"]
    shirt = slot_of(worn, "Shirt")
    cloth = worn.data.materials[shirt]
    counts = dict(collar=cut(worn, lambda island: shirt in island["slots"] and island["low"].z > 1.38))
    # The shirt as it was, for the placket to be laid over: under its open neck the body is cut away.
    before_obj = bpy.data.objects.new(outfit + "Before", worn.data.copy())
    counts["neck"] = opened(worn, {shirt}, PLACKET["shirt_from"], PLACKET["wide"])
    # The placket: the shirt's open neck closed, row by row from where the shirt is met
    # either side of the middle, a little way over it.
    whole = tree(worn, {shirt})
    widest = {1: 0.0, -1: 0.0}

    def open_at(z, side):
        # Never narrower than the row under it (strips() lays its rows from the hem up), so its edge runs clean up to the neck.
        widest[side] = max(widest[side], min(vee(whole, z, side), 0.9))
        return widest[side]

    front = strips(
        outfit + "Front", rig, (cloth, button_material(tex)), ((before_obj, {shirt}), (body, None)), (worn, body), None, 18,
        PLACKET["hem"], neckline(0.0) + 0.012,
        lambda z: [(-(open_at(z, -1) + PLACKET["over"]), open_at(z, 1) + PLACKET["over"])], 0.003, columns=13, envelope=2,
    )
    gone = before_obj.data
    bpy.data.objects.remove(before_obj)
    bpy.data.meshes.remove(gone)
    # Its buttons down the middle, on a fresh bmesh joined into it.
    mesh = bmesh.new()
    mesh.from_mesh(front.data)
    found = tree(front)
    points = []
    for z in (1.415, 1.355, 1.295, 1.235):
        hit = found.ray_cast(Vector((0.0, -REACH, z)), Vector((0.0, 1.0, 0.0)), REACH * 2.0)
        if hit[0] is not None:
            points.append(hit[0])
    buttons(mesh, 1, points, lambda point: Vector((0.0, -1.0, 0.0)), radius=0.005)
    mesh.to_mesh(front.data)
    mesh.free()
    counts["front"] = borrowed(front, worn, shirt, Vector((0.0, 0.0, 1.2)), Vector((0.0, -1.0, 0.0)))
    weighed(front, (worn, body))
    band = collar(outfit + "Band", rig, cloth, PLACKET["band"], (worn, front), flare=0.006, skirt=PLACKET["skirt"])
    counts["band"] = borrowed(band, worn, shirt, Vector((0.0, 0.0, 1.2)), Vector((0.0, -1.0, 0.0)))
    return counts


def cuffs(tex, rig, outfit="Jacket", show=0.012, around=20):
    """A shirt's white cuffs showing past a coat's sleeves: at each sleeve's end a short tube
    of linen from inside it out past it by show, a little narrower than the sleeve's mouth,
    its end turned in a little. Moved by the forearm and the hand as the sleeve's
    end and the wrist under it are (weighed()). One mesh, OUTFIT + Cuffs."""
    worn = bpy.data.objects[outfit]
    body = bpy.data.objects["Body"]
    mesh = bmesh.new()
    for side in (1.0, -1.0):
        end = max(vert.co.x * side for vert in worn.data.vertices)
        # The sleeve's mouth: what of it is within a few centimetres of its end (it is cut on a slant).
        mouth = [vert.co for vert in worn.data.vertices if vert.co.x * side > end - 0.025]
        low_y, high_y = min(co.y for co in mouth), max(co.y for co in mouth)
        low_z, high_z = min(co.z for co in mouth), max(co.z for co in mouth)
        centre = Vector((0.0, (low_y + high_y) * 0.5, (low_z + high_z) * 0.5))
        sleeve = (high_y - low_y + high_z - low_z) * 0.25
        end -= 0.012
        rings = []
        # Its end turned in a few millimetres, a lip of starched linen round the wrist.
        for x, radius in ((end - 0.02, sleeve - 0.004), (end, sleeve - 0.005), (end + show, sleeve - 0.006), (end + show + 0.001, sleeve - 0.012)):
            ring = []
            for step in range(around):
                angle = 2.0 * math.pi * step / around
                ring.append(mesh.verts.new((x * side, centre.y + math.cos(angle) * radius, centre.z + math.sin(angle) * radius)))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for step in range(around):
                after = (step + 1) % around
                # Wound to look out from the forearm, and at the end toward the hand.
                corners = (a[step], a[after], b[after], b[step])
                face = mesh.faces.new(corners if side > 0.0 else tuple(reversed(corners)))
                face.smooth = True
    mesh.normal_update()
    layer = mesh.loops.layers.uv.verify()
    for face in mesh.faces:
        for loop in face.loops:
            co = loop.vert.co
            loop[layer].uv = (math.atan2(co.y, co.z - 1.40) * 0.03, co.x)
    obj = made(outfit + "Cuffs", mesh, (linen(tex),), rig)
    weighed(obj, (worn, body), bones=FOREARMS)
    return obj


# A bowler: its crown up from its band (height over the band's foot, half width, half
# length), round as a bowl, and its brim's reach past the band, curled up at the sides.
BOWLER_CROWN = ((0.000, 0.094, 0.115), (0.022, 0.097, 0.118), (0.048, 0.097, 0.117), (0.074, 0.089, 0.107), (0.096, 0.072, 0.086), (0.111, 0.047, 0.056), (0.119, 0.022, 0.026))
BOWLER_BRIM = 0.040
BOWLER_CURL = 0.016


def bowler(tex, rig, centre, slope, around=32):
    """A bowler of 1912 — a hard felt crown, round as a bowl, over a narrow brim rolled up at
    the sides and dipping fore and aft —, with a grosgrain band round its foot (a second
    slot). Worn where the cap is, level over the hair cut along its band (the cap's), and
    carried by the head. Laid out in metres on its felt."""
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.verify()

    def ring(rise, half_x, half_y, curl=0.0):
        made_ = []
        for step in range(around):
            angle = 2.0 * math.pi * step / around
            x = math.sin(angle) * half_x
            y = -math.cos(angle) * half_y
            # Rolled up at the sides, so the brim's edge rises where it is furthest from fore and aft.
            lift = curl * math.sin(angle) ** 2 - curl * 0.25 * math.cos(angle) ** 2
            made_.append(mesh.verts.new((centre.x + x, centre.y + y, centre.z + rise + slope * y + lift)))
        return made_

    first_x, first_y = BOWLER_CROWN[0][1], BOWLER_CROWN[0][2]
    rings = [
        ring(0.002, first_x + BOWLER_BRIM, first_y + BOWLER_BRIM, BOWLER_CURL),
        ring(-0.001, first_x + BOWLER_BRIM * 0.55, first_y + BOWLER_BRIM * 0.55, BOWLER_CURL * 0.3),
    ]
    for rise, half_x, half_y in BOWLER_CROWN:
        rings.append(ring(rise, half_x, half_y))
    top = mesh.verts.new((centre.x, centre.y, centre.z + BOWLER_CROWN[-1][0] + 0.004 + slope * 0.0))
    for lower, upper in zip(rings, rings[1:]):
        for step in range(around):
            after = (step + 1) % around
            mesh.faces.new((lower[step], lower[after], upper[after], upper[step]))
    for step in range(around):
        mesh.faces.new((rings[-1][step], rings[-1][(step + 1) % around], top))
    # The brim's underside, back in to the band, so it has a thickness and is seen from below.
    under = [ring(-0.004, first_x + BOWLER_BRIM, first_y + BOWLER_BRIM, BOWLER_CURL), ring(-0.004, first_x + 0.003, first_y + 0.003)]
    for step in range(around):
        after = (step + 1) % around
        mesh.faces.new((rings[0][after], rings[0][step], under[0][step], under[0][after]))
        mesh.faces.new((under[0][after], under[0][step], under[1][step], under[1][after]))
    mesh.normal_update()
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    for face in mesh.faces:
        flat = abs(face.normal.z) > 0.6
        face.smooth = True
        for loop in face.loops:
            at = loop.vert.co
            loop[layer].uv = (at.x, at.y) if flat else (math.atan2(at.x, -(at.y - centre.y)) * 0.1, at.z)
    obj = made("Bowler", mesh, (tex.material("Bowler", None, None, (0.03, 0.028, 0.026), 0.75), tex.material("Hatband", None, None, (0.01, 0.01, 0.01), 0.5)), rig)
    for polygon in obj.data.polygons:
        rise = sum(obj.data.vertices[index].co.z - (centre.z + slope * (obj.data.vertices[index].co.y - centre.y)) for index in polygon.vertices) / len(polygon.vertices)
        if 0.003 < rise < 0.024 and abs(polygon.normal.z) < 0.6:
            polygon.material_index = 1
    smooth = obj.modifiers.new("Subdivision", "SUBSURF")
    smooth.levels = 1
    obj.modifiers.move(len(obj.modifiers) - 1, 0)
    group = obj.vertex_groups.new(name="head")
    group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    return obj
