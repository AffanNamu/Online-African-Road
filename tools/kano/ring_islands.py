"""What stands on the islands of the city's roundabouts (owner, 27 December 2026: "some of them with a flower, some of them water is flowing in the roundabout, some of them maybe bold design, different things in
roundabout"). Five centrepieces of the city kit take turns, each with its own planting round it, so two roundabouts next to each other never look the same. The islands are flat; everything stands inside the kerb with
3 m to spare, and low enough at the edge for a driver to see the traffic on the ring."""
import math

PIECES = (("rbt_fountain_a", 11.3), ("rbt_flowers_a", 12.3), ("rbt_crown_a", 10.4), ("rbt_calabash_a", 9.6), ("rbt_drums_a", 9.4))
TREES = ("palm_tree", "palm_tree", "rg_ngn_tree_street_broadleaf_b", "palm_tree", "rg_ngn_tree_street_broadleaf_a")


def island(n, radius, piece=None, keep=None):
    """The props of island number n of the given radius: [(id, prop, x, z, yaw)]. `keep(x, z)` says where a tree may stand (under a flyover there are none)."""
    k = n % len(PIECES) if piece is None else piece; prop, reach = PIECES[k]; out = [("piece", prop, 0.0, 0.0, 0)] if radius >= reach + 3.0 else []
    ring = radius - 3.5; count = (6, 5, 7)[n % 3] if radius < 40.0 else 14           # few, so that the piece is seen from every road
    if ring - reach < 3.0: return out                                                        # a small island: the piece and its own flowers fill it
    for i in range(count):
        a = 2 * math.pi * (i + 0.5 * (n % 2)) / count; x, z = ring * math.cos(a), ring * math.sin(a)
        if keep is None or keep(x, z): out.append(("t%d" % i, TREES[(n // len(PIECES) + k) % len(TREES)], x, z, 0))
    return out
