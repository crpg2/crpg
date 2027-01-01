"""Writes the files of a Bannerlord scene without the editor: terrain.bin, flora.bin, navmesh.bin and scene.xscene.

Arrays of the terrain are indexed [y][x]. Terrain nodes are 100 m wide with 65 vertices per side, and nodes share their
edges, so a terrain of N x N nodes is an array of 64 N + 1 values per side.
"""

import copy
import os
import shutil
import struct
import time
import uuid
import xml.etree.ElementTree as ET

import cv2
import lz4.block
import numpy as np
from scipy.spatial import Delaunay

NODE_SIZE = 100.0
NODE_QUADS = 64
VERTEX_SPACING = NODE_SIZE / NODE_QUADS
MIN_HEIGHT, MAX_HEIGHT = -100.0, 500.0
MAX_LAYERS = 16
SEASONS = ("summer", "fall", "winter", "spring")


def _block(data):
    compressed = lz4.block.compress(data, mode="high_compression", store_size=False)
    return struct.pack("<5Q", 3, len(data), len(compressed) + 40, 0, 0) + compressed


def _unblock(data):
    return lz4.block.decompress(data[40:], uncompressed_size=struct.unpack_from("<Q", data, 8)[0])


def _png(image):
    data = cv2.imencode(".png", image)[1].tobytes()
    return struct.pack("<I", len(data)) + data


def _tile(array, x, y):
    return array[y * NODE_QUADS:(y + 1) * NODE_QUADS + 1, x * NODE_QUADS:(x + 1) * NODE_QUADS + 1]


def write_terrain(path, heights, weights):
    """weights: one array of 0-255 per layer, the first layer being the ground under all the others."""
    nodes = (heights.shape[0] - 1) // NODE_QUADS
    tiles = [(x, y) for y in range(nodes) for x in range(nodes)]
    encoded = np.rint((heights - MIN_HEIGHT) / (MAX_HEIGHT - MIN_HEIGHT) * 65535).astype(np.uint16)

    slope_y, slope_x = np.gradient(heights, VERTEX_SPACING)
    length = np.sqrt(slope_x ** 2 + slope_y ** 2 + 1)
    normals = np.zeros(heights.shape + (4,), np.uint8)  # OpenCV order: blue, green, red, alpha.
    normals[..., 0] = 63
    normals[..., 1] = np.rint((1 - slope_y / length) * 127.5)
    normals[..., 2] = np.rint((1 - slope_x / length) * 127.5)

    def encode_weights(x, y):
        data = b""
        for layer in range(MAX_LAYERS):
            used = layer < len(weights) and (layer == 0 or bool(_tile(weights[layer], x, y).any()))
            data += struct.pack("<I", used) + (_png(_tile(weights[layer], x, y).copy()) if used else b"")
        return data

    no_index = _png(np.full((nodes * 256, nodes * 256), 255, np.uint8))
    vertices = (NODE_QUADS + 1) ** 2
    physics = b"".join(struct.pack("<2I", season, vertices) + bytes(vertices) for season in range(len(SEASONS)))
    sections = [
        (b"MIDX", None, no_index * len(SEASONS)),
        (b"HGHT", [_png(_tile(encoded, x, y).copy()) for x, y in tiles], None),
        (b"NRML", [_png(_tile(normals, x, y).copy()) for x, y in tiles], None),
        (b"WGHT", [encode_weights(x, y) for x, y in tiles], None),
        (b"PHYM", [physics] * len(tiles), None),
    ]

    header, body = b"ZGR6RTRN" + struct.pack("<I", 2), b""
    body_start = len(header) + 20 * len(sections)
    for name, parts, data in sections:
        offsets = b""
        if parts is not None:
            data = b"".join(parts)
            offsets = np.cumsum([0] + [len(p) for p in parts[:-1]]).astype("<u4").tobytes()
        block = _block(data)
        header += name + struct.pack("<4I", 1, body_start + len(body), len(block), len(data))
        body += offsets + block
    with open(path, "wb") as f:
        f.write(header + body)


def read_heights(path):
    with open(path, "rb") as f:
        data = f.read()
    sections = {data[o:o + 4]: struct.unpack_from("<4I", data, o + 4) for o in range(12, 112, 20)}
    _, start, size, _ = sections[b"HGHT"]
    end = sections[b"NRML"][1]
    offsets = np.frombuffer(data[start:end - size], "<u4")
    tiles = _unblock(data[end - size:end])
    nodes = int(len(offsets) ** 0.5)
    heights = np.zeros((nodes * NODE_QUADS + 1,) * 2)
    for i, offset in enumerate(offsets):
        length = struct.unpack_from("<I", tiles, offset)[0]
        image = cv2.imdecode(np.frombuffer(tiles, np.uint8, length, offset + 4), cv2.IMREAD_UNCHANGED)
        _tile(heights, i % nodes, i // nodes)[:] = image / 65535 * (MAX_HEIGHT - MIN_HEIGHT) + MIN_HEIGHT
    return heights


def write_flora(path, instances):
    """instances: (kind, variation, (x, y, z), rotation, scale)."""
    data = b""
    for kind, variation, position, rotation, scale in instances:
        c, s = np.cos(rotation) * scale, np.sin(rotation) * scale
        frame = (c, s, 0, 0, -s, c, 0, 0, 0, 0, scale, 0, *position, 1)
        data += struct.pack("<I", len(kind)) + kind.encode() + struct.pack("<I20f", variation, *frame, 1, 1, 1, 1)
    with open(path, "wb") as f:
        f.write(b"FLR2" + struct.pack("<2I", len(data) + 4, len(instances)) + data)


def build_mirrored_navmesh(height_at, half_width, half_depth, center, holes, spacing=10.0, max_error=0.25):
    """Triangles over a rectangle, the same on both sides of the line y = center.

    holes: (x, y, radius) of the obstacles of the south side, in coordinates relative to the center.
    """
    def ground(points):
        return height_at(points[:, 0] + center, points[:, 1] + center)

    xs = np.linspace(-half_width, half_width, int(round(2 * half_width / spacing)) + 1)
    ys = np.linspace(-half_depth, 0, int(round(half_depth / spacing)) + 1)
    points = np.array([(x, y) for y in ys for x in xs])
    rings, centers = [], []
    for x, y, radius in holes:
        points = points[np.hypot(points[:, 0] - x, points[:, 1] - y) > radius + 1.5]
        angles = np.arange(8) * np.pi / 4 + np.pi / 8
        rings += [(x + radius * np.cos(a), y + radius * np.sin(a)) for a in angles]
        centers.append((x, y))
    points = np.vstack([points, np.array(rings + centers).reshape(-1, 2)])

    for _ in range(4):
        triangles = Delaunay(points).simplices
        edges = np.unique(np.sort(np.vstack([triangles[:, [0, 1]], triangles[:, [1, 2]], triangles[:, [2, 0]]]), axis=1), axis=0)
        middles = (points[edges[:, 0]] + points[edges[:, 1]]) / 2
        z = ground(points)
        errors = np.abs(ground(middles) - (z[edges[:, 0]] + z[edges[:, 1]]) / 2)
        added = middles[(errors > max_error) & (np.linalg.norm(points[edges[:, 0]] - points[edges[:, 1]], axis=1) > 3)]
        for x, y, radius in holes:
            added = added[np.hypot(added[:, 0] - x, added[:, 1] - y) > radius + 1.5]
        if len(added) == 0:
            break
        points = np.vstack([points, added])

    triangles = Delaunay(points).simplices
    if centers:
        center_ids = [int(np.argmin(np.hypot(points[:, 0] - x, points[:, 1] - y))) for x, y in centers]
        triangles = triangles[~np.isin(triangles, center_ids).any(axis=1)]
    a, b, c = (points[triangles[:, i]] for i in range(3))
    areas = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    triangles[areas < 0] = triangles[areas < 0][:, ::-1]
    triangles = triangles[np.abs(areas) > 1e-6]

    on_axis = points[:, 1] == 0
    mirrored_ids = np.where(on_axis, np.arange(len(points)), len(points) + np.cumsum(~on_axis) - 1)
    vertices = np.vstack([points, points[~on_axis] * (1, -1)])
    faces = np.vstack([triangles, mirrored_ids[triangles][:, ::-1]])
    used, faces = np.unique(faces, return_inverse=True)
    vertices, faces = vertices[used], faces.reshape(-1, 3)
    return np.column_stack([vertices + center, ground(vertices)]), faces


def write_navmesh(path, vertices, faces):
    edge_ids, edges, face_data = {}, [], b""
    for face in faces.tolist():
        ids = []
        for a, b in zip(face, face[1:] + face[:1]):
            key = (min(a, b), max(a, b))
            if key not in edge_ids:
                edge_ids[key] = len(edges)
                edges.append((-1, a, b, -1, -1))
            ids.append(edge_ids[key])
        face_data += struct.pack("<7i4iiB", 3, *face, *ids, 2, 0, 0, 0, -1, 1)
    data = (b"NMG8" + struct.pack("<I", len(vertices)) + vertices.astype("<f4").tobytes()
            + struct.pack("<I", len(edges)) + np.array(edges, "<i4").tobytes()
            + struct.pack("<I", len(faces)) + face_data + struct.pack("<I", 32) + bytes(256))
    block = _block(data)
    with open(path, "wb") as f:
        f.write(b"RNM1" + struct.pack("<I", len(block)) + block)


def _vector(values):
    return ", ".join(f"{v:.3f}" for v in values)


class SceneBuilder:
    """scene.xscene made from an existing scene, which gives the atmosphere, the ground layers and the entities to copy."""

    def __init__(self, template_path):
        self.template_path = template_path
        self.root = ET.parse(os.path.join(template_path, "scene.xscene")).getroot()
        self.template = copy.deepcopy(self.root)
        self.entities = self.root.find("entities")
        self.entities.clear()
        self.paths = self.root.find("Paths")
        self.paths.clear()
        self.terrain = self.root.find("terrain")

    @property
    def layer_names(self):
        return [layer.get("name") for layer in self.terrain.find("layers")]

    def set_environment(self, name, value):
        next(p for p in self.root.iter("property") if p.get("name") == name).set("value", value)

    def copy_entity(self, **attributes):
        """A copy of the first entity of the template with these attributes."""
        return copy.deepcopy(next(
            e for e in self.template.iter("game_entity") if all(e.get(k) == v for k, v in attributes.items())))

    def place(self, entity, position, rotation=0.0, scale=None, parent=None):
        transform = entity.find("transform")
        transform.attrib = {"position": _vector(position), "rotation_euler": _vector((0, 0, rotation))}
        if scale is not None:
            transform.set("scale", _vector(np.broadcast_to(scale, 3)))
        (self.entities if parent is None else parent).append(entity)
        return entity

    def add_prefab(self, prefab, position, rotation=0.0, scale=None):
        entity = ET.Element("game_entity", prefab=prefab)
        ET.SubElement(entity, "transform")
        return self.place(entity, position, rotation, scale)

    def add_barrier(self, name, points):
        """A closed wall around the map, like the one of the template."""
        self.entities.append(self.copy_entity(name=name))
        path = copy.deepcopy(next(p for p in self.template.iter("path") if p.get("name") == name))
        container = path.find("points")
        container.clear()
        for p in points:
            point = ET.SubElement(container, "point", position=_vector(p), scale=_vector((1, 1, 1)),
                                  color=_vector((1, 1, 1, 1)), rotation="0.00000, 0.00000, 0.00000, 1.00000")
            ET.SubElement(point, "first_tangent", position=_vector((p[0] + 1, p[1], p[2])))
            ET.SubElement(point, "second_tangent", position=_vector((p[0] - 1, p[1], p[2])))
        self.paths.append(path)

    def _set_nodes(self, heights, weights):
        count = (heights.shape[0] - 1) // NODE_QUADS
        self.terrain.set("node_dimension_x", str(count))
        self.terrain.set("node_dimension_y", str(count))
        nodes = self.terrain.find("nodes")
        nodes.clear()
        for x in range(count):
            for y in range(count):
                tile = _tile(heights, x, y)
                used = [i == 0 or bool(_tile(w, x, y).any()) for i, w in enumerate(weights)]
                mask = str(sum(1 << i for i, u in enumerate(used) if u))
                curvature = np.abs(np.diff(tile, 2, axis=0)).mean() + np.abs(np.diff(tile, 2, axis=1)).mean()
                node = ET.SubElement(nodes, "node", idx=str(x), idy=str(y), occluders_enabled="true")
                for season in SEASONS:
                    node.set(f"layer_is_used_mask_{season}", mask)
                node.set("layer_is_used_mask", "true")
                node.set("height_complexity", f"{min(0.2 + 10 * curvature, 1):.3f}")
                node.set("min_height", f"{tile.min():.3f}")
                node.set("max_height", f"{tile.max():.3f}")
                levels = ET.SubElement(node, "texture_levels")
                for name, value in (("heightmap_level", 6), ("min_heightmap_level", 2), ("normalmap_level", 6)):
                    ET.SubElement(levels, "variable", name=name, value=str(value))
                weightmaps = ET.SubElement(levels, "variable", name="weightmap_levels")
                for i in range(MAX_LAYERS):
                    ET.SubElement(weightmaps, "variable", layer=str(i), value="6" if i < len(used) and used[i] else "0")

    def write(self, path, heights, weights, flora, navmesh):
        name = os.path.basename(path)
        size = heights.shape[0] // NODE_QUADS * NODE_SIZE
        os.makedirs(path, exist_ok=True)
        self.root.set("name", name)
        self.root.set("unique_token", "{" + str(uuid.uuid5(uuid.NAMESPACE_URL, name)).upper() + "}")
        self.root.set("revision", str(int(time.time() * 1000)))  # Clients can't join a server that has another revision.
        self.set_environment("physics_world_min", "0.000, 0.000")
        self.set_environment("physics_world_max_", _vector((size, size)))
        self.set_environment("gi_data_exists", "false")
        self._set_nodes(heights, weights)
        ET.indent(self.root, "\t")
        ET.ElementTree(self.root).write(os.path.join(path, "scene.xscene"), encoding="utf-8", xml_declaration=True)
        shutil.copyfile(os.path.join(self.template_path, "atmosphere.xml"), os.path.join(path, "atmosphere.xml"))
        write_terrain(os.path.join(path, "terrain.bin"), heights, weights)
        write_flora(os.path.join(path, "flora.bin"), flora)
        write_navmesh(os.path.join(path, "navmesh.bin"), *navmesh)
