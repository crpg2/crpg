"""Generates crpg_captain_riverplain, a plain cut by a river for captain mode.

The map is the same on both sides of the river, so every flag is as easy to reach and to hold for both teams: captain mode
raises a single random flag per round. Its playable area is 4 times the one of crpg_captain_howlingmeadow, which also gives
the atmosphere and the ground layers.

  python captain_riverplain.py                writes the scene in the cRPG module of the game
  python captain_riverplain.py --preview map.png

Positions are in meters from the center of the map: u to the east, v to the north. Attackers are in the south.
"""

import argparse
import copy
import os

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates

import scene

NAME = "crpg_captain_riverplain"
TEMPLATE = "crpg_captain_howlingmeadow"
SEED = 7

NODES = 12
CENTER = NODES * scene.NODE_SIZE / 2
HALF_WIDTH, HALF_DEPTH = 360.0, 320.0
SOFT_HALF_WIDTH, SOFT_HALF_DEPTH = 345.0, 292.0

# 504 spawn points per team for 400 bots. Captain mode builds the deployment zones from them. They are as far as the border
# allows, so that a team has time to get organized when the other one charges.
SPAWN_COLUMNS, SPAWN_ROWS = 84, 6
SPAWN_HALF_WIDTH = 220.0
SPAWN_FRONT, SPAWN_ROW_SPACING = 230.0, 5.0
SPAWN_REAR = SPAWN_FRONT + (SPAWN_ROWS - 1) * SPAWN_ROW_SPACING

WATER_LEVEL = 0.0
RIVER_DEPTH = 1.1  # Chests stay above the water, or soldiers would drown.
FORD_DEPTH = 0.35
BANK_HEIGHT = 1.6

ISLAND = 0.0
WEST_FORD, EAST_FORD = -170.0, 170.0
FLANK_FORDS = (-285.0, 285.0)
FLAGS = {"A": ISLAND, "B": WEST_FORD, "C": EAST_FORD}


def bump(u, v, center_u, center_v, radius_u, radius_v, angle=0.0):
    """1 at the center, about 0 from the radius."""
    c, s = np.cos(angle), np.sin(angle)
    x, y = u - center_u, v - center_v
    return np.exp(-2.5 * (((c * x + s * y) / radius_u) ** 2 + ((c * y - s * x) / radius_v) ** 2))


def smoothstep(start, end, x):
    t = np.clip((x - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def compute_side(u, v):
    """Hills and hollows of the south side, added to the plain."""
    # Ridge in front of the island, curved around it, with a gap on each side to go down to the water.
    ridge_v = -66 - (u / 60) ** 2 * 12
    height = 3.4 * np.exp(-((v - ridge_v) / 9) ** 2) * np.exp(-(u / 38) ** 6)
    # Twin mounds between the ridge and the west hill.
    height += 3.2 * bump(u, v, -78, -98, 22, 16) + 2.8 * bump(u, v, -92, -52, 17, 14)
    # Hill over the west ford.
    height += 6.5 * bump(u, v, -168, -82, 46, 34, 0.15)
    # Gully to walk from the plain to the east bank under cover.
    gully_u = 88 + 9 * np.sin(v / 17)
    height -= 2.4 * np.exp(-((u - gully_u) / 7) ** 2) * smoothstep(-132, -112, v) * smoothstep(-6, -26, v)
    height += 1.0 * np.exp(-((u - gully_u - 15) / 7) ** 2) * smoothstep(-125, -105, v) * smoothstep(-18, -38, v)
    # Dell behind the east ford, deep enough to hide a formation.
    height += 2.6 * bump(u, v, 178, -76, 52, 40) - 5.4 * bump(u, v, 178, -78, 36, 26)
    # Long ridges that hide a flank march.
    height += 4.6 * np.exp(-((u + 272 + 8 * np.sin(v / 25)) / 14) ** 2) * smoothstep(-150, -115, v) * smoothstep(-22, -48, v)
    height += 4.2 * bump(u, v, 268, -92, 30, 48, -0.25)
    return height


def compute_river(u, v):
    """Distance to the middle of the river, its half width and its depth. It only bends out of the playable area."""
    bend = 55 * np.sin((np.abs(u) - 400) / 90) * smoothstep(385, 520, np.abs(u))
    half_width = 10 + 3.0 * np.sin(u / 37 + 1) + 1.5 * np.sin(u / 14)
    half_width = half_width + 20 * np.exp(-((u - ISLAND) / 34) ** 2)
    ford = np.zeros_like(u)
    for ford_u, width in ((WEST_FORD, 24), (EAST_FORD, 24), (ISLAND, 40), (FLANK_FORDS[0], 15), (FLANK_FORDS[1], 15)):
        ford = np.maximum(ford, np.exp(-((u - ford_u) / width) ** 4))
    half_width = half_width + 4 * ford * (np.abs(u) > 60)
    return np.abs(v - bend), half_width, RIVER_DEPTH + (FORD_DEPTH - RIVER_DEPTH) * ford


def compute_heights(rng):
    axis = np.arange(NODES * scene.NODE_QUADS + 1) * scene.VERTEX_SPACING - CENTER
    u, v = np.meshgrid(axis, axis)
    noise = sum(
        amplitude * n / n.std() for amplitude, n in (
            (0.5, gaussian_filter(rng.standard_normal(u.shape), 18)),
            (0.16, gaussian_filter(rng.standard_normal(u.shape), 6))))
    noise = (noise + noise[::-1]) / 2 ** 0.5

    # The plain goes down gently towards the river, and hills close the horizon.
    land = BANK_HEIGHT + 0.018 * np.abs(v) + 0.4 * smoothstep(12, 30, np.abs(v))
    outside = np.maximum(np.abs(u) - HALF_WIDTH, np.abs(v) - HALF_DEPTH)
    land += 17 * smoothstep(5, 170, outside) * (1 + 0.25 * noise)
    calm_spawns = (1 - 0.65 * smoothstep(SPAWN_FRONT - 15, SPAWN_FRONT, np.abs(v))
                   * smoothstep(SPAWN_REAR + 25, SPAWN_REAR + 10, np.abs(v))
                   * smoothstep(SPAWN_HALF_WIDTH + 30, SPAWN_HALF_WIDTH + 10, np.abs(u)))
    land += compute_side(u, v) + compute_side(u, -v) + noise * calm_spawns

    distance, half_width, depth = compute_river(u, v)
    shore = smoothstep(half_width - 4, half_width + 9, distance)
    heights = -depth * (1 - shore) + np.maximum(land, BANK_HEIGHT * 0.8) * shore
    # Island in the middle of the river, and gravel bars under the two other flags.
    heights += 3.4 * bump(u, v, ISLAND, 0, 34, 17)
    for ford_u in (WEST_FORD, EAST_FORD):
        heights += 0.75 * bump(u, v, ford_u, 0, 13, 8)
    return u, v, WATER_LEVEL + (heights + heights[::-1]) / 2


def compute_weights(u, v, heights, layer_names, rng):
    slope_v, slope_u = np.gradient(heights, scene.VERTEX_SPACING)
    slope = np.hypot(slope_u, slope_v)
    patches = gaussian_filter(rng.standard_normal(u.shape), 7)
    patches = (patches + patches[::-1]) / 2 ** 0.5 / patches.std()
    distance, half_width, _ = compute_river(u, v)
    from_water = distance - half_width
    playable = (np.abs(u) < HALF_WIDTH + 10) & (np.abs(v) < HALF_DEPTH + 10)

    wet = smoothstep(WATER_LEVEL + 0.5, WATER_LEVEL + 0.1, heights)
    layers = {
        "Grass_02": np.ones_like(u) * (1 - wet),
        "Shrub_03": smoothstep(0.9, 1.5, patches) * ~playable,
        "Treehigh_04": smoothstep(0.7, 1.3, patches) * ~playable * smoothstep(20, 60, heights * 4),
        "Grassdetail_09": 0.7 * smoothstep(1.0, 1.7, -patches) * (1 - wet) + 0.5 * smoothstep(0.24, 0.36, slope),
        "Soil_07": 0.8 * smoothstep(9, 3, from_water) * (1 - wet) * smoothstep(-0.6, 0.6, patches),
        "Pebbles_06": wet,
        "Mud_10": 0.6 * wet * smoothstep(0, -8, from_water) * smoothstep(WATER_LEVEL - 0.5, WATER_LEVEL - 0.9, heights),
    }
    zero = np.zeros(u.shape, np.uint8)
    return [np.rint(np.clip(layers[n], 0, 1) * 255).astype(np.uint8) if n in layers else zero for n in layer_names]


# Obstacles of the south side: (prefab, u, v, rotation, scale, radius of the hole in the navigation mesh).
ROCKS = [
    ("terrain_green_rock_d", -78, -92, 0.4, 1.0, 3.0),
    ("terrain_green_rock_a", -90, -56, 2.1, 0.7, 3.0),
    ("terrain_green_rock_d", -150, -64, 1.2, 1.0, 3.0),
    ("terrain_green_rock_c", -186, -70, 0.2, 1.0, 3.0),
    ("terrain_green_rock_a", 60, -44, 1.0, 0.7, 3.0),
    ("terrain_green_rock_d", 214, -52, 2.6, 1.0, 3.0),
    ("terrain_green_rock_c", 142, -46, 0.9, 1.0, 3.0),
    ("terrain_green_rock_d", 258, -66, 1.9, 1.0, 3.0),
    ("terrain_green_rock_a", -270, -52, 0.3, 0.7, 3.0),
]
TRUNK_RADIUS = 1.2
COPSES = [(266, -100, 26, 13), (-300, -88, 20, 8), (-128, -36, 10, 4), (122, -40, 9, 3), (275, -225, 30, 12), (-275, -230, 32, 13)]


def place_trees(rng):
    """Trees of the south side with a trunk that blocks soldiers and arrows."""
    trees = []
    for center_u, center_v, radius, count in COPSES:
        placed = 0
        while placed < count:
            angle, r = rng.uniform(0, 2 * np.pi), radius * rng.uniform() ** 0.5
            u, v = center_u + r * np.cos(angle), center_v + r * np.sin(angle)
            if all(np.hypot(u - t[0], v - t[1]) > 6 for t in trees) and all(np.hypot(u - o[1], v - o[2]) > 7 for o in ROCKS):
                trees.append((u, v, int(rng.integers(3)), rng.uniform(0, 2 * np.pi), rng.uniform(0.75, 1.1)))
                placed += 1
    return trees


def place_flora(rng, trees, height_at):
    """Flora of the south side, mirrored to the north side."""
    flora = [("flora_tree_high_mix", *t) for t in trees]
    while len(flora) < 400:  # Woods around the map.
        u, v = rng.uniform(-590, 590), rng.uniform(-590, 0)
        outside = max(abs(u) - HALF_WIDTH, abs(v) - HALF_DEPTH)
        if outside > 14 and height_at(u + CENTER, v + CENTER) > WATER_LEVEL + 3 and rng.uniform() < 0.35 + outside / 200:
            flora.append(("flora_tree_high_mix", u, v, int(rng.integers(3)), rng.uniform(0, 2 * np.pi), rng.uniform(0.8, 1.4)))
    for _ in range(900):  # Reeds along the water, bushes and stones.
        u = rng.uniform(-HALF_WIDTH - 60, HALF_WIDTH + 60)
        _, half_width, depth = compute_river(np.array(u), np.array(0.0))
        v = -half_width + rng.uniform(-3.5, 2)
        if depth > FORD_DEPTH + 0.4 and -0.6 < height_at(u + CENTER, v + CENTER) - WATER_LEVEL < 0.5:
            flora.append((f"flora_reed_{'abcdef'[rng.integers(6)]}", u, v, 0, rng.uniform(0, 2 * np.pi), rng.uniform(0.7, 1.2)))
    for _ in range(150):
        u, v = rng.uniform(-HALF_WIDTH, HALF_WIDTH), rng.uniform(-HALF_DEPTH, -28)
        if not (abs(u) < SPAWN_HALF_WIDTH + 10 and SPAWN_FRONT - 10 < -v < SPAWN_REAR + 15):
            flora.append(("flora_shrub_mix", u, v, int(rng.integers(4)), rng.uniform(0, 2 * np.pi), rng.uniform(0.4, 0.8)))
    for _ in range(260):
        u, v = rng.uniform(-HALF_WIDTH, HALF_WIDTH), -rng.uniform(4, 34)
        flora.append(("ground_rocks_group", u, v, int(rng.integers(3)), rng.uniform(0, 2 * np.pi), rng.uniform(0.5, 1.1)))
    return [(kind, variation, (u + CENTER, side * v + CENTER, height_at(u + CENTER, v + CENTER)), side * rotation, scale)
            for kind, u, v, variation, rotation, scale in flora for side in (1, -1)]


def add_entities(builder, height_at):
    def ground(u, v, offset=0.0):
        return u + CENTER, v + CENTER, height_at(u + CENTER, v + CENTER) + offset

    for name, u in FLAGS.items():
        builder.add_prefab(f"flag_pole_big_sergeant_{name}", ground(u, 0))

    for tag, side, rotation in (("attacker", -1, 0.0), ("defender", 1, np.pi)):
        middle = (SPAWN_FRONT + SPAWN_REAR) / 2
        zone = builder.copy_entity(name="skirmish_start_spawn")
        points = zone.find("children")
        prototype = points[0]
        points.clear()
        origin = ground(0, side * middle)
        builder.place(zone, origin)
        for row in range(SPAWN_ROWS):
            for u in np.linspace(-SPAWN_HALF_WIDTH, SPAWN_HALF_WIDTH, SPAWN_COLUMNS):
                point = copy.deepcopy(prototype)
                next(t for t in point.iter("tag") if t.get("name") != "spawnpoint").set("name", tag)
                position = np.subtract(ground(u, side * (SPAWN_FRONT + row * SPAWN_ROW_SPACING)), origin)
                builder.place(point, position, rotation, parent=points)

    for prefab, u, v, rotation, scale, _ in ROCKS:
        for side in (1, -1):
            builder.add_prefab(prefab, ground(u, side * v, -0.3), side * rotation, scale)

    for u in (-SOFT_HALF_WIDTH, SOFT_HALF_WIDTH):
        for v in (-SOFT_HALF_DEPTH, SOFT_HALF_DEPTH):
            builder.add_prefab("border_soft", ground(u, v))
    for u, v, rotation in ((-SOFT_HALF_WIDTH, 0, 0), (SOFT_HALF_WIDTH, 0, 0), (0, -SOFT_HALF_DEPTH, np.pi / 2), (0, SOFT_HALF_DEPTH, np.pi / 2)):
        builder.add_prefab("flee_line", ground(u, v), rotation)
    corners = [(-1, 1), (1, 1), (1, -1), (-1, -1), (-1, 1)]
    builder.add_barrier("BORDER PATROL", [ground(x * HALF_WIDTH, y * HALF_DEPTH, -6) for x, y in corners])

    builder.place(builder.copy_entity(name="envmap_probe"), ground(0, 0, 5))
    for i in range(12):
        angle = (i + 0.5) * np.pi / 6
        mountain = builder.copy_entity(prefab="mountain_border_d")
        builder.place(mountain, (CENTER + 1150 * np.cos(angle), CENTER + 1150 * np.sin(angle), -25), angle, (40, 40, 9))
    for u in range(-300, 301, 100):
        builder.add_prefab(f"detail_river_0{1 + (u // 100) % 2}_sound", ground(u, 0, 0.5))
    for u in range(-300, 301, 120):
        for v in (-240, -90, 90, 240):
            builder.add_prefab("detail_vegetation_sound", ground(u, v, 1))


def make_height_function(heights):
    def height_at(x, y):
        x, y = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float))
        positions = [y.ravel() / scene.VERTEX_SPACING, x.ravel() / scene.VERTEX_SPACING]
        return map_coordinates(heights, positions, order=1, mode="nearest").reshape(x.shape)[()]

    return height_at


def check(heights, vertices, faces, height_at, trees):
    """Fails when the map breaks a rule of captain mode, and prints what can't be judged automatically."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components, dijkstra

    assert np.array_equal(heights, heights[::-1]), "the sides are different"
    inside = slice(*(np.array([CENTER - HALF_DEPTH, CENTER + HALF_DEPTH]) / scene.VERTEX_SPACING).astype(int))
    inside_u = slice(*(np.array([CENTER - HALF_WIDTH, CENTER + HALF_WIDTH]) / scene.VERTEX_SPACING).astype(int))
    playable = heights[inside, inside_u]
    slopes = np.degrees(np.arctan(np.hypot(*np.gradient(playable, scene.VERTEX_SPACING))))
    print(f"playable area {4 * HALF_WIDTH * HALF_DEPTH:.0f} m2, heights {playable.min():.1f} to {playable.max():.1f} m, "
          f"slopes 50/90/99/100%: {np.percentile(slopes, [50, 90, 99, 100]).round(1)} degrees")
    assert playable.min() >= WATER_LEVEL - RIVER_DEPTH - 0.1, "soldiers would drown"
    assert slopes.max() < 35, "too steep"

    edges = np.unique(np.sort(np.vstack([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]]), axis=1), axis=0)
    lengths = np.linalg.norm(vertices[edges[:, 0]] - vertices[edges[:, 1]], axis=1)
    graph = coo_matrix((lengths, (edges[:, 0], edges[:, 1])), shape=(len(vertices),) * 2)
    assert connected_components(graph, directed=False)[0] == 1, "part of the navigation mesh can't be reached"
    a, b, c = (vertices[faces[:, i]] for i in range(3))
    area = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]).sum() / 2
    middles = (a + b + c) / 3
    gap = np.abs(height_at(middles[:, 0], middles[:, 1]) - middles[:, 2])
    print(f"navigation mesh: {len(vertices)} vertices, {len(faces)} faces, {area:.0f} m2, at most {gap.max():.2f} m from the ground")
    assert gap.max() < 1, "the navigation mesh is too far from the ground"

    us = np.linspace(-SPAWN_HALF_WIDTH, SPAWN_HALF_WIDTH, SPAWN_COLUMNS)
    points = np.array([(u + CENTER, CENTER - SPAWN_FRONT - r * SPAWN_ROW_SPACING) for r in range(SPAWN_ROWS) for u in us])
    z = height_at(points[:, 0], points[:, 1]).reshape(SPAWN_ROWS, SPAWN_COLUMNS)
    assert SPAWN_REAR + 15 < SOFT_HALF_DEPTH, "the deployment zone goes out of the map"  # RearMargin of CaptainDeploymentZone.
    print(f"spawn: {len(points)} points per team, {2 * SPAWN_HALF_WIDTH:.0f} m wide, {2 * SPAWN_FRONT:.0f} m between the teams, steepest {np.degrees(np.arctan(max(np.abs(np.diff(z, axis=1)).max() / (us[1] - us[0]), np.abs(np.diff(z, axis=0)).max() / SPAWN_ROW_SPACING))):.1f} degrees")
    obstacles = np.array([(o[1], o[2]) for o in ROCKS] + [t[:2] for t in trees]) + CENTER
    assert np.linalg.norm(points[:, None] - obstacles[None], axis=2).min() > 5, "an obstacle is in the spawn"

    nearest = lambda u, v: int(np.argmin(np.hypot(vertices[:, 0] - u - CENTER, vertices[:, 1] - v - CENTER)))
    for name, u in FLAGS.items():
        paths = dijkstra(graph, directed=False, indices=nearest(u, 0))
        south, north = (np.mean([paths[nearest(s, side * SPAWN_FRONT)] for s in us[::6]]) for side in (-1, 1))
        print(f"flag {name}: {south:.1f} m from the attackers on average, {north:.1f} m from the defenders, ground {height_at(u + CENTER, CENTER):.2f} m")
        assert abs(south - north) < 0.5, "a team is closer to a flag"


def compute_hidden_share(heights, eye_u, eye_v, target_height=1.7):
    """Which soldiers can't be seen by someone standing at this position."""
    n = int((NODES * scene.NODE_SIZE) / 4)
    axis = np.arange(n) * 4.0
    x, y = np.meshgrid(axis, axis)
    height_at = make_height_function(heights)
    eye_x, eye_y = eye_u + CENTER, eye_v + CENTER
    eye_z, target_z = height_at(eye_x, eye_y) + 1.7, height_at(x, y) + target_height
    hidden = np.zeros(x.shape, bool)
    for t in np.linspace(0.02, 0.98, 80):
        hidden |= height_at(eye_x + (x - eye_x) * t, eye_y + (y - eye_y) * t) > eye_z + (target_z - eye_z) * t
    return hidden


def draw_preview(path, heights, trees):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.colors import LightSource

    fig, axes = plt.subplots(1, 2, figsize=(19, 9))
    extent = (-CENTER, CENTER, -CENTER, CENTER)
    shade = LightSource(315, 35).shade(np.clip(heights, -2, 12), plt.cm.YlGn_r, vert_exag=4, blend_mode="soft")
    shade[heights < WATER_LEVEL] = shade[heights < WATER_LEVEL] * 0.3 + np.array([0.25, 0.5, 0.8, 1]) * 0.7
    axes[0].imshow(shade, origin="lower", extent=extent)
    lines = axes[0].contour(heights, levels=range(1, 14), origin="lower", extent=extent, colors="k", linewidths=0.35, alpha=0.6)
    axes[0].clabel(lines, fontsize=6)
    hidden = compute_hidden_share(heights, 0, -SPAWN_FRONT)
    axes[1].imshow(hidden, origin="lower", extent=extent, cmap="RdYlGn", vmin=0, vmax=1)
    axes[1].set_title("green: hidden from a soldier in the middle of the attacker spawn")
    for ax in axes:
        for side, color in ((-1, "tab:red"), (1, "tab:blue")):
            ax.add_patch(plt.Rectangle((-SPAWN_HALF_WIDTH, min(side * SPAWN_FRONT, side * SPAWN_REAR)), 2 * SPAWN_HALF_WIDTH, SPAWN_REAR - SPAWN_FRONT, color=color, alpha=0.45))
            ax.plot([r[1] for r in ROCKS], [side * r[2] for r in ROCKS], "^", color="dimgray", ms=6)
            ax.plot([t[0] for t in trees], [side * t[1] for t in trees], ".", color="darkgreen", ms=5)
        ax.add_patch(plt.Rectangle((-HALF_WIDTH, -HALF_DEPTH), 2 * HALF_WIDTH, 2 * HALF_DEPTH, fill=False, color="k"))
        for name, u in FLAGS.items():
            ax.plot(u, 0, "*", color="gold", ms=17, mec="k")
            ax.annotate(name, (u, 9), ha="center", weight="bold")
        ax.set_xlim(-400, 400)
        ax.set_ylim(-360, 360)
    fig.tight_layout()
    fig.savefig(path, dpi=75)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    game = os.environ.get("MB_CLIENT_PATH", "")
    scenes = os.path.join(game, "Modules", "cRPG", "SceneObj")
    parser.add_argument("--template", default=os.path.join(scenes, TEMPLATE))
    parser.add_argument("--output", default=scenes)
    parser.add_argument("--preview", help="only draw the map, in this file")
    args = parser.parse_args()

    rng = np.random.default_rng(SEED)
    u, v, heights = compute_heights(rng)
    height_at = make_height_function(heights)
    trees = place_trees(rng)
    holes = [(o[1], o[2], o[5]) for o in ROCKS] + [(*t[:2], TRUNK_RADIUS) for t in trees]
    navmesh = scene.build_mirrored_navmesh(height_at, HALF_WIDTH - 1, HALF_DEPTH - 1, CENTER, holes)
    check(heights, *navmesh, height_at, trees)
    if args.preview:
        draw_preview(args.preview, heights, trees)
        return

    builder = scene.SceneBuilder(args.template)
    builder.set_environment("water_level", f"{WATER_LEVEL:.3f}")
    builder.root.find("flora_bounding_rect").attrib = {
        "min": f"{CENTER - SOFT_HALF_WIDTH:.3f}, {CENTER - SOFT_HALF_DEPTH:.3f}",
        "max": f"{CENTER + SOFT_HALF_WIDTH:.3f}, {CENTER + SOFT_HALF_DEPTH:.3f}"}
    add_entities(builder, height_at)
    weights = compute_weights(u, v, heights, builder.layer_names, rng)
    path = os.path.join(args.output, NAME)
    builder.write(path, heights, weights, place_flora(rng, trees, height_at), navmesh)
    assert np.abs(scene.read_heights(os.path.join(path, "terrain.bin")) - heights).max() < 0.01, "the terrain was not saved properly"
    print(f"written in {path}")


if __name__ == "__main__":
    main()
